using HrApp.Api.Agent;
using System.Net;
using System.Text.Json.Nodes;

namespace HrApp.Api.Llm
{
    public class LlmOptions
    {
        public string Provider { get; set; } = "Demo"; // Demo | Nvidia | Groq | Gemini
        public Dictionary<string, ProviderOptions> Providers { get; set; } = new Dictionary<string, ProviderOptions>(StringComparer.OrdinalIgnoreCase);
    }

    public class ProviderOptions
    {
        public string BaseUrl { get; set; } = "";
        public string Model { get; set; } = "";
        public string ApiKey { get; set; } = "";
    }

    // Holde the current active provider
    public record LlmInfo(string Provider);

    public class OpenAiCompatibleLlmClient(HttpClient http, string model, ILogger<OpenAiCompatibleLlmClient> log) : ILlmClient
    {
        public async Task<LlmResponse> CompleteAsync(
            IReadOnlyList<ChatMessage> messages,
            IReadOnlyList<ToolDefinition> tools, CancellationToken ct)
        {
            var body = new JsonObject
            {
                ["model"] = model,
                ["temperature"] = 0.2,
                ["messages"] = new JsonArray(messages.Select(ToJson).ToArray())
            };
            if (tools.Count > 0)
            {
                body["tools"] = new JsonArray(tools.Select(t => (JsonNode)new JsonObject
                {
                    ["type"] = "function",
                    ["function"] = new JsonObject
                    {
                        ["name"] = t.Name,
                        ["description"] = t.Description,
                        ["parameters"] = JsonNode.Parse(t.JsonSchema)
                    }
                }).ToArray());
                body["tool_choice"] = "auto";
            }

            for (var attempt = 1; ; attempt++)
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, "chat/completions")
                {
                    Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json")
                };
                using var response = await http.SendAsync(request, ct);

                if (response.StatusCode == HttpStatusCode.TooManyRequests && attempt < 3)
                {
                    var wait = response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(2 * attempt);
                    log.LogWarning("Rate limited. Retring in {Seconds}s", wait.TotalSeconds);
                    await Task.Delay(wait, ct);
                    continue;
                }

                var text = await response.Content.ReadAsStringAsync(ct);
                if (!response.IsSuccessStatusCode)
                    throw new HttpRequestException($"LLM call failed: {(int)response.StatusCode} {(text.Length > 300 ? text[..300] : text)}");

                return Parse(text);
            }
        }

        private static JsonNode ToJson(ChatMessage m)
        {
            var role = m.Role switch
            {
                ChatRole.System => "system",
                ChatRole.User => "user",
                ChatRole.Assistant => "assistant",
                _ => "tool"
            };
            var node = new JsonObject { ["role"] = role };
            if (m.Role == ChatRole.Tool)
            {
                node["tool_call_id"] = m.ToolCallId;
                node["content"] = m.Content;
                return node;
            }

            var hasCalls = m.ToolCalls is { Count: > 0 };
            node["content"] = hasCalls && m.Content.Length == 0 ? null : m.Content;
            if (hasCalls)
                node["tool_calls"] = new JsonArray(m.ToolCalls!.Select(c => (JsonNode)new JsonObject
                {
                    ["id"] = c.Id,
                    ["type"] = "function",
                    ["function"] = new JsonObject { ["name"] = c.Name, ["arguments"] = c.ArgumentsJson }
                }).ToArray());
            return node;
        }

        private static LlmResponse Parse(string json)
        {
            var message = JsonNode.Parse(json)?["choices"]?[0]?["message"]
            ?? throw new InvalidOperationException("The LLM reply has no message.");

            var text = message["content"]?.GetValue<string>();
            var calls = new List<ToolCall>();
            if (message["tool_calls"] is JsonArray array)
                foreach (var c in array)
                {
                    var id = c!["id"]?.GetValue<string>();
                    if (string.IsNullOrEmpty(id))
                        id = Guid.NewGuid().ToString("N");

                    calls.Add(new ToolCall(
                        id,
                        c["function"]!["name"]!.GetValue<string>(),
                        c["function"]!["arguments"]?.ToString() ?? "{}"
                        ));
                }
            return new LlmResponse(text, calls);
        }
    }

    public static class LlmSetup
    {
        public static void AddLlm(this WebApplicationBuilder builder)
        {
            var s = builder.Services;
            var cfg = builder.Configuration.GetSection("Llm").Get<LlmOptions>() ?? new LlmOptions();
            s.AddSingleton(new LlmInfo(cfg.Provider));

            if (cfg.Provider.Equals("Demo", StringComparison.OrdinalIgnoreCase))
            {
                s.AddSingleton<ILlmClient, DemoLlmClient>();
                return;
            }

            if (!cfg.Providers.TryGetValue(cfg.Provider, out var p))
                throw new InvalidOperationException($"Unknown Llm:Provider '{cfg.Provider}'.");
            if (string.IsNullOrWhiteSpace(p.ApiKey))
                throw new InvalidOperationException($"No API key for {cfg.Provider}. " +
                    $"Run dotnet user-secrets set \"Llm:Providers:{cfg.Provider}:ApiKey\" \"<key>\"");
            s.AddHttpClient("llm", c =>
            {
                c.BaseAddress = new Uri(p.BaseUrl.Trim('/') + "/"); // the client adds "chat/completions"
                c.Timeout = TimeSpan.FromSeconds(60);
                c.DefaultRequestHeaders.Authorization = new("Bearer", p.ApiKey);
            });

            s.AddSingleton<ILlmClient>(sp => new OpenAiCompatibleLlmClient(
                sp.GetRequiredService<IHttpClientFactory>().CreateClient("llm"),
                p.Model,
                sp.GetRequiredService<ILogger<OpenAiCompatibleLlmClient>>()));
        }

    }
}
