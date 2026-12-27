namespace HiTechCloud.Core.Tests;

using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text.Json.Nodes;
using Xunit;

public class EndpointsTests
{
    [Theory]
    [InlineData(null, null, null, "https://api.hitechcloud.vn/api")]
    [InlineData(null, null, "ote", "https://ote.hitechcloud.vn/api")]
    [InlineData(null, null, "unknown", "https://api.hitechcloud.vn/api")]
    [InlineData(null, "https://env.example.test/", "ote", "https://env.example.test")]
    [InlineData("https://override.example.test/api/", "https://env.example.test", null, "https://override.example.test/api")]
    [InlineData("  ", "", "legacy", "https://api.hitechcloud.vn/api")]
    public void ResolvesBaseUrl(string? overrideUrl, string? env, string? name, string expected)
        => Assert.Equal(expected, Endpoints.ResolveBaseUrl(overrideUrl, env, name));

    [Fact]
    public void RejectsNonHttpBaseUrl() => Assert.Throws<ArgumentException>(() => Endpoints.ResolveBaseUrl("ftp://x.example.test", null, null));

    [Theory]
    [InlineData("/details", "https://a.test/details")]
    [InlineData("details", "https://a.test/details")]
    [InlineData("/api/service/1", "https://a.test/service/1")]
    [InlineData("/api", "https://a.test/")]
    [InlineData("/apis", "https://a.test/apis")]
    public void BuildsUrls(string path, string expected) => Assert.Equal(expected, Endpoints.BuildUrl("https://a.test/", path).ToString());

    [Fact]
    public void EncodesQuery()
    {
        Uri url = Endpoints.BuildUrl("https://a.test", "/x", new[] { new KeyValuePair<string, string?>("q", "a b&c"), new KeyValuePair<string, string?>("skip", null) });
        Assert.Equal("https://a.test/x?q=a%20b%26c", url.AbsoluteUri);
    }

    [Fact]
    public void PublicEndpointsAreTheCustomerOnes()
    {
        Assert.Equal("https://api.hitechcloud.vn/api/details", Endpoints.BuildUrl(Endpoints.Production, "/api/details").ToString());
        Assert.Equal("https://mcp.hitechcloud.vn/mcp", Endpoints.McpUrl);
        Assert.Equal("https://ai-hub.hitechcloud.vn/gateway/v1", Endpoints.AiGatewayUrl);
    }
}

public class RetryPolicyTests
{
    [Theory]
    [InlineData(429, "POST", true)]
    [InlineData(503, "GET", true)]
    [InlineData(503, "POST", false)]
    [InlineData(500, "GET", false)]
    [InlineData(504, "DELETE", true)]
    public void RetryableStatus(int status, string method, bool expected)
        => Assert.Equal(expected, RetryPolicy.IsRetryableStatus(status, new HttpMethod(method)));

    [Fact]
    public void ParsesRetryAfter()
    {
        var now = new DateTimeOffset(2026, 12, 27, 0, 0, 0, TimeSpan.Zero);
        Assert.Equal(TimeSpan.FromSeconds(1.5), RetryPolicy.ParseRetryAfter("1.5", now));
        Assert.Equal(TimeSpan.FromSeconds(30), RetryPolicy.ParseRetryAfter("Sun, 27 Dec 2026 00:00:30 GMT", now));
        Assert.Equal(TimeSpan.Zero, RetryPolicy.ParseRetryAfter("Sat, 26 Dec 2026 00:00:00 GMT", now));
        Assert.Null(RetryPolicy.ParseRetryAfter("soon", now));
        Assert.Null(RetryPolicy.ParseRetryAfter(null, now));
    }

    [Fact]
    public void BackoffIsCapped()
        => Assert.Equal(TimeSpan.FromSeconds(30), RetryPolicy.Backoff(20, TimeSpan.FromMilliseconds(500), TimeSpan.FromSeconds(30), 1.0));
}

public class CredentialsTests
{
    [Fact]
    public void RoundTripsAndHidesToken()
    {
        var credentials = new Credentials(CredentialKind.Session, "abcdefghijklmnop", "refresh");
        Assert.Equal(credentials, Credentials.Deserialize(credentials.Serialize()));
        Assert.DoesNotContain("ghijkl", credentials.ToString(), StringComparison.Ordinal);
        Assert.Equal("abcdef…mnop", credentials.Hint);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{\"kind\":\"Session\",\"token\":\"\"}")]
    public void CorruptStoreMeansSignedOut(string? json) => Assert.Null(Credentials.Deserialize(json));

    [Fact]
    public void PersonalTokenAcceptsBearerPrefix() => Assert.Equal("hbuat_abcdef12", Credentials.PersonalToken("  Bearer hbuat_abcdef12 ").Token);

