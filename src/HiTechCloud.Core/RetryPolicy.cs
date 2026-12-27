namespace HiTechCloud.Core;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;

/// <summary>Retry rules shared with the HiTechCloud VS Code extension and CLI.</summary>
public static class RetryPolicy
{
    private static readonly HashSet<string> Idempotent = new(StringComparer.OrdinalIgnoreCase) { "GET", "HEAD", "OPTIONS", "PUT", "DELETE" };

    public static bool IsIdempotent(HttpMethod method) => Idempotent.Contains(method.Method);

    /// <summary>429 is always retryable; 502/503/504 only for idempotent methods.</summary>
    public static bool IsRetryableStatus(int status, HttpMethod method)
        => status == 429 || ((status == 502 || status == 503 || status == 504) && IsIdempotent(method));

    /// <summary>Parses Retry-After (delta seconds or HTTP date). Returns null when missing or invalid.</summary>
    public static TimeSpan? ParseRetryAfter(string? header, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(header))
        {
            return null;
        }

        string value = header!.Trim();
        if (double.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double seconds) && seconds >= 0)
        {
            return TimeSpan.FromMilliseconds(Math.Round(seconds * 1000));
        }

        if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset date))
        {
            TimeSpan delta = date - now;
            return delta < TimeSpan.Zero ? TimeSpan.Zero : delta;
        }

        return null;
    }

    /// <summary>Exponential backoff with jitter on the upper half: delay in [d/2, d].</summary>
    public static TimeSpan Backoff(int attempt, TimeSpan baseDelay, TimeSpan maxDelay, double random)
    {
        double exp = Math.Min(maxDelay.TotalMilliseconds, baseDelay.TotalMilliseconds * Math.Pow(2, attempt));
        return TimeSpan.FromMilliseconds(Math.Round((exp / 2) + (exp / 2 * random)));
    }
}
