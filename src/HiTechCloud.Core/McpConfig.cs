namespace HiTechCloud.Core;

using System;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

/// <summary>Where Visual Studio reads MCP servers from (in this order).</summary>
public enum McpConfigScope
{
    /// <summary><c>%USERPROFILE%\.mcp.json</c>: every solution, this user.</summary>
    User,

    /// <summary><c>&lt;solution&gt;\.vs\mcp.json</c>: this solution, this user (not committed).</summary>
    SolutionUser,

    /// <summary><c>&lt;solution&gt;\.mcp.json</c>: this solution, can be committed.</summary>
    Solution,
}

/// <summary>Outcome of <see cref="McpConfig.Merge"/>.</summary>
public enum McpMergeStatus
{
    Added,
    Updated,
    Unchanged,
    Invalid,
}

public sealed record McpMergeResult(McpMergeStatus Status, string Text, string? Reason = null);

/// <summary>
/// Builds and merges the Visual Studio MCP configuration (<c>{"servers": {...}}</c>, the same schema as VS Code).
/// Never writes a token: the default entry uses OAuth, which Visual Studio starts from the CodeLens
/// "Authentication Required" / "Manage Authentication" in the file.
/// </summary>
public static class McpConfig
{
    public const string ServerName = "hitechcloud";

    private static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string FilePath(McpConfigScope scope, string userProfile, string? solutionDirectory)
    {
        switch (scope)
        {
            case McpConfigScope.User:
                return Path.Combine(userProfile, ".mcp.json");
            case McpConfigScope.SolutionUser:
                return Path.Combine(RequireSolution(solutionDirectory), ".vs", "mcp.json");
            case McpConfigScope.Solution:
                return Path.Combine(RequireSolution(solutionDirectory), ".mcp.json");
            default:
                throw new ArgumentOutOfRangeException(nameof(scope));
        }
    }

    /// <summary>The <c>hitechcloud</c> server entry.</summary>
    public static JsonObject ServerEntry(string url = Endpoints.McpUrl) => new() { ["type"] = "http", ["url"] = url };

    /// <summary>A complete file with only the HiTechCloud server, for copy and paste.</summary>
    public static string Snippet(string url = Endpoints.McpUrl)
        => Serialize(new JsonObject { ["servers"] = new JsonObject { [ServerName] = ServerEntry(url) } });

    /// <summary>
    /// Adds or updates the <c>hitechcloud</c> entry. Other servers and top-level keys (for example <c>inputs</c>)
    /// are preserved. Files that are not plain JSON objects (comments, arrays) are reported as invalid, never rewritten.
    /// </summary>
    public static McpMergeResult Merge(string? existing, string url = Endpoints.McpUrl)
    {
        JsonObject entry = ServerEntry(url);
        if (string.IsNullOrWhiteSpace(existing))
        {
            return new McpMergeResult(McpMergeStatus.Added, Snippet(url));
        }

        JsonNode? parsed;
        try
        {
            parsed = JsonNode.Parse(existing!, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Disallow });
        }
        catch (JsonException)
        {
            return new McpMergeResult(McpMergeStatus.Invalid, existing!, "not-json");
        }

        if (parsed is not JsonObject document)
        {
            return new McpMergeResult(McpMergeStatus.Invalid, existing!, "not-object");
        }

        JsonNode? rawServers = document["servers"];
        if (rawServers is not null && rawServers is not JsonObject)
        {
            return new McpMergeResult(McpMergeStatus.Invalid, existing!, "servers-not-object");
        }

        var servers = (JsonObject?)rawServers ?? new JsonObject();
        JsonNode? previous = servers[ServerName];
        if (previous is not null && JsonNode.DeepEquals(previous, entry))
        {
            return new McpMergeResult(McpMergeStatus.Unchanged, existing!);
        }

        servers[ServerName] = entry;
        if (rawServers is null)
        {
            document["servers"] = servers;
        }

        return new McpMergeResult(previous is null ? McpMergeStatus.Added : McpMergeStatus.Updated, Serialize(document));
    }

    /// <summary>Reads, merges and writes a config file atomically (temp file + replace).</summary>
    public static McpMergeResult WriteFile(string path, string url = Endpoints.McpUrl)
    {
        string? existing = File.Exists(path) ? File.ReadAllText(path) : null;
        McpMergeResult result = Merge(existing, url);
        if (result.Status is McpMergeStatus.Added or McpMergeStatus.Updated)
        {
            string? directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string temp = path + ".tmp-" + Guid.NewGuid().ToString("N");
            File.WriteAllText(temp, result.Text);
            File.Move(temp, path, overwrite: true);
        }

        return result;
    }

    private static string Serialize(JsonNode node) => node.ToJsonString(Pretty).Replace("\r\n", "\n", StringComparison.Ordinal) + "\n";

    private static string RequireSolution(string? solutionDirectory)
        => string.IsNullOrWhiteSpace(solutionDirectory) ? throw new InvalidOperationException("Open a solution or folder first.") : solutionDirectory!;
}
