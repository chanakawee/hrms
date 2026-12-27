using System.Net.NetworkInformation;
using static HrApp.Api.Auth.TokenService;

namespace HrApp.Api.Agent
{
    public record AgentResult(string Answer, IReadOnlyList<string> ToolsUsed);

    public class AgentLoop(ILlmClient llm, ToolRegistry registry, ILogger<AgentLoop> log)
    {
        private const int MaxSteps = 10;
        public async Task<AgentResult> RunAsync(List<ChatMessage> messages, CurrentUser user, CancellationToken ct)
        {
            var used = new List<String>();
            for (var step = 1; step <= MaxSteps; step++)
            {
                var reply = await llm.CompleteAsync(messages, registry.Definitions, ct);

                // Keep the assistant turn: most LLM APIs need it before the tool results.
                messages.Add(new ChatMessage(ChatRole.Assistant, reply.Text ?? "",
                    ToolCalls: reply.ToolCalls.Count > 0 ? reply.ToolCalls : null));

                if (reply.ToolCalls.Count == 0)
                    return new AgentResult(reply.Text ?? "", used); //no tool required, the final answer

                foreach (var call in reply.ToolCalls)
                {
                    used.Add(call.Name);
                    var result = await RunToolAsync(call, user, ct);
                    messages.Add(new ChatMessage(ChatRole.Tool, result, ToolCallId: call.Id));
                }
            }
            return new AgentResult("Sorry, I could not finish this request. Please try again", used);
        }

        private async Task<string> RunToolAsync(ToolCall call, CurrentUser user, CancellationToken ct)
        {
            var tool = registry.Find(call.Name);
            if (tool is null)
                return $"Unknown tool: {call.Name}";
            try
            {
                return await tool.ExecuteAsync(call.ArgumentsJson, user, ct);
            }
            catch (Exception ex)
            {
                log.LogWarning(ex, "Tool {Tool} failed", call.Name);
                return $"Tool failed: {ex.Message}";
            }

        }

    }
}
