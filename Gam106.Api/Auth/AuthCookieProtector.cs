using System.Security.Cryptography;
using System.Text;

namespace Gam106.Api.Auth;

/// <summary>
/// Bọc giá trị cookie xác thực bằng <b>AES-256-GCM</b> trước khi gửi xuống trình duyệt,
/// để giá trị nằm trong cookie <b>không còn là JWT đọc được</b>.
/// <para>
/// Vì sao cần: <c>HttpOnly</c> chỉ chặn JavaScript đọc cookie (<c>document.cookie</c>).
/// DevTools → Application → Cookies <b>luôn</b> hiển thị nguyên byte giá trị cookie mà
/// server đặt xuống, nên cách duy nhất để token không bị đọc trực tiếp tại đó là làm cho
/// giá trị đã lưu trở thành dữ liệu mật mã không thể đọc/giải thích nếu không có khoá.
/// </para>
/// <para>
/// Định dạng giá trị cookie: <c>v1.</c> + base64url( nonce(12) || ciphertext || tag(16) ).
/// Không có tiền tố phiên bản thì không phân biệt được giá trị hợp lệ với dữ liệu rác,
/// và quan trọng hơn: <b>không có nhánh "dùng thẳng giá trị làm token"</b>. Nhờ vậy một
/// client tự đặt JWT thô vào cookie sẽ bị từ chối (fail closed) thay vì được chấp nhận.
/// </para>
/// <para>
/// Khoá được dẫn xuất (HKDF-SHA256) từ <c>Jwt:Key</c> nên không cần thêm cấu hình mới.
/// Đổi <c>Jwt:Key</c> sẽ làm mọi cookie cũ không giải bọc được ⇒ 401, đúng hướng an toàn.
/// Nonce ngẫu nhiên 12 byte cho mỗi lần ghi cookie nên hai lần đăng nhập cho ra hai giá
/// trị khác nhau dù nội dung JWT giống nhau.
/// </para>
/// </summary>
public sealed class AuthCookieProtector
{
    /// <summary>Tiền tố phiên bản định dạng giá trị cookie.</summary>
    private const string VersionPrefix = "v1.";

    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int KeySize = 32;

    /// <summary>Dữ liệu liên kết: ràng buộc ciphertext vào đúng mục đích sử dụng.</summary>
    private static readonly byte[] AssociatedData =
        Encoding.UTF8.GetBytes("gam106.auth.cookie.value.v1");

    private static readonly byte[] DerivationSalt =
        Encoding.UTF8.GetBytes("gam106.auth.cookie.value.v1");

    private static readonly byte[] DerivationInfo =
        Encoding.UTF8.GetBytes("aes-256-gcm");

    private readonly byte[] _key;

    public AuthCookieProtector(IConfiguration config)
    {
        var jwtKey = config["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(jwtKey))
        {
            throw new InvalidOperationException("Thiếu cấu hình Jwt:Key để bảo vệ giá trị cookie.");
        }

        _key = HKDF.DeriveKey(
            HashAlgorithmName.SHA256,
            ikm: Encoding.UTF8.GetBytes(jwtKey),
            outputLength: KeySize,
            salt: DerivationSalt,
            info: DerivationInfo);
    }

    /// <summary>
    /// Mã hoá token thành giá trị cookie rỗng nghĩa với người xem DevTools.
    /// </summary>
    public string Wrap(string token)
    {
        ArgumentException.ThrowIfNullOrEmpty(token);

        var plain = Encoding.UTF8.GetBytes(token);
        var blob = new byte[NonceSize + plain.Length + TagSize];

        var nonce = blob.AsSpan(0, NonceSize);
        RandomNumberGenerator.Fill(nonce);

        var cipher = blob.AsSpan(NonceSize, plain.Length);
        var tag = blob.AsSpan(NonceSize + plain.Length, TagSize);

        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(nonce, plain, cipher, tag, AssociatedData);

        return VersionPrefix + ToBase64Url(blob);
    }

    /// <summary>
    /// Giải bọc giá trị cookie. Trả <c>false</c> (không ném ngoại lệ) với mọi giá trị
    /// không đúng định dạng, bị sửa, hoặc không giải mã được — khi đó request được coi
    /// là chưa đăng nhập và nhận 401.
    /// </summary>
    public bool TryUnwrap(string? wrapped, out string token)
    {
        token = string.Empty;

        if (string.IsNullOrEmpty(wrapped)
            || !wrapped.StartsWith(VersionPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        if (!TryFromBase64Url(wrapped[VersionPrefix.Length..], out var blob))
        {
            return false;
        }

        if (blob.Length <= NonceSize + TagSize)
        {
            return false;
        }

        var nonce = blob.AsSpan(0, NonceSize);
        var cipher = blob.AsSpan(NonceSize, blob.Length - NonceSize - TagSize);
        var tag = blob.AsSpan(blob.Length - TagSize, TagSize);
        var plain = new byte[cipher.Length];

        try
        {
            using var aes = new AesGcm(_key, TagSize);
            aes.Decrypt(nonce, cipher, tag, plain, AssociatedData);
        }
        catch (CryptographicException)
        {
            return false;
        }

        token = Encoding.UTF8.GetString(plain);
        return true;
    }

    private static string ToBase64Url(ReadOnlySpan<byte> bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static bool TryFromBase64Url(string value, out byte[] bytes)
    {
        bytes = [];
        var s = value.Replace('-', '+').Replace('_', '/');
        switch (s.Length % 4)
        {
            case 2: s += "=="; break;
            case 3: s += "="; break;
            case 1: return false;
        }

        try
        {
            bytes = Convert.FromBase64String(s);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
