using System.Text;
using System.Text.Json;
using Gam106.Api.Auth;
using Gam106.Api.Data;
using Gam106.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers().ConfigureApiBehaviorOptions(options =>
{
    // All validation errors -> {"message": "..."} in Vietnamese, never ProblemDetails.
    options.InvalidModelStateResponseFactory = context =>
    {
        var message = context.ModelState.Values
            .SelectMany(v => v.Errors)
            .Select(e => e.ErrorMessage)
            .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m)) ?? "Dữ liệu không hợp lệ.";
        return new BadRequestObjectResult(new { message });
    };
});

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseMySQL(builder.Configuration.GetConnectionString("Default")
        ?? throw new InvalidOperationException("Thiếu cấu hình ConnectionStrings:Default.")));

builder.Services.AddScoped<CurrentUser>();
builder.Services.AddScoped<TokenService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<GuildService>();
builder.Services.AddScoped<AdminService>();

var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("Thiếu cấu hình Jwt:Key.");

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
            OnMessageReceived = context =>
            {
                if (context.Request.Cookies.TryGetValue(TokenService.CookieName, out var token))
                    context.Token = token;
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Policies.Admin, p => p.Requirements.Add(new AdminRequirement()))
    .AddPolicy(Policies.GuildMember, p => p.Requirements.Add(new GuildRankRequirement([Gam106.Api.Data.Entities.Ranks.Leader, Gam106.Api.Data.Entities.Ranks.Officer, Gam106.Api.Data.Entities.Ranks.Member])))
    .AddPolicy(Policies.GuildOfficer, p => p.Requirements.Add(new GuildRankRequirement([Gam106.Api.Data.Entities.Ranks.Leader, Gam106.Api.Data.Entities.Ranks.Officer])))
    .AddPolicy(Policies.GuildLeader, p => p.Requirements.Add(new GuildRankRequirement([Gam106.Api.Data.Entities.Ranks.Leader])));

builder.Services.AddScoped<IAuthorizationHandler, AdminHandler>();
builder.Services.AddScoped<IAuthorizationHandler, GuildRankHandler>();
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, JsonAuthorizationResultHandler>();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "GAM106 — Guild Management API", Version = "v1" });
    options.AddSecurityDefinition("cookieAuth", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Cookie,
        Name = TokenService.CookieName,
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
    await response.WriteAsync(JsonSerializer.Serialize(new { message }));
});

app.UseSwagger();
app.UseSwaggerUI(options => options.SwaggerEndpoint("/swagger/v1/swagger.json", "GAM106 Guild API v1"));

app.UseAuthentication();
app.UseMiddleware<PlayerContextMiddleware>();
app.UseAuthorization();

app.MapControllers();

app.Run();
