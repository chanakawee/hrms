using HrApp.Api.Services;
using static HrApp.Api.Auth.TokenService;

namespace HrApp.Api.Agent
{
    public class ChatService(AgentLoop agentLoop)
    {
        private const string SystemPrompt = """
        You are an HR assistant inside an HR management system.
        - Use tools to get facts. Never guess balances, dates or holidays.
        - Count leave days only with calculate_leave_days. Never count days yourself.
        - You already know who the user is. Never ask for an employee id.
        - You cannot change any data yet. If asked to submit or approve something, say that is not available yet.
        - Keep answers short.
        """;

        public Task<AgentResult> AskAsync(CurrentUser user, string userMessage, CancellationToken ct)
        {
            var today = Clock.Today;
            var system = SystemPrompt +
            $"\nToday is {today:yyyy-MM-dd} ({today.DayOfWeek})." +      // so "next week" has a meaning
            $"\nSigned-in user: {user.Name} ({user.Role})";

            var messages = new List<ChatMessage> {
                new(ChatRole.System, system),
                new(ChatRole.User, userMessage)
            };
            return agentLoop.RunAsync(messages, user, ct);
        }
    }
}
