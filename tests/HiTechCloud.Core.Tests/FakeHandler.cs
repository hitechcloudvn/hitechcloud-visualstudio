namespace HiTechCloud.Core.Tests;

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

/// <summary>Scripted HTTP handler: returns queued responses and records requests.</summary>
internal sealed class FakeHandler : HttpMessageHandler
{
    private readonly Queue<Func<HttpRequestMessage, HttpResponseMessage>> responses = new();

    public List<(HttpRequestMessage Request, string? Body)> Requests { get; } = new();

    public FakeHandler Respond(HttpStatusCode status, string body, Action<HttpResponseMessage>? configure = null)
    {
        this.responses.Enqueue(_ =>
        {
            var response = new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            configure?.Invoke(response);
            return response;
        });
        return this;
    }

    public FakeHandler Throw(Exception exception)
    {
        this.responses.Enqueue(_ => throw exception);
        return this;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string? body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        this.Requests.Add((request, body));
        if (this.responses.Count == 0)
        {
            throw new InvalidOperationException("No scripted response left for " + request.RequestUri);
        }

        return this.responses.Dequeue()(request);
    }
}
