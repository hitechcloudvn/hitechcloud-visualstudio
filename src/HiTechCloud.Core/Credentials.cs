namespace HiTechCloud.Core;

using System;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>How the user signed in.</summary>
public enum CredentialKind
{
    /// <summary>Personal access token (hbuat_...) created on my.hitechcloud.vn → API &amp; MCP.</summary>
    PersonalAccessToken,

    /// <summary>Session token from POST /login (email + password, with 2FA when enabled).</summary>
    Session,
}

/// <summary>Credentials sent as <c>Authorization: Bearer</c>. Never logged.</summary>
public sealed record Credentials(
    [property: JsonPropertyName("kind")] CredentialKind Kind,
    [property: JsonPropertyName("token")] string Token,
    [property: JsonPropertyName("refresh")] string? Refresh = null)
{
    private static readonly JsonSerializerOptions Options = new() { Converters = { new JsonStringEnumConverter() } };

    public static Credentials PersonalToken(string token)
    {
        string trimmed = (token ?? string.Empty).Trim();
        if (trimmed.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed.Substring(7).Trim();
        }

        if (trimmed.Length < 8 || trimmed.IndexOfAny(new[] { ' ', '\r', '\n', '\t' }) >= 0)
        {
            throw new ArgumentException("The personal access token looks invalid.", nameof(token));
        }

        return new Credentials(CredentialKind.PersonalAccessToken, trimmed);
    }

    /// <summary>Serialises for a protected store (DPAPI / Credential Manager).</summary>
    public string Serialize() => JsonSerializer.Serialize(this, Options);

    /// <summary>Returns null for empty or unreadable data so a corrupt store means "signed out".</summary>
    public static Credentials? Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            Credentials? value = JsonSerializer.Deserialize<Credentials>(json!, Options);
            return value is null || string.IsNullOrEmpty(value.Token) ? null : value;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Short hint for display, never the token itself.</summary>
    public string Hint => this.Token.Length <= 10 ? "…" : this.Token.Substring(0, 6) + "…" + this.Token.Substring(this.Token.Length - 4);

    public override string ToString() => $"{this.Kind} {this.Hint}";
}

/// <summary>Persists credentials. The Visual Studio extension implements it with Windows DPAPI.</summary>
public interface ICredentialStore
{
    Credentials? Load();

    void Save(Credentials credentials);

    void Clear();
}

/// <summary>Process-local store used by tests and as a fallback.</summary>
public sealed class InMemoryCredentialStore : ICredentialStore
{
    private Credentials? value;

    public Credentials? Load() => this.value;

    public void Save(Credentials credentials) => this.value = credentials;

    public void Clear() => this.value = null;
}
