using HrApp.Api.Agent;
using HrApp.Api.Llm;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace HrApp.Tests
{
    // A fake HTTP layer: returns prepared replies and records the request bodies it receives.
    public class StubHandler(params Func<HttpResponseMessage>[] replies) : HttpMessageHandler
    {
        private readonly Queue<Func<HttpResponseMessage>> _replies = new(replies);
        public List<string> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Bodies.Add(request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct));
            return _replies.Dequeue()();
        }
    }

    public class OpenAiCompatibleLlmClientTests
    {
        private static HttpResponseMessage Json(string body, HttpStatusCode code = HttpStatusCode.OK) =>
            new(code) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

        private static OpenAiCompatibleLlmClient Client(StubHandler handler) =>
            new(new HttpClient(handler)
            {
                BaseAddress = new Uri("http://llm.test/")
            }, "test-model", NullLogger<OpenAiCompatibleLlmClient>.Instance);

        private static readonly IReadOnlyList<ChatMessage> Hello = [new(ChatRole.User, "hi")];

        [Fact]
        public async Task Reads_a_text_answer()
        {
            var client = Client(new StubHandler(() => Json("""{"choices":[{"message":{"content":"Hello!"}}]}""")));

            var reply = await client.CompleteAsync(Hello, [], default);

            Assert.Equal("Hello!", reply.Text);
            Assert.Empty(reply.ToolCalls);
        }

        [Fact]
        public async Task Reads_a_tool_call()
        {
            var body = """{"choices":[{"message":{"content":null,"tool_calls":[{"id":"c1","type":"function","function":{"name":"get_leave_balance","arguments":"{}"}}]}}]}""";
            var reply = await Client(new StubHandler(() => Json(body))).CompleteAsync(Hello, [], default);
            var call = Assert.Single(reply.ToolCalls);
            Assert.Equal("get_leave_balance", call.Name);
        }

        [Fact]
        public async Task Retries_after_a_429()
        {
            var tooMany = () =>
            {
                var r = Json("{}", HttpStatusCode.TooManyRequests);
                r.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.Zero);   // no real waiting in a test
                return r;
            };
            var handler = new StubHandler(tooMany, () => Json("""{"choices":[{"message":{"content":"ok"}}]}"""));

            var reply = await Client(handler).CompleteAsync(Hello, [], default);

            Assert.Equal("ok", reply.Text);
            Assert.Equal(2, handler.Bodies.Count);      // the first try, then the retry
        }

        [Fact]
        public async Task Throws_on_a_server_error()
        {
            var client = Client(new StubHandler(() => Json("""{"error":"boom"}""", HttpStatusCode.InternalServerError)));

            await Assert.ThrowsAsync<HttpRequestException>(() => client.CompleteAsync(Hello, [], default));
        }
    }
}
