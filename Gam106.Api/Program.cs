using System.Text;
using System.Text.Json;
using Gam106.Api.Auth;
using Gam106.Api.Common;
using Gam106.Api.Data;
using Gam106.Api.Data.Entities;
using Gam106.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// Local, git-ignored override for real credentials (appsettings.Local.json is in .gitignore).
// Precedence, lowest to highest:
//   appsettings.json  <  appsettings.Local.json  <  environment variables  <  command line.
// AddCommandLine is re-added last because CreateBuilder registered it before these providers,
// so without it env vars would silently outrank an explicit --ConnectionStrings:Default.
builder.Configuration
    .AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true)
    .AddEnvironmentVariables()
    .AddCommandLine(args);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        // Emit Vietnamese diacritics as readable UTF-8 instead of \uXXXX escapes.
        options.JsonSerializerOptions.Encoder = JsonDefaults.Response.Encoder;
    })
    .ConfigureApiBehaviorOptions(options =>
{
    // All binding/validation errors -> {"message": "..."} in Vietnamese, never ProblemDetails.
    // The raw framework messages are English ("The req field is required.", "The value
    // 'abc' is not valid.", ...), so they are mapped to fixed Vietnamese text instead of
    // being passed through.
    options.InvalidModelStateResponseFactory = context =>
    {
        var entries = context.ModelState
            .Where(kv => kv.Value is { Errors.Count: > 0 })
            .ToList();

        var isJsonError = entries.Any(kv => kv.Key is "$" or "");
        var isMissingField = entries.Any(kv => kv.Value!.Errors
            .Any(e => e.ErrorMessage.Contains("is required", StringComparison.OrdinalIgnoreCase)));

        var message = isJsonError
            ? "Dữ liệu JSON không hợp lệ hoặc sai định dạng."
            : isMissingField
                ? "Thiếu dữ liệu bắt buộc trong yêu cầu."
                : "Dữ liệu gửi lên không hợp lệ.";

        return new BadRequestObjectResult(new { message });
    };

    // Without this, framework-generated client errors (415 Unsupported Media Type, etc.)
    // are converted to RFC 7807 ProblemDetails with English titles. Suppressing the
    // mapping lets UseStatusCodePages below write {"message": "..."} instead.
    options.SuppressMapClientErrors = true;
});

builder.Services.AddDbContext<AppDbContext>(options =>
{
    var connectionString = builder.Configuration.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        throw new InvalidOperationException(
            "Thiếu cấu hình ConnectionStrings:Default. Hãy đặt biến môi trường " +
            "ConnectionStrings__Default hoặc tạo Gam106.Api/appsettings.Local.json " +
            "(đã được .gitignore bỏ qua) — xem README mục 3.");
    }

    options.UseMySQL(connectionString);
});

// Một instance cho mỗi tiến trình server: token phát hành trước khi restart mang
// claim "srv" cũ nên bị từ chối 401 sau khi backend khởi động lại.
var serverIdentity = new ServerIdentity();
builder.Services.AddSingleton(serverIdentity);

builder.Services.AddScoped<CurrentUser>();
builder.Services.AddScoped<TokenService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<GuildService>();
builder.Services.AddScoped<AdminService>();

var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey) || jwtKey.Length < 32)
{
    throw new InvalidOperationException(
        "Thiếu cấu hình Jwt:Key (cần tối thiểu 32 ký tự cho HMAC-SHA256). Hãy đặt biến môi " +
        "trường Jwt__Key hoặc tạo Gam106.Api/appsettings.Local.json — xem README mục 3.");
}

