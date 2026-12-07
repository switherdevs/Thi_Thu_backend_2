using System.Text.Encodings.Web;
using System.Text.Json;

namespace Gam106.Api.Common;

/// <summary>
/// Shared serializer options for JSON bodies written by hand (exception middleware,
/// status-code pages) so they match what MVC emits.
/// <para>
/// The relaxed encoder keeps Vietnamese diacritics as readable UTF-8 instead of
/// \uXXXX escapes. The output is still valid JSON and decodes identically.
/// </para>
/// </summary>
public static class JsonDefaults
{
    public static readonly JsonSerializerOptions Response = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
}
