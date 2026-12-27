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
                var system = messages.First(m => m.Role == ChatRole.System).Content;
                return new LlmResponse("You are " + system.Split('\n').Last().Replace("Signed-in user: ", "") + ".", []);
            }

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