// Bọc/giải bọc giá trị cookie xác thực (AES-256-GCM, khoá dẫn xuất từ Jwt:Key).
// Singleton vì khoá chỉ dẫn xuất một lần và đối tượng không giữ trạng thái.
var cookieProtector = new AuthCookieProtector(builder.Configuration);
builder.Services.AddSingleton(cookieProtector);

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.FromSeconds(30)
        };
        options.Events = new JwtBearerEvents
        {
            // JWT lives only in the HttpOnly cookie, never in the Authorization header.
            // Giá trị cookie là bản ĐÃ BỌC (AES-256-GCM), không phải JWT thô: phải giải
            // bọc trước khi đưa cho JwtBearer validate. Giá trị không giải bọc được
            // (rác, bị sửa, hoặc JWT thô do client tự đặt) -> NoResult() => 401.
            OnMessageReceived = context =>
            {
                if (context.Request.Cookies.TryGetValue(TokenService.CookieName, out var cookieValue)
                    && cookieProtector.TryUnwrap(cookieValue, out var token))
                {
                    context.Token = token;
                }
                else
                {
                    // No cookie -> stop here. Without this, JwtBearerHandler falls back to
                    // reading the Authorization header, so a client could bypass the
                    // HttpOnly-cookie-only design by sending a hand-crafted bearer token.
                    context.NoResult();
                }
                return Task.CompletedTask;
            },

            // Token phát hành bởi tiến trình server trước đó (trước khi restart) mang
            // claim "srv" khác giá trị hiện tại -> từ chối ngay ở tầng xác thực, nên
            // request được coi là CHƯA đăng nhập: API [Authorize] trả 401, còn endpoint
            // [AllowAnonymous] như /api/auth/login vẫn dùng được để đăng nhập lại.
            OnTokenValidated = context =>
            {
                var tokenServer = context.Principal?.FindFirst(ServerIdentity.ClaimType)?.Value;
                if (!string.Equals(tokenServer, serverIdentity.Id, StringComparison.Ordinal))
                {
                    context.Fail("Phiên đăng nhập đã hết hiệu lực.");
                }
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Policies.Admin, p => p.Requirements.Add(new AdminRequirement()))
    .AddPolicy(Policies.GuildMember, p => p.Requirements.Add(
        new GuildRankRequirement([Ranks.Leader, Ranks.Officer, Ranks.Member])))
    .AddPolicy(Policies.GuildOfficer, p => p.Requirements.Add(
        new GuildRankRequirement([Ranks.Leader, Ranks.Officer])))
    .AddPolicy(Policies.GuildLeader, p => p.Requirements.Add(
        new GuildRankRequirement([Ranks.Leader])));

builder.Services.AddScoped<IAuthorizationHandler, AdminHandler>();
builder.Services.AddScoped<IAuthorizationHandler, GuildRankHandler>();
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, JsonAuthorizationResultHandler>();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "GAM106 — Guild Management API", Version = "v1" });

    // Tên cookie xác thực bị che trong tài liệu công khai: swagger.json không được
    // để lộ định danh ứng dụng. Dùng "****" thay vì tên thật.
    options.AddSecurityDefinition("cookieAuth", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Cookie,
        Name = AuthCookie.MaskedName,
        Description = "Đăng nhập qua /api/auth/login; cookie HttpOnly được gửi tự động."
    });
    options.AddSecurityRequirement(doc => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("cookieAuth", doc)] = new List<string>()
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    await DataSeeder.SeedAsync(db);

    // Phiên không được sống sót qua lần khởi động lại backend: đánh dấu revoked
    // mọi session còn hiệu lực của tiến trình trước. Kết hợp với claim "srv"
    // (ServerIdentity) để chặn ở 2 lớp: DB + token.
    //
    // Giả định: một tiến trình app cho mỗi database (đúng với đề bài chạy local).
    // Nếu chạy nhiều instance song song trên cùng DB, mỗi lần một instance khởi
    // động sẽ thu hồi phiên của các instance khác — khi đó cần thu hẹp phạm vi
    // (ví dụ chỉ thu hồi session có CreatedAt < serverIdentity.StartedAt).
    var now = DateTime.UtcNow;
    var revokedCount = await db.Sessions
        .Where(s => s.RevokedAt == null)
        .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now));
    if (revokedCount > 0)
    {
        app.Logger.LogInformation(
            "Đã thu hồi {Count} phiên đăng nhập còn hiệu lực từ lần chạy trước.", revokedCount);
    }
}

app.UseMiddleware<ExceptionHandlingMiddleware>();

// Guarantees JSON bodies for framework-generated 401/403/404/405 responses.
app.UseStatusCodePages(async context =>
{
    var response = context.HttpContext.Response;
    var message = response.StatusCode switch
    {
        401 => "Bạn cần đăng nhập để thực hiện chức năng này.",
        403 => "Bạn không có quyền thực hiện chức năng này.",
        404 => "Không tìm thấy tài nguyên.",
        405 => "Phương thức HTTP không được hỗ trợ.",
        _ => "Yêu cầu không hợp lệ."
    };
    response.ContentType = "application/json; charset=utf-8";
    await response.WriteAsync(JsonSerializer.Serialize(new { message }, JsonDefaults.Response));
});

app.UseSwagger();
app.UseSwaggerUI(options => options.SwaggerEndpoint("/swagger/v1/swagger.json", "GAM106 Guild API v1"));

app.UseAuthentication();
app.UseMiddleware<PlayerContextMiddleware>();
app.UseAuthorization();

app.MapControllers();

app.Run();
