namespace HiTechCloud.Core;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

/// <summary>A request typed by the user in "HiTechCloud: Call API".</summary>
public sealed record ApiCall(HttpMethod Method, string Path, JsonNode? Body)
{
    /// <summary>Paths offered as suggestions (read-only).</summary>
    public static IReadOnlyList<string> CommonPaths { get; } = new[] { "/details", "/service", "/domain", "/dns", "/invoice", "/tickets", "/balance" };

    public static IReadOnlyList<string> Methods { get; } = new[] { "GET", "POST", "PUT", "PATCH", "DELETE" };

    private static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>True for methods that change data; the extension asks for confirmation before sending them.</summary>
    public bool IsWrite => this.Method != HttpMethod.Get;

    /// <summary>
    /// Parses "GET /service" or "POST /tickets {json}". The method defaults to GET; the path must start with "/";
    /// a body is only accepted for non-GET methods and must be valid JSON.
    /// </summary>
    public static ApiCall Parse(string input)
    {
        string text = (input ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            throw new FormatException("Enter a path such as /details or a request such as POST /tickets {\"subject\":\"...\"}.");
        }

        string method = "GET";
        string first = text.Split(new[] { ' ', '\t' }, 2)[0];
        if (Methods.Contains(first.ToUpperInvariant()))
        {
            method = first.ToUpperInvariant();
            text = text.Substring(first.Length).TrimStart();
        }

        int split = text.IndexOfAny(new[] { ' ', '\t', '\n', '\r' });
        string path = split < 0 ? text : text.Substring(0, split);
        string rest = split < 0 ? string.Empty : text.Substring(split).Trim();
        if (!path.StartsWith("/", StringComparison.Ordinal))
        {
            throw new FormatException("The path must start with \"/\".");
        }

        if (path.Contains("://", StringComparison.Ordinal) || path.StartsWith("//", StringComparison.Ordinal))
        {
            throw new FormatException("Only User API paths are allowed, not full URLs.");
        }

        JsonNode? body = null;
        if (rest.Length > 0)
        {
            if (method == "GET")
            {
                throw new FormatException("GET requests cannot have a body.");
            }

            try
            {
                body = JsonNode.Parse(rest);
            }
            catch (JsonException ex)
            {
                throw new FormatException("The body is not valid JSON: " + ex.Message, ex);
            }
        }

        return new ApiCall(new HttpMethod(method), path, body);
    }

    public static string Format(JsonNode? node) => node is null ? "null" : node.ToJsonString(Pretty);

    public override string ToString() => $"{this.Method.Method} {this.Path}";
}
