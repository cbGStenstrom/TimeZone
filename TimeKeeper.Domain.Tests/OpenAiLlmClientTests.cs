using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TimeKeeper.Domain.Exceptions;
using TimeKeeper.Domain.Services;
using Xunit;

namespace TimeKeeper.Domain.Tests;

public class OpenAiLlmClientTests
{
    private const string Body = "{\"choices\":[{\"message\":{\"content\":\"{\\\"headline\\\":\\\"ok\\\"}\"}}]}";

    [Fact]
    public async Task BearerRequestIsBuiltAndContentReturned()
    {
        var handler = new StubHandler(_ => Respond(HttpStatusCode.OK, Body));
        var client = Create(handler, new ActivityInsightOptions { ApiKey = "secret" });

        string content = await client.GetJsonCompletionAsync("sys", "usr");

        Assert.Equal("{\"headline\":\"ok\"}", content);
        var request = Assert.Single(handler.Requests);
        Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
        Assert.Equal("secret", request.Headers.Authorization?.Parameter);
        Assert.Equal("https://models.github.ai/inference/chat/completions", request.RequestUri?.ToString());
        Assert.Contains("openai/gpt-4o-mini", handler.Bodies[0]);
        Assert.Contains("json_object", handler.Bodies[0]);
    }

    [Fact]
    public async Task ApiKeyHeaderStyleUsesConfiguredHeader()
    {
        var handler = new StubHandler(_ => Respond(HttpStatusCode.OK, Body));
        var options = new ActivityInsightOptions { ApiKey = "az", AuthStyle = LlmAuthStyle.ApiKeyHeader };

        await Create(handler, options).GetJsonCompletionAsync("s", "u");

        Assert.Null(handler.Requests[0].Headers.Authorization);
        Assert.Equal("az", handler.Requests[0].Headers.GetValues("api-key").Single());
    }

    [Fact]
    public async Task TooManyRequestsIsRetriedOnce()
    {
        int calls = 0;
        var handler = new StubHandler(_ => ++calls == 1 ? Respond(HttpStatusCode.TooManyRequests, "") : Respond(HttpStatusCode.OK, Body));

        await Create(handler, new ActivityInsightOptions { ApiKey = "k", MaxRetries = 1 }).GetJsonCompletionAsync("s", "u");

        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task ClientErrorIsNotRetriedAndThrowsLlmClientException()
    {
        var handler = new StubHandler(_ => Respond(HttpStatusCode.Unauthorized, ""));

        await Assert.ThrowsAsync<LlmClientException>(() =>
            Create(handler, new ActivityInsightOptions { ApiKey = "k", MaxRetries = 3 }).GetJsonCompletionAsync("s", "u"));

        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task EmptyChoicesThrowsLlmClientException()
    {
        var handler = new StubHandler(_ => Respond(HttpStatusCode.OK, "{\"choices\":[]}"));

        await Assert.ThrowsAsync<LlmClientException>(() =>
            Create(handler, new ActivityInsightOptions { ApiKey = "k" }).GetJsonCompletionAsync("s", "u"));
    }

    private static OpenAiLlmClient Create(StubHandler handler, ActivityInsightOptions options) =>
        new(new HttpClient(handler), Options.Create(options), NullLogger<OpenAiLlmClient>.Instance);

    private static HttpResponseMessage Respond(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<string> Bodies { get; } = [];
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
                                                                     CancellationToken cancellationToken)
        {
            this.Requests.Add(request);
            this.Bodies.Add(request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken));
            return respond(request);
        }
    }
}
