using System.Net.NetworkInformation;
using static HrApp.Api.Auth.TokenService;

namespace HrApp.Api.Agent
{
    public record AgentResult(string Answer, IReadOnlyList<string> ToolsUsed);

    public class AgentLoop(ILlmClient llm, ToolRegistry registry, IPermissionPolicy policy, IApprovalService approval,
        ISessionStore store, ILogger<AgentLoop> log)
    {

        private async Task<string> RunToolAsync(ToolCall call, CurrentUser user, CancellationToken ct)
        {
            var tool = registry.Find(call.Name);
            if (tool is null) return $"Unknown tool: {call.Name}";
            var decision = policy.Decide(call.Name, user);
            if (decision == Permission.Deny)
                return "Not allowed: this user cannot use this action.";
            if (decision == Permission.Ask && !await approval.AskAsync(call.Name, call.ArgumentsJson, user, ct))
                return "The user declined this action.";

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
        //private async Task<string> RunToolAsync(ToolCall call, CurrentUser user, CancellationToken ct)
        //{
        //    var tool = registry.Find(call.Name);
        //    if (tool is null)
        //        return $"Unknown tool: {call.Name}";
        //    try
        //    {
        //        return await tool.ExecuteAsync(call.ArgumentsJson, user, ct);
        //    }
        //    catch (Exception ex)
        //    {
        //        log.LogWarning(ex, "Tool {Tool} failed", call.Name);
        //        return $"Tool failed: {ex.Message}";
        //    }

        //}

        // after: the default stays 10, and a caller can lower it
        public int MaxSteps { get; init; } = 10;
        public async Task<AgentResult> RunAsync(List<ChatMessage> messages, CurrentUser user, string sessionId, CancellationToken ct)
        {
            var used = new List<String>();

            async Task AddAsync(ChatMessage m)
            {
                messages.Add(m);
                await store.AppendAsync(sessionId, m);
            }

            for (var step = 1; step <= MaxSteps; step++)
            {
                log.LogInformation("Round {Step}: about {Tokens} tokens in {Count} messages",
                    step,
                    messages.Sum(m => m.Content.Length) / 4,
                    messages.Count);

                var reply = await llm.CompleteAsync(messages, registry.Definitions, ct);

                await AddAsync(new ChatMessage(ChatRole.Assistant, reply.Text ?? "",
                    ToolCalls: reply.ToolCalls.Count > 0 ? reply.ToolCalls : null));

                if (reply.ToolCalls.Count == 0)
                    return new AgentResult(reply.Text ?? "", used); //no tool required, the final answer

                foreach (var call in reply.ToolCalls)
                {
                    used.Add(call.Name);
                    var result = await RunToolAsync(call, user, ct);
                    await AddAsync(new ChatMessage(ChatRole.Tool, result, ToolCallId: call.Id));
                }
            }
            return new AgentResult("Sorry, I could not finish this request. Please try again", used);
        }

       

    }
}
