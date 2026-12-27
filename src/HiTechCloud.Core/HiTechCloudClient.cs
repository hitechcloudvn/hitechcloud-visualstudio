namespace HiTechCloud.Core;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

/// <summary>Result of <see cref="HiTechCloudClient.LoginAsync"/>.</summary>
public sealed record LoginResult(bool MfaRequired, Credentials? Credentials, string? Message)
{
    public static LoginResult Ok(Credentials credentials) => new(false, credentials, null);

    public static LoginResult NeedsMfa(string? message) => new(true, null, message);
}

/// <summary>Options for <see cref="HiTechCloudClient"/>.</summary>
public sealed class ClientOptions
{
    public string BaseUrl { get; set; } = Endpoints.Production;

    public string UserAgent { get; set; } = "hitechcloud-visualstudio";

    public int MaxRetries { get; set; } = 3;

    public TimeSpan BaseDelay { get; set; } = TimeSpan.FromMilliseconds(500);

    public TimeSpan MaxDelay { get; set; } = TimeSpan.FromSeconds(30);

    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Injected for tests.</summary>
    public Func<TimeSpan, CancellationToken, Task> Delay { get; set; } = Task.Delay;

    /// <summary>Injected for tests; returns a number in [0, 1).</summary>
    public Func<double> Random { get; set; } = () => System.Random.Shared.NextDouble();

    /// <summary>Called after a session refresh so the caller can persist new tokens.</summary>
    public Action<Credentials>? CredentialsChanged { get; set; }
}

