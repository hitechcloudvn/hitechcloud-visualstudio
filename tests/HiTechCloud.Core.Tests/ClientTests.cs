namespace HiTechCloud.Core.Tests;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Xunit;

public class ClientTests
{
    private readonly List<TimeSpan> delays = new();

    private HiTechCloudClient Create(FakeHandler handler, Credentials? credentials = null, Action<Credentials>? changed = null)
        => new(new HttpClient(handler), new ClientOptions
        {
            BaseUrl = "https://api.example.test/",
            Delay = (d, _) => { this.delays.Add(d); return Task.CompletedTask; },
            Random = () => 0.5,
            CredentialsChanged = changed,
        }, credentials);

    [Fact]
    public async Task SendsBearerAcceptAndUserAgent()
    {
        var handler = new FakeHandler().Respond(HttpStatusCode.OK, "{\"client\":{\"id\":\"1\"}}");
        var client = this.Create(handler, Credentials.PersonalToken("hbuat_exampletoken"));

        JsonNode? body = await client.GetAsync("/api/details");

        var request = handler.Requests.Single().Request;
        Assert.Equal("https://api.example.test/details", request.RequestUri!.ToString());
        Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
        Assert.Equal("hbuat_exampletoken", request.Headers.Authorization.Parameter);
        Assert.Contains("application/json", request.Headers.Accept.ToString(), StringComparison.Ordinal);
        Assert.Contains("hitechcloud-visualstudio", request.Headers.UserAgent.ToString(), StringComparison.Ordinal);
        Assert.Equal("1", body!["client"]!["id"]!.GetValue<string>());
    }

    [Fact]
    public async Task RetriesRateLimitHonouringRetryAfter()
    {
        var handler = new FakeHandler()
            .Respond((HttpStatusCode)429, "{}", r => r.Headers.TryAddWithoutValidation("Retry-After", "2"))
            .Respond(HttpStatusCode.OK, "{\"ok\":true}");
        var client = this.Create(handler);

        await client.GetAsync("/service");

        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal(TimeSpan.FromSeconds(2), Assert.Single(this.delays));
    }

