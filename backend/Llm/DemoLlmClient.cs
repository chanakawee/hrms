using HrApp.Api.Agent;
using HrApp.Api.Services;
using System.Text.Json;

namespace HrApp.Api.Llm
{
    public class DemoLlmClient : ILlmClient
    {
        public Task<LlmResponse> CompleteAsync(
            IReadOnlyList<ChatMessage> messages,
            IReadOnlyList<ToolDefinition> tools,
            CancellationToken ct)
        {
            // The policy subagent has tools now. Recognise it by its prompt, and play its part.
            var system = messages.First(m => m.Role == ChatRole.System).Content;
            if (system.StartsWith("You are an HR policy expert"))
                return Task.FromResult(messages[^1].Role == ChatRole.Tool
                    ? new LlmResponse("From the policy: " + messages[^1].Content, [])
                    : Call(("read_policy_section", """{"section":"Annual leave"}""")));

            if (tools.Count == 0)
                return Task.FromResult(new LlmResponse("Each employee gets 14 annual days a year, and up to 5 unused days carry over.", []));

            var last = messages[^1];
            return Task.FromResult(last.Role == ChatRole.Tool ? Summarize(messages) : Decide(last.Content, messages));
        }

        // A Monday about two weeks ahead, so the demo works whatever today's date is.
        private static (string Start, string End) DemoRange()
        {
            var start = Clock.Today.AddDays(14);
            start = start.AddDays((8 - (int)start.DayOfWeek) % 7);
            return (start.ToString("yyyy-MM-dd"), start.AddDays(4).ToString("yyyy-MM-dd"));
        }

        private static LlmResponse Decide(string text, IReadOnlyList<ChatMessage> messages)
        {
            var t = text.ToLowerInvariant();
            var (start, end) = DemoRange();
            if (t.Contains("who am i")) // answered from the system message, no tool needed
            {
                var systemMsg = messages.First(m => m.Role == ChatRole.System).Content;
                return new LlmResponse("You are " + systemMsg.Split('\n').Last().Replace("Signed-in user: ", "") + ".", []);
            }
            

            if (t.Contains("policy") || t.Contains("carry")||t.Contains("certificate"))
                return Call(("check_leave_policy", JsonSerializer.Serialize(new {question = text})));

            if (t.Contains("balance"))
                return Call(("get_leave_balance", "{}"));

            if (t.Contains("holiday"))
                return Call(("get_holidays", JsonSerializer.Serialize(new
                {
                    from = Clock.Today.ToString("yyyy-MM-dd"),
                    to = Clock.Today.AddDays(120).ToString("yyyy-MM-dd")
                })));

            if (t.Contains("my request"))
                return Call(("get_my_leave_requests", "{}"));

            if (t.Contains("take") || t.Contains("days"))
                return Call(("get_leave_balance", "{}"), ("calculate_leave_days", JsonSerializer.Serialize(new
                {
                    from = start,
                    to = end
                })));

            if (t.Contains("week after"))
            {
                var ealier = messages.SelectMany(m => m.ToolCalls ?? Enumerable.Empty<ToolCall>())
                    .LastOrDefault(c => c.Name == "calculate_leave_days");
                if (ealier is null) return new LlmResponse("The week after what? Ask about a week first.", []);

                var args = JsonSerializer.Deserialize<JsonElement>(ealier.ArgumentsJson);
                var from = DateOnly.Parse(args.GetProperty("from").GetString()!).AddDays(7);
                var to = DateOnly.Parse(args.GetProperty("to").GetString()!).AddDays(7);
                return Call(("calculate_leave_days", JsonSerializer.Serialize(
                    new
                    {
                        from = from.ToString("yyyy-MM=dd"),
                        to = to.ToString("yyyy-MM-dd")
                    })));
            }

            if (t.Contains("submit") || t.Contains("yes"))
                return Call(("submit_leave_request", JsonSerializer.Serialize(new
                {
                    leaveType = "Annual",
                    from = start,
                    to = end,
                    reason = "Demo request"
                })));

            if (t.Contains("pending")) return Call(("list_team_pending_requests", "{}"));
            if(t.Contains("approve")) return Call(("approve_leave_request", """{"requestId":2,"approve":true}"""));

            return new LlmResponse("Demo mode. Try: who am i, balance, holidays, my requests, 'Can I take next week off?'", []);
        }

        private static LlmResponse Summarize(IReadOnlyList<ChatMessage> messages)
        {
            var results = messages.Reverse().TakeWhile(m => m.Role == ChatRole.Tool).Reverse().Select(m => m.Content);
            return new LlmResponse("Here is what I found: " + string.Join(" | ", results), []);
        }

        private static LlmResponse Call(params (string Name, string Args)[] calls) =>
            new(null, calls.Select(c => new ToolCall(Guid.NewGuid().ToString("N"), c.Name, c.Args)).ToList());
    }
}
