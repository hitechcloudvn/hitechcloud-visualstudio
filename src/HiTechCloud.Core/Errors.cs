namespace HiTechCloud.Core;

using System;
using System.Text.Json.Nodes;

/// <summary>Non-2xx response from the HiTechCloud User API.</summary>
public sealed class ApiException : Exception
{
    public ApiException(int status, string message, JsonNode? body, TimeSpan? retryAfter = null)
        : base(message)
    {
        this.Status = status;
        this.Body = body;
        this.RetryAfter = retryAfter;
    }

    public int Status { get; }

    public JsonNode? Body { get; }

    public TimeSpan? RetryAfter { get; }

    public bool IsUnauthorized => this.Status == 401;

    public bool IsForbidden => this.Status == 403;

    public bool IsNotFound => this.Status == 404;

    public bool IsRateLimited => this.Status == 429;

    /// <summary>Best-effort message from common error shapes: {error}, {message}, {errors:[..]}, or plain text.</summary>
    public static string ExtractMessage(JsonNode? body, string fallback)
    {
        switch (body)
        {
            case JsonValue value when value.TryGetValue(out string? text) && !string.IsNullOrWhiteSpace(text):
                return text.Length > 300 ? text.Substring(0, 300) : text;
            case JsonObject obj:
                foreach (string key in new[] { "error_description", "message", "error", "msg" })
                {
                    if (obj[key] is JsonValue v && v.TryGetValue(out string? s) && !string.IsNullOrWhiteSpace(s))
                    {
                        return s;
                    }
                }

                if (obj["error"] is JsonArray errorArray && errorArray.Count > 0)
                {
                    return ExtractMessage(errorArray[0], fallback);
                }

                if (obj["errors"] is JsonArray errors && errors.Count > 0)
                {
                    return ExtractMessage(errors[0], fallback);
                }

                return fallback;
            default:
                return fallback;
        }
    }
}

/// <summary>The request never produced an HTTP response (DNS, TLS, timeout, connection reset).</summary>
public sealed class NetworkException : Exception
{
    public NetworkException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }
}
