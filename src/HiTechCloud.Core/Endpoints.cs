namespace HiTechCloud.Core;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

/// <summary>Well-known HiTechCloud endpoints. The User API paths are identical on every base URL.</summary>
public static class Endpoints
{
    public const string Production = "https://api.hitechcloud.vn/api";
    public const string Ote = "https://ote.hitechcloud.vn/api";
    public const string Legacy = Production;

    /// <summary>Customer portal used for "Open in browser" links and for creating personal access tokens.</summary>
    public const string Portal = "https://my.hitechcloud.vn";

    /// <summary>Customer MCP server (Streamable HTTP, OAuth 2.1 + PKCE, dynamic client registration).</summary>
    public const string McpUrl = "https://mcp.hitechcloud.vn/mcp";

    /// <summary>OpenAI-compatible AI Gateway of HiTechCloud AI Hub.</summary>
    public const string AiGatewayUrl = "https://ai-hub.hitechcloud.vn/gateway/v1";

    public const string AiHub = "https://ai-hub.hitechcloud.vn";
    public const string Docs = "https://developers.hitechcloud.vn/ket-noi-mcp";

    /// <summary>Named API environments.</summary>
    public static IReadOnlyDictionary<string, string> Environments { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["production"] = Production,
        ["ote"] = Ote,
        ["legacy"] = Legacy,
    };

    /// <summary>
    /// Resolves the User API base URL. Precedence: explicit override, then HITECHCLOUD_API_URL,
    /// then a named environment, then production. The result never ends with a slash.
    /// </summary>
    public static string ResolveBaseUrl(string? overrideUrl, string? environmentVariable, string? environment)
    {
        string? explicitUrl = new[] { overrideUrl, environmentVariable }
            .Select(v => v?.Trim())
            .FirstOrDefault(v => !string.IsNullOrEmpty(v));
        if (explicitUrl is not null)
        {
            if (!Uri.TryCreate(explicitUrl, UriKind.Absolute, out Uri? uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            {
                throw new ArgumentException($"Unsupported API URL: {explicitUrl}", nameof(overrideUrl));
            }

            return uri.ToString().TrimEnd('/');
        }

        return environment is not null && Environments.TryGetValue(environment, out string? url) ? url : Production;
    }

    /// <summary>
    /// Joins a base URL and a User API path. A leading <c>/api</c> prefix (as used in the OpenAPI document)
    /// is removed because every base URL already points at the API root.
    /// </summary>
    public static Uri BuildUrl(string baseUrl, string path, IEnumerable<KeyValuePair<string, string?>>? query = null)
    {
        string normalized = (path ?? string.Empty).Trim();
        if (!normalized.StartsWith("/", StringComparison.Ordinal))
        {
            normalized = "/" + normalized;
        }

        if (normalized == "/api" || normalized.StartsWith("/api/", StringComparison.Ordinal))
        {
            normalized = normalized.Length == 4 ? "/" : normalized.Substring(4);
        }

        var builder = new StringBuilder(baseUrl.TrimEnd('/')).Append(normalized);
        if (query is not null)
        {
            char separator = normalized.Contains('?', StringComparison.Ordinal) ? '&' : '?';
            foreach (KeyValuePair<string, string?> pair in query)
            {
                if (pair.Value is null)
                {
                    continue;
                }

                builder.Append(separator).Append(Uri.EscapeDataString(pair.Key)).Append('=').Append(Uri.EscapeDataString(pair.Value));
                separator = '&';
            }
        }

        return new Uri(builder.ToString());
    }

    /// <summary>Encodes one path segment (service id, domain id ...).</summary>
    public static string Segment(string value) => Uri.EscapeDataString(value);
}
