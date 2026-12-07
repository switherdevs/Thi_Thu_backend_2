using System.Security.Cryptography;

namespace Gam106.Api.Auth;

/// <summary>
/// Dấu nhận dạng của <b>tiến trình server hiện tại</b>. Sinh ngẫu nhiên một lần khi
/// ứng dụng khởi động và chỉ tồn tại trong bộ nhớ.
/// <para>
/// Giá trị này được nhúng vào JWT dưới claim <c>srv</c>. Khi backend bị dừng rồi chạy
/// lại, tiến trình mới sinh một <see cref="Id"/> khác, nên mọi token phát hành bởi
/// tiến trình cũ mang <c>srv</c> cũ và bị từ chối với <c>401</c> — đúng yêu cầu
/// "phiên phải hết hiệu lực sau khi khởi động lại backend".
/// </para>
/// <para>
/// Vì đây là giá trị ngẫu nhiên theo từng lần chạy nên nó <b>không thể</b> bị đoán
/// trước, và không chứa bất kỳ định danh nào của ứng dụng.
/// </para>
/// </summary>
public sealed class ServerIdentity
{
    /// <summary>Chuỗi ngẫu nhiên 16 byte hex, ví dụ <c>3f9a...c1</c>.</summary>
    public string Id { get; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();

    /// <summary>Thời điểm tiến trình này khởi động (dùng cho log/ chẩn đoán).</summary>
    public DateTimeOffset StartedAt { get; } = DateTimeOffset.UtcNow;

    /// <summary>Tên claim mang dấu nhận dạng tiến trình trong JWT.</summary>
    public const string ClaimType = "srv";
}
