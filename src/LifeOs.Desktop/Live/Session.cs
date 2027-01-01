using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace LifeOs.Desktop.Live;

/// <summary>Keeps the refresh token between runs.</summary>
internal interface ITokenStore
{
    string? Read();

    void Write(string? refreshToken);
}

/// <summary>
/// Chris's Google sign-in through Supabase, as the web does it, in his own browser. The browser
/// comes back with a code that only this app can turn into a session, since only it holds the
/// verifier the code was asked for with (PKCE).
/// </summary>
internal sealed class Session(HttpClient http, Func<CancellationToken, Task<PublicConfig>> config, ITokenStore store, TimeProvider clock)
{
    private readonly SemaphoreSlim _one = new(1, 1);
    private string? _access;
    private DateTimeOffset _expires;
    private string? _refresh = store.Read();

    public bool SignedIn => _refresh is not null;

    public async Task SignInAsync(Func<Uri, CancellationToken, Task<string>> browser, CancellationToken cancellationToken)
    {
        PublicConfig site = await config(cancellationToken);
        string verifier = Base64Url(RandomNumberGenerator.GetBytes(48));
        string challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));

        // The chooser, or Google silently reuses an account that can't use LifeOS.
        Uri start = new(
            $"{site.SupabaseUrl.TrimEnd('/')}/auth/v1/authorize?provider=google&prompt=select_account"
            + $"&redirect_to={Uri.EscapeDataString(SignInReturn.Address)}&code_challenge={challenge}&code_challenge_method=s256");
        string code = await browser(start, cancellationToken);

        await _one.WaitAsync(cancellationToken);
        try
        {
            using HttpResponseMessage response = await PostAsync(
                "token?grant_type=pkce", new { auth_code = code, code_verifier = verifier }, null, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new LifeOsException("The sign-in didn't finish. Try again.");
            }

            await KeepAsync(response, cancellationToken);
        }
        finally
        {
            _one.Release();
        }
    }

    /// <summary>A token the API takes now, renewed when it's about to end or when <paramref name="renew"/> says it was refused.</summary>
    public async Task<string> TokenAsync(bool renew, CancellationToken cancellationToken)
    {
        string? refused = renew ? _access : null;
        await _one.WaitAsync(cancellationToken);
        try
        {
            // Another call may have renewed it while this one waited.
            if (_access is not null && _access != refused && _expires - clock.GetUtcNow() > TimeSpan.FromMinutes(1))
            {
                return _access;
            }

            if (_refresh is null)
            {
                throw new SignedOutException("Sign in to see your tasks.");
            }

            using HttpResponseMessage response = await PostAsync(
                "token?grant_type=refresh_token", new { refresh_token = _refresh }, null, cancellationToken);
            if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                Forget();
                throw new SignedOutException("Your sign-in ended. Sign in again.");
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new LifeOsException($"The sign-in service couldn't answer ({(int)response.StatusCode}).");
            }

            return await KeepAsync(response, cancellationToken);
        }
        finally
        {
            _one.Release();
        }
    }

    /// <summary>
    /// Signs out this computer only. Supabase's default ends every session of the account, the web's
    /// and the connected agents' too.
    /// </summary>
    public async Task SignOutAsync(CancellationToken cancellationToken)
    {
        try
        {
            string access = await TokenAsync(false, cancellationToken);
            (await PostAsync("logout?scope=local", new { }, access, cancellationToken)).Dispose();
        }
        catch (LifeOsException)
        {
            // Offline or already ended: forgetting the token here is what matters.
        }
        finally
        {
            Forget();
        }
    }

    private void Forget()
    {
        _access = _refresh = null;
        store.Write(null);
    }

    private async Task<string> KeepAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        Tokens tokens = await response.Content.ReadFromJsonAsync<Tokens>(cancellationToken)
            ?? throw new LifeOsException("The sign-in service sent an empty answer.");
        _access = tokens.AccessToken;
        _refresh = tokens.RefreshToken;
        _expires = clock.GetUtcNow().AddSeconds(tokens.ExpiresIn);
        store.Write(_refresh);
        return _access;
    }

    private async Task<HttpResponseMessage> PostAsync(string path, object body, string? access, CancellationToken cancellationToken)
    {
        PublicConfig site = await config(cancellationToken);
        using HttpRequestMessage request = new(HttpMethod.Post, $"{site.SupabaseUrl.TrimEnd('/')}/auth/v1/{path}");
        request.Headers.Add("apikey", site.SupabaseAnonKey);
        if (access is not null)
        {
            request.Headers.Authorization = new("Bearer", access);
        }

        request.Content = JsonContent.Create(body);
        return await Web.SendAsync(http, request, cancellationToken);
    }

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private sealed record Tokens(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("refresh_token")] string RefreshToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);
}