/// <summary>
/// Minimal client for the HiTechCloud User API with retries (429/5xx), Retry-After, session refresh and 2FA login.
/// It has no Visual Studio dependency so it is unit tested on Linux.
/// </summary>
public sealed class HiTechCloudClient
{
    private static readonly Regex MfaPattern = new("mfa|2fa|two[\\s_-]?factor|otp|verification[\\s_-]?code|authenticator", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private readonly HttpClient http;
    private readonly ClientOptions options;
    private readonly SemaphoreSlim refreshLock = new(1, 1);

    public HiTechCloudClient(HttpClient http, ClientOptions options, Credentials? credentials = null)
    {
        this.http = http ?? throw new ArgumentNullException(nameof(http));
        this.options = options ?? throw new ArgumentNullException(nameof(options));
        this.BaseUrl = options.BaseUrl.TrimEnd('/');
        this.Credentials = credentials;
    }

    public string BaseUrl { get; }

    public Credentials? Credentials { get; set; }

    public bool HasCredentials => this.Credentials is not null;

    public Task<JsonNode?> GetAsync(string path, CancellationToken cancellationToken = default)
        => this.SendAsync(HttpMethod.Get, path, null, cancellationToken);

    /// <summary>Sends a request; retries 429 and (for idempotent methods) 502/503/504; refreshes a session once on 401.</summary>
    public async Task<JsonNode?> SendAsync(HttpMethod method, string path, JsonNode? body, CancellationToken cancellationToken = default, bool anonymous = false, bool retry = true, IEnumerable<KeyValuePair<string, string?>>? query = null)
    {
        Uri url = Endpoints.BuildUrl(this.BaseUrl, path, query);
        int maxRetries = retry ? this.options.MaxRetries : 0;
        bool refreshed = false;
        for (int attempt = 0; ; attempt++)
        {
            HttpResponseMessage response;
            try
            {
                response = await this.SendOnceAsync(method, url, body, anonymous, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
            {
                if (RetryPolicy.IsIdempotent(method) && attempt < maxRetries)
                {
                    await this.options.Delay(this.DelayFor(attempt, null), cancellationToken).ConfigureAwait(false);
                    continue;
                }

                string reason = ex is TaskCanceledException ? "timed out" : ex.Message;
                throw new NetworkException($"Request to {method.Method} {path} failed: {reason}", ex);
            }

            using (response)
            {
                int status = (int)response.StatusCode;
                if (status == 401 && !refreshed && !anonymous && await this.TryRefreshAsync(cancellationToken).ConfigureAwait(false))
                {
                    refreshed = true;
                    attempt--;
                    continue;
                }

                TimeSpan? retryAfter = RetryPolicy.ParseRetryAfter(response.Headers.RetryAfter?.ToString(), DateTimeOffset.UtcNow);
                if (RetryPolicy.IsRetryableStatus(status, method) && attempt < maxRetries)
                {
                    await this.options.Delay(this.DelayFor(attempt, retryAfter), cancellationToken).ConfigureAwait(false);
                    continue;
                }

                string text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                JsonNode? parsed = ParseBody(text, response.IsSuccessStatusCode, url);
                if (!response.IsSuccessStatusCode)
                {
                    string fallback = $"HTTP {status} {response.ReasonPhrase}".Trim();
                    throw new ApiException(status, ApiException.ExtractMessage(parsed, fallback), parsed, retryAfter);
                }

                return parsed;
            }
        }
    }

    /// <summary>
    /// POST /login. When the account has 2FA and no code was given, returns <see cref="LoginResult.MfaRequired"/>;
    /// call again with the code (sent as both <c>code</c> and <c>mfa</c>).
    /// </summary>
    public async Task<LoginResult> LoginAsync(string username, string password, string? code = null, CancellationToken cancellationToken = default)
    {
        var body = new JsonObject { ["username"] = username, ["password"] = password };
        if (code is not null)
        {
            body["code"] = code;
            body["mfa"] = code;
        }

        JsonNode? result;
        try
        {
            result = await this.SendAsync(HttpMethod.Post, "/login", body, cancellationToken, anonymous: true, retry: false).ConfigureAwait(false);
        }
        catch (ApiException ex) when (code is null && LooksLikeMfa(ex.Body))
        {
            return LoginResult.NeedsMfa(ex.Message);
        }

        (string Token, string? Refresh)? tokens = ReadTokens(result);
        if (tokens is not null)
        {
            var credentials = new Credentials(CredentialKind.Session, tokens.Value.Token, tokens.Value.Refresh);
            this.Credentials = credentials;
            return LoginResult.Ok(credentials);
        }

        if (LooksLikeMfa(result))
        {
            string message = ApiException.ExtractMessage(result, string.Empty);
            return LoginResult.NeedsMfa(message.Length == 0 ? null : message);
        }

        throw new ApiException(200, ApiException.ExtractMessage(result, "Login response did not contain a token"), result);
    }

    /// <summary>POST /token with the stored refresh token. Returns false when no refresh is possible.</summary>
    public async Task<bool> RefreshAsync(CancellationToken cancellationToken = default)
    {
        Credentials? current = this.Credentials;
        if (current is null || current.Kind != CredentialKind.Session || string.IsNullOrEmpty(current.Refresh))
        {
            return false;
        }

        JsonNode? result = await this.SendAsync(
            HttpMethod.Post,
            "/token",
            new JsonObject { ["refresh_token"] = current.Refresh },
            cancellationToken,
            anonymous: true,
            query: new[] { new KeyValuePair<string, string?>("refresh_token", current.Refresh) }).ConfigureAwait(false);
        (string Token, string? Refresh)? tokens = ReadTokens(result);
        if (tokens is null)
        {
            return false;
        }

        var next = new Credentials(CredentialKind.Session, tokens.Value.Token, tokens.Value.Refresh ?? current.Refresh);
        this.Credentials = next;
        this.options.CredentialsChanged?.Invoke(next);
        return true;
    }

    /// <summary>Revokes a session (best effort). Personal tokens are revoked on my.hitechcloud.vn.</summary>
    public async Task LogoutAsync(CancellationToken cancellationToken = default)
    {
        Credentials? current = this.Credentials;
        if (current?.Kind == CredentialKind.Session)
        {
            try
            {
                JsonNode? body = current.Refresh is null ? null : new JsonObject { ["refresh_token"] = current.Refresh };
                await this.SendAsync(HttpMethod.Post, "/revoke", body, cancellationToken, retry: false).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is ApiException || ex is NetworkException)
            {
                // Best effort: the local sign-out still happens.
            }
        }

        this.Credentials = null;
    }

    /// <summary>Heuristic: the server signals a second factor via a field name or message mentioning MFA/2FA/OTP.</summary>
    public static bool LooksLikeMfa(JsonNode? node)
    {
        switch (node)
        {
            case JsonValue value when value.TryGetValue(out string? text):
                return MfaPattern.IsMatch(text);
            case JsonObject obj:
                foreach (KeyValuePair<string, JsonNode?> pair in obj)
                {
                    if (MfaPattern.IsMatch(pair.Key) && !IsFalsy(pair.Value))
                    {
                        return true;
                    }

                    if (pair.Value is JsonValue v && v.TryGetValue(out string? s) && MfaPattern.IsMatch(s))
                    {
                        return true;
                    }

                    if (pair.Value is JsonArray array && array.OfType<JsonValue>().Any(e => e.TryGetValue(out string? t) && MfaPattern.IsMatch(t)))
                    {
                        return true;
                    }
                }

                return false;
            default:
                return false;
        }
    }

    private static bool IsFalsy(JsonNode? node)
    {
        if (node is null)
        {
            return true;
        }

        if (node is JsonValue v)
        {
            if (v.TryGetValue(out bool b))
            {
                return !b;
            }

            if (v.TryGetValue(out int i))
            {
                return i == 0;
            }
        }

        return false;
    }

    private static (string Token, string? Refresh)? ReadTokens(JsonNode? node)
    {
        if (node is not JsonObject obj || obj["token"] is not JsonValue tv || !tv.TryGetValue(out string? token) || string.IsNullOrEmpty(token))
        {
            return null;
        }

        string? refresh = new[] { obj["refresh"], obj["refresh_token"] }
            .OfType<JsonValue>()
            .Select(v => v.TryGetValue(out string? s) ? s : null)
            .FirstOrDefault(s => !string.IsNullOrEmpty(s));
        return (token!, refresh);
    }

    private static JsonNode? ParseBody(string text, bool success, Uri url)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return new JsonObject();
        }

        try
        {
            return JsonNode.Parse(text);
        }
        catch (JsonException)
        {
            if (success)
            {
                string start = text.Length > 40 ? text.Substring(0, 40) : text;
                throw new NetworkException($"Expected JSON from {url.Host} but received {start}…");
            }

            return JsonValue.Create(text);
        }
    }

    private async Task<HttpResponseMessage> SendOnceAsync(HttpMethod method, Uri url, JsonNode? body, bool anonymous, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.UserAgent.ParseAdd(this.options.UserAgent);
        if (!anonymous && this.Credentials is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", this.Credentials.Token);
        }

        if (body is not null && method != HttpMethod.Get)
        {
            request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(this.options.Timeout);
        return await this.http.SendAsync(request, HttpCompletionOption.ResponseContentRead, timeout.Token).ConfigureAwait(false);
    }

    private async Task<bool> TryRefreshAsync(CancellationToken cancellationToken)
    {
        if (this.Credentials?.Kind != CredentialKind.Session)
        {
            return false;
        }

        await this.refreshLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await this.RefreshAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is ApiException || ex is NetworkException)
        {
            return false;
        }
        finally
        {
            this.refreshLock.Release();
        }
    }

    private TimeSpan DelayFor(int attempt, TimeSpan? retryAfter)
    {
        if (retryAfter is not null)
        {
            return retryAfter.Value < this.options.MaxDelay ? retryAfter.Value : this.options.MaxDelay;
        }

        return RetryPolicy.Backoff(attempt, this.options.BaseDelay, this.options.MaxDelay, this.options.Random());
    }
}