    [Theory]
    [InlineData("short")]
    [InlineData("has space inside")]
    public void PersonalTokenRejectsGarbage(string token) => Assert.Throws<ArgumentException>(() => Credentials.PersonalToken(token));

    [Fact]
    public void InMemoryStore()
    {
        var store = new InMemoryCredentialStore();
        store.Save(Credentials.PersonalToken("hbuat_abcdef12"));
        Assert.NotNull(store.Load());
        store.Clear();
        Assert.Null(store.Load());
    }
}

public class ModelsTests
{
    [Fact]
    public void ParsesListsWithNumericIds()
    {
        var services = Models.ParseServices(JsonNode.Parse("{\"services\":[{\"id\":12,\"name\":\"VPS\",\"domain\":\"a.vn\",\"status\":\"Active\",\"total\":\"100000\"},{\"name\":\"no id\"},5]}"));
        var service = Assert.Single(services);
        Assert.Equal("12", service.Id);
        Assert.Equal("VPS", service.Name);
        Assert.Equal("100000", service.Total);
        Assert.Equal("https://my.hitechcloud.vn/clientarea/services/", service.PortalUrl);
        var vps = Assert.Single(Models.ParseServices(JsonNode.Parse("{\"services\":[{\"id\":\"5\",\"category_url\":\"cloud-vps\"}]}")));
        Assert.Equal("https://my.hitechcloud.vn/clientarea/services/cloud-vps/5/", vps.PortalUrl);
    }

    [Fact]
    public void ParsesDomainsInvoicesTicketsZonesRecords()
    {
        Assert.Equal("a.vn", Assert.Single(Models.ParseDomains(JsonNode.Parse("{\"domains\":[{\"id\":\"3\",\"domain\":\"a.vn\"}]}"))).Name);
        Assert.Equal("VND", Assert.Single(Models.ParseInvoices(JsonNode.Parse("{\"invoices\":[{\"id\":7,\"currency\":\"VND\"}]}"))).Currency);
        Assert.Equal("ABC-1", Assert.Single(Models.ParseTickets(JsonNode.Parse("{\"tickets\":[{\"ticket_number\":\"ABC-1\",\"deptname\":\"Support\"}]}"))).Number);
        Assert.Single(Models.ParseDnsZones(JsonNode.Parse("{\"zones\":[{\"domain_id\":1,\"service_id\":2,\"name\":\"a.vn\"},{\"domain_id\":3}]}")));
        var record = Assert.Single(Models.ParseDnsRecords(JsonNode.Parse("{\"records\":[{\"id\":9,\"type\":\"MX\",\"content\":[10,\"mx.a.vn\"],\"ttl\":3600}]}")));
        Assert.Equal("10 mx.a.vn", record.Content);
        Assert.Equal("3600", record.Ttl);
    }

    [Fact]
    public void ParsesDetailsAndBalance()
    {
        var details = Models.ParseDetails(JsonNode.Parse("{\"client\":{\"id\":\"1\",\"firstname\":\"An\",\"lastname\":\"Nguyen\",\"email\":\"an@example.com\"}}"));
        Assert.Equal("An Nguyen <an@example.com>", details.DisplayName);
        Assert.Equal("example.com", Models.ParseDetails(JsonNode.Parse("{\"client\":{\"companyname\":\"example.com\"}}")).DisplayName);
        var balance = Models.ParseBalance(JsonNode.Parse("{\"details\":{\"currency\":\"VND\",\"acc_balance\":1000,\"acc_credit\":\"0\"}}"));
        Assert.Equal("1000", balance.AccountBalance);
    }

    [Theory]
    [InlineData("{\"nameservers\":[\"ns1.a.vn\",\"ns2.a.vn\"]}", "ns1.a.vn,ns2.a.vn")]
    [InlineData("{\"ns2\":\"b\",\"ns1\":\"a\",\"other\":\"x\"}", "a,b")]
    [InlineData("{\"nameservers\":{\"ns1\":\"a\",\"ns3\":\"\"}}", "a")]
    [InlineData("{}", "")]
    public void ParsesNameservers(string json, string expected) => Assert.Equal(expected, string.Join(",", Models.ParseNameservers(JsonNode.Parse(json))));

    [Fact]
    public void ToleratesGarbage()
    {
        Assert.Empty(Models.ParseServices(null));
        Assert.Empty(Models.ParseServices(JsonNode.Parse("[1,2]")));
        Assert.Equal("?", Models.ParseDetails(JsonNode.Parse("\"x\"")).DisplayName);
    }
}

