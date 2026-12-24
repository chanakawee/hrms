using HrApp.Api.Agent;

namespace HrApp.Api.Llm
{
    public class DemoLlmClient : ILlmClient
    {
        public Task<LlmResponse> CompleteAsync(
            IReadOnlyList<ChatMessage> messages,
            IReadOnlyList<ToolDefinition> tools,
            CancellationToken ct)
        {
            var last = messages.Last(m => m.Role == ChatRole.User).Content;
            var system = messages.First(m => m.Role == ChatRole.System).Content;
            var who = system.Split('\n').Last().Replace("Signed-in user: ", "");
            var text = last.Contains("who am i", StringComparison.OrdinalIgnoreCase) ? $"You are {who}." :
                last.Contains("balance", StringComparison.OrdinalIgnoreCase) ? "I cannot look up balances yet. Tools arrive in Part 3." :
                $"(demo) You said: {last}";

            return Task.FromResult(new LlmResponse(text, []));
        }
    }
}
