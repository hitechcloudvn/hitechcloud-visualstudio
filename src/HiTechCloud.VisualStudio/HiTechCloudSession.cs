namespace HiTechCloud.VisualStudio;

using System;
using System.Net;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using HiTechCloud.Core;

/// <summary>Holds the signed-in User API client for the whole extension.</summary>
internal sealed class HiTechCloudSession : IDisposable
{
    private readonly ICredentialStore store;
    private readonly HttpClient http;

    public HiTechCloudSession(ICredentialStore store)
    {
        this.store = store;
        this.http = new HttpClient(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All }) { Timeout = Timeout.InfiniteTimeSpan };
        string baseUrl = Endpoints.ResolveBaseUrl(null, Environment.GetEnvironmentVariable("HITECHCLOUD_API_URL"), Environment.GetEnvironmentVariable("HITECHCLOUD_ENVIRONMENT"));
        this.Client = new HiTechCloudClient(this.http, new ClientOptions
        {
            BaseUrl = baseUrl,
            UserAgent = "hitechcloud-visualstudio/" + typeof(HiTechCloudSession).Assembly.GetName().Version,
            CredentialsChanged = c => this.store.Save(c),
        }, store.Load());
    }

    /// <summary>Raised after sign-in or sign-out.</summary>
    public event EventHandler? Changed;

    /// <summary>Raised when the user asks for fresh data (Refresh command).</summary>
    public event EventHandler? RefreshRequested;

    public void RequestRefresh() => this.RefreshRequested?.Invoke(this, EventArgs.Empty);

    public HiTechCloudClient Client { get; }

    public bool IsSignedIn => this.Client.HasCredentials;

    /// <summary>Verifies a personal access token with GET /details, then stores it. Throws on failure.</summary>
    public async Task<ClientDetails> SignInWithTokenAsync(string token, CancellationToken cancellationToken)
    {
        Credentials credentials = Credentials.PersonalToken(token);
        Credentials? previous = this.Client.Credentials;
        this.Client.Credentials = credentials;
        try
        {
            JsonNode? details = await this.Client.GetAsync("/details", cancellationToken);
            this.store.Save(credentials);
            this.Changed?.Invoke(this, EventArgs.Empty);
            return Models.ParseDetails(details);
        }
        catch
        {
            this.Client.Credentials = previous;
            throw;
        }
    }

    public async Task SignOutAsync(CancellationToken cancellationToken)
    {
        await this.Client.LogoutAsync(cancellationToken);
        this.store.Clear();
        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Human-readable error for prompts and the output window.</summary>
    public static string Describe(Exception error) => error switch
    {
        ApiException { IsUnauthorized: true } => Strings.ErrorUnauthorized,
        ApiException { IsForbidden: true } => Strings.ErrorForbidden,
        ApiException { IsRateLimited: true } => Strings.ErrorRateLimited,
        ApiException api => string.Format(System.Globalization.CultureInfo.CurrentCulture, Strings.ErrorApi, api.Status, api.Message),
        NetworkException net => string.Format(System.Globalization.CultureInfo.CurrentCulture, Strings.ErrorNetwork, net.Message),
        ArgumentException arg => arg.Message,
        FormatException fmt => fmt.Message,
        _ => error.Message,
    };

    public void Dispose() => this.http.Dispose();
}