public class McpConfigTests
{
    [Fact]
    public void SnippetUsesOAuthWithoutToken()
    {
        string snippet = McpConfig.Snippet();
        var node = JsonNode.Parse(snippet)!;
        Assert.Equal("https://mcp.hitechcloud.vn/mcp", node["servers"]!["hitechcloud"]!["url"]!.GetValue<string>());
        Assert.Equal("http", node["servers"]!["hitechcloud"]!["type"]!.GetValue<string>());
        Assert.DoesNotContain("Authorization", snippet, StringComparison.Ordinal);
        Assert.EndsWith("\n", snippet, StringComparison.Ordinal);
    }

    [Fact]
    public void MergeKeepsOtherServersAndInputs()
    {
        const string existing = "{\"inputs\":[{\"id\":\"x\"}],\"servers\":{\"github\":{\"url\":\"https://api.githubcopilot.com/mcp/\"}}}";
        McpMergeResult result = McpConfig.Merge(existing);
        Assert.Equal(McpMergeStatus.Added, result.Status);
        var node = JsonNode.Parse(result.Text)!;
        Assert.NotNull(node["servers"]!["github"]);
        Assert.NotNull(node["servers"]!["hitechcloud"]);
        Assert.NotNull(node["inputs"]);
    }

    [Fact]
    public void MergeIsIdempotentAndUpdatesOldEntry()
    {
        string once = McpConfig.Merge(null).Text;
        Assert.Equal(McpMergeStatus.Unchanged, McpConfig.Merge(once).Status);
        McpMergeResult updated = McpConfig.Merge("{\"servers\":{\"hitechcloud\":{\"url\":\"https://old.example.test\"}}}");
        Assert.Equal(McpMergeStatus.Updated, updated.Status);
        Assert.Contains("https://mcp.hitechcloud.vn/mcp", updated.Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{ // comment\n }", "not-json")]
    [InlineData("[]", "not-object")]
    [InlineData("{\"servers\":[]}", "servers-not-object")]
    public void MergeRefusesToRewriteUnknownShapes(string existing, string reason)
    {
        McpMergeResult result = McpConfig.Merge(existing);
        Assert.Equal(McpMergeStatus.Invalid, result.Status);
        Assert.Equal(reason, result.Reason);
        Assert.Equal(existing, result.Text);
    }

    [Fact]
    public void FilePaths()
    {
        string home = Path.Combine("home", "u");
        string sln = Path.Combine("src", "app");
        Assert.Equal(Path.Combine(home, ".mcp.json"), McpConfig.FilePath(McpConfigScope.User, home, null));
        Assert.Equal(Path.Combine(sln, ".vs", "mcp.json"), McpConfig.FilePath(McpConfigScope.SolutionUser, home, sln));
        Assert.Equal(Path.Combine(sln, ".mcp.json"), McpConfig.FilePath(McpConfigScope.Solution, home, sln));
        Assert.Throws<InvalidOperationException>(() => McpConfig.FilePath(McpConfigScope.Solution, home, null));
    }

    [Fact]
    public void WriteFileCreatesDirectoriesAndPreservesContent()
    {
        string dir = Path.Combine(Path.GetTempPath(), "hc-vs-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            string path = Path.Combine(dir, ".vs", "mcp.json");
            Assert.Equal(McpMergeStatus.Added, McpConfig.WriteFile(path).Status);
            Assert.Equal(McpMergeStatus.Unchanged, McpConfig.WriteFile(path).Status);
            File.WriteAllText(path, "{ // keep me\n}");
            Assert.Equal(McpMergeStatus.Invalid, McpConfig.WriteFile(path).Status);
            Assert.Equal("{ // keep me\n}", File.ReadAllText(path));
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }
}

public class ApiCallTests
{
    [Theory]
    [InlineData("/details", "GET", "/details", false)]
    [InlineData("get /service", "GET", "/service", false)]
    [InlineData("DELETE /service/1", "DELETE", "/service/1", true)]
    [InlineData("POST /tickets {\"subject\":\"Hi\"}", "POST", "/tickets", true)]
    public void Parses(string input, string method, string path, bool write)
    {
        ApiCall call = ApiCall.Parse(input);
        Assert.Equal(method, call.Method.Method);
        Assert.Equal(path, call.Path);
        Assert.Equal(write, call.IsWrite);
    }

    [Theory]
    [InlineData("")]
    [InlineData("details")]
    [InlineData("GET https://evil.example.test/x")]
    [InlineData("GET //evil.example.test/x")]
    [InlineData("GET /x {\"a\":1}")]
    [InlineData("POST /x {bad json")]
    public void Rejects(string input) => Assert.Throws<FormatException>(() => ApiCall.Parse(input));

    [Fact]
    public void FormatsUnicodeReadably() => Assert.Contains("Tiếng Việt", ApiCall.Format(JsonNode.Parse("{\"t\":\"Tiếng Việt\"}")), StringComparison.Ordinal);
}
