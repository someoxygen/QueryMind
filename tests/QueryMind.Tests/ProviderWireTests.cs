using System.Net;
using System.Text;
using Microsoft.Extensions.AI;
using QueryMind.Intelligence;
namespace QueryMind.Tests;

public sealed class ProviderWireTests
{
    private sealed class Wire(string provider) : HttpMessageHandler, IHttpClientFactory
    {
        public int Calls { get; private set; }
        public HttpClient CreateClient(string name) => new(this, false);
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var input = await request.Content!.ReadAsStringAsync(ct);
            var gemini = provider == "GEMINI";
            Assert.Equal(gemini ? "generativelanguage.googleapis.com" : "api.groq.com", request.RequestUri!.Host);
            Assert.Contains("get_schema", input);
            string response;
            if (++Calls == 1)
            {
                response = gemini ? """{"candidates":[{"content":{"role":"model","parts":[{"thoughtSignature":"AQID","functionCall":{"name":"get_schema","args":{}}}]},"finishReason":"STOP"}],"usageMetadata":{"totalTokenCount":10}}""" :
                    """{"id":"chatcmpl-fixture","object":"chat.completion","created":1,"model":"fixture","choices":[{"index":0,"finish_reason":"tool_calls","message":{"role":"assistant","tool_calls":[{"id":"call_1","type":"function","function":{"name":"get_schema","arguments":"{}"}}]}}],"usage":{"prompt_tokens":5,"completion_tokens":5,"total_tokens":10}}""";
            }
            else
            {
                Assert.Contains("commerce.orders", input);
                if (gemini) Assert.Contains("AQID", input);
                response = gemini ? """{"candidates":[{"content":{"role":"model","parts":[{"text":"done"}]},"finishReason":"STOP"}],"usageMetadata":{"totalTokenCount":11}}""" :
                    """{"id":"chatcmpl-fixture","object":"chat.completion","created":1,"model":"fixture","choices":[{"index":0,"finish_reason":"stop","message":{"role":"assistant","content":"done"}}],"usage":{"prompt_tokens":6,"completion_tokens":5,"total_tokens":11}}""";
            }
            return new(HttpStatusCode.OK) { Content = new StringContent(response, Encoding.UTF8, "application/json") };
        }
    }
    [Theory]
    [InlineData("GEMINI")]
    [InlineData("GROQ")]
    public async Task NativeAdapterRoundTripsFunctionCallAndToolOutput(string provider)
    {
        var wire = new Wire(provider);
        using var client = new CloudChatFactory(wire).Open(new(provider, "fixture", "local-fixture", new("https://api.groq.com/openai/v1/")));
        var messages = new List<ChatMessage> { new(ChatRole.User, "inspect schema") };
        var opts = new ChatOptions { Tools = [AIFunctionFactory.Create(() => "commerce.orders", "get_schema")] };
        var response = await client.GetResponseAsync(messages, opts);
        var call = Assert.Single(response.Messages.SelectMany(m => m.Contents.OfType<FunctionCallContent>()));
        messages.AddRange(response.Messages); messages.Add(new(ChatRole.Tool, [new FunctionResultContent(call.CallId, "commerce.orders")]));
        var final = await client.GetResponseAsync(messages, opts);
        Assert.Equal("done", final.Text); Assert.Equal(2, wire.Calls); Assert.Equal(11L, final.Usage!.TotalTokenCount);
    }
}
