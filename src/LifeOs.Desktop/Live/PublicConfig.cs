using System.Net.Http;
using System.Text.Json;

namespace LifeOs.Desktop.Live;

/// <summary>
/// What the API tells any browser before it signs in (<c>/public-config.js</c>): where sign-in is,
/// its public key, and the home zone. Read from there, so none of it is kept in this app.
/// </summary>
internal sealed record PublicConfig(string SupabaseUrl, string SupabaseAnonKey, string HomeTimeZone)
{
    public static async Task<PublicConfig> ReadAsync(HttpClient http, CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, "public-config.js");
        using HttpResponseMessage response = await Web.SendAsync(http, request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new LifeOsException($"LifeOS couldn't answer ({(int)response.StatusCode}).");
        }

        return Parse(await response.Content.ReadAsStringAsync(cancellationToken));
    }

    /// <summary>The object in <c>window.__LIFEOS_PUBLIC_CONFIG__={...};</c>.</summary>
    public static PublicConfig Parse(string script)
    {
        int from = script.IndexOf('{', StringComparison.Ordinal);
        int to = script.LastIndexOf('}');
        try
        {
            PublicConfig? config = from >= 0 && to > from
                ? JsonSerializer.Deserialize<PublicConfig>(script[from..(to + 1)], LifeOsClient.Json)
                : null;
            if (config is { SupabaseUrl.Length: > 0, SupabaseAnonKey.Length: > 0, HomeTimeZone.Length: > 0 })
            {
                return config;
            }
        }
        catch (JsonException)
        {
            // Falls through to the refusal.
        }

        throw new LifeOsException("That address isn't a LifeOS with sign-in set up.");
    }
}
