using System.Security.Cryptography;
using System.Text;

namespace Gam106.Api.Auth;

/// <summary>
/// Tên cookie xác thực được <b>sinh ra lúc chạy</b> bằng SHA-256 từ một seed nội bộ
/// thay vì là một chuỗi literal trong mã nguồn.
/// <para>
/// Mục đích: định danh ứng dụng (tên cookie cũ) không còn xuất hiện ở bất kỳ
/// nơi nào bị lộ ra ngoài — header <c>Set-Cookie</c>, DevTools của trình duyệt,
/// tài liệu <c>/swagger/v1/swagger.json</c>, hay log/diagnostic.
/// </para>
/// <para>
/// Giá trị vẫn <b>ổn định</b> qua các lần khởi động lại (cùng seed ⇒ cùng tên), nên
/// trình duyệt vẫn giữ được cookie giữa các lần restart — việc thu hồi phiên là do
/// bảng <c>Session</c> quyết định, không phải do đổi tên cookie.
/// </para>
/// <para>
/// Cơ chế xác thực <c>HttpOnly</c> không thay đổi: cookie vẫn do server đặt, vẫn
/// <c>HttpOnly</c>, và token vẫn không bao giờ nằm trong body phản hồi.
/// </para>
/// </summary>
public static class AuthCookie
{
    /// <summary>
    /// Seed nội bộ dùng để dẫn xuất tên cookie. Không chứa định danh ứng dụng.
    /// Đổi giá trị này sẽ làm mọi cookie cũ trở nên vô nghĩa (tên khác) — chỉ đổi
    /// khi muốn buộc toàn bộ client đăng nhập lại.
    /// </summary>
    private const string Seed = "session.cookie.name.seed.v1";

    /// <summary>Tên cookie thật, ví dụ <c>_sid_1bc5f2cdc65da187</c>.</summary>
    public static string Name { get; } = "_sid_" + Derive(Seed);

    /// <summary>
    /// Tên hiển thị khi phải nhắc tới cookie ở nơi công khai (Swagger, log).
    /// Không bao giờ dùng tên thật ở những chỗ này.
    /// </summary>
    public const string MaskedName = "****";

    private static string Derive(string seed)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(seed));
        return Convert.ToHexString(hash)[..16].ToLowerInvariant();
    }
}