    [Fact]
    public async Task DoesNotRetryServerErrorForPost()
    {
        var handler = new FakeHandler().Respond(HttpStatusCode.ServiceUnavailable, "{\"error\":\"busy\"}");
        var client = this.Create(handler);

        var ex = await Assert.ThrowsAsync<ApiException>(() => client.SendAsync(HttpMethod.Post, "/tickets", new JsonObject()));

        Assert.Equal(503, ex.Status);
        Assert.Equal("busy", ex.Message);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task RetriesServerErrorForGetWithBackoffThenGivesUp()
    {
        var handler = new FakeHandler();
        for (int i = 0; i < 4; i++)
        {
            handler.Respond(HttpStatusCode.BadGateway, "{\"message\":\"down\"}");
        }

        var client = this.Create(handler);

        var ex = await Assert.ThrowsAsync<ApiException>(() => client.GetAsync("/service"));

        Assert.Equal(502, ex.Status);
        Assert.Equal(4, handler.Requests.Count);
        Assert.Equal(new[] { 375.0, 750.0, 1500.0 }, this.delays.Select(d => d.TotalMilliseconds));
    }

    [Fact]
    public async Task NetworkErrorsBecomeNetworkException()
    {
        var handler = new FakeHandler().Throw(new HttpRequestException("boom")).Throw(new HttpRequestException("boom"))
            .Throw(new HttpRequestException("boom")).Throw(new HttpRequestException("boom"));
        var client = this.Create(handler);

        var ex = await Assert.ThrowsAsync<NetworkException>(() => client.GetAsync("/details"));

        Assert.Contains("boom", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LoginReportsMfaThenSucceedsWithCode()
    {
        var handler = new FakeHandler()
            .Respond(HttpStatusCode.Unauthorized, "{\"error\":\"Two-factor authentication code required\"}")
            .Respond(HttpStatusCode.OK, "{\"token\":\"jwt-1\",\"refresh\":\"r-1\"}");
        var client = this.Create(handler);

        LoginResult first = await client.LoginAsync("user@example.com", "pw");
        Assert.True(first.MfaRequired);
        Assert.False(client.HasCredentials);

        LoginResult second = await client.LoginAsync("user@example.com", "pw", "123456");
        Assert.False(second.MfaRequired);
        Assert.Equal(new Credentials(CredentialKind.Session, "jwt-1", "r-1"), second.Credentials);

        JsonNode sent = JsonNode.Parse(handler.Requests[1].Body!)!;
        Assert.Equal("123456", sent["code"]!.GetValue<string>());
        Assert.Equal("123456", sent["mfa"]!.GetValue<string>());
        Assert.Null(handler.Requests[1].Request.Headers.Authorization);
    }

    [Fact]
    public async Task WrongPasswordIsAnErrorNotMfa()
    {
        var handler = new FakeHandler().Respond(HttpStatusCode.Unauthorized, "{\"error\":\"Invalid credentials\"}");
        var client = this.Create(handler);

        var ex = await Assert.ThrowsAsync<ApiException>(() => client.LoginAsync("u", "bad"));

        Assert.True(ex.IsUnauthorized);
        Assert.Equal("Invalid credentials", ex.Message);
    }

    [Fact]
    public async Task RefreshesExpiredSessionOnceAndPersists()
    {
        Credentials? saved = null;
        var handler = new FakeHandler()
            .Respond(HttpStatusCode.Unauthorized, "{\"error\":\"expired\"}")
            .Respond(HttpStatusCode.OK, "{\"token\":\"jwt-2\"}")
            .Respond(HttpStatusCode.OK, "{\"services\":[]}");
        var client = this.Create(handler, new Credentials(CredentialKind.Session, "jwt-1", "r-1"), c => saved = c);

        await client.GetAsync("/service");

        Assert.Equal(3, handler.Requests.Count);
        Assert.EndsWith("/token?refresh_token=r-1", handler.Requests[1].Request.RequestUri!.ToString(), StringComparison.Ordinal);
        Assert.Equal("jwt-2", handler.Requests[2].Request.Headers.Authorization!.Parameter);
        Assert.Equal(new Credentials(CredentialKind.Session, "jwt-2", "r-1"), saved);
    }

    [Fact]
    public async Task PersonalTokenIsNeverRefreshed()
    {
        var handler = new FakeHandler().Respond(HttpStatusCode.Unauthorized, "{\"error\":\"unauthorized\"}");
        var client = this.Create(handler, Credentials.PersonalToken("hbuat_exampletoken"));

        var ex = await Assert.ThrowsAsync<ApiException>(() => client.GetAsync("/details"));

        Assert.True(ex.IsUnauthorized);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task NonJsonSuccessIsRejected()
    {
        var handler = new FakeHandler().Respond(HttpStatusCode.OK, "<html>login</html>");
        var client = this.Create(handler);

        await Assert.ThrowsAsync<NetworkException>(() => client.GetAsync("/details"));
    }

    [Fact]
    public async Task LogoutRevokesSessionBestEffort()
    {
        var handler = new FakeHandler().Respond(HttpStatusCode.InternalServerError, "{}");
        var client = this.Create(handler, new Credentials(CredentialKind.Session, "jwt-1", "r-1"));

        await client.LogoutAsync();

        Assert.False(client.HasCredentials);
        Assert.EndsWith("/revoke", handler.Requests.Single().Request.RequestUri!.AbsolutePath, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{\"mfa_required\":true}", true)]
    [InlineData("{\"mfa_required\":false}", false)]
    [InlineData("{\"errors\":[\"Enter your OTP\"]}", true)]
    [InlineData("{\"error\":\"Invalid password\"}", false)]
    [InlineData("\"Please enter the authenticator code\"", true)]
    public void DetectsMfa(string json, bool expected) => Assert.Equal(expected, HiTechCloudClient.LooksLikeMfa(JsonNode.Parse(json)));
}
