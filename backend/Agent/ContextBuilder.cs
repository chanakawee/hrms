using HrApp.Api.Services;
using static HrApp.Api.Auth.TokenService;

namespace HrApp.Api.Agent
{
    public class ContextBuilder(PromptFiles files, SkillCatalog skills, MemoryFiles memory)
    {
        private const int MaxHistoryMessage = 40;

        public List<ChatMessage> Build(IEnumerable<ChatMessage> history, CurrentUser user, string userPrompt)
        {
            var today = Clock.Today;
            var system = string.Join("\n\n",
                files.SystemPrompt, // the assistant's role and rules
                files.AgentsMd, // the project's rules
                skills.DescriptionsOnly(), // skills: one line each
                memory.LoadAll(),   // facts that outlive a conversation
                $"Today is {today:yyyy-MM-dd} ({today.DayOfWeek}).\n" +
                $"Signed-in user: {user.Name} ({user.Role})"
                );

            var recent = history.ToList();
            if(recent.Count > MaxHistoryMessage)
            {
                // Cut only at a User message, so a tool request never loses its tool result.
                var start = recent.Count - MaxHistoryMessage;
                while(start < recent.Count && recent[start].Role != ChatRole.User)
                    start++;
                recent = recent[start..];
            }

            var message = new List<ChatMessage> { new(ChatRole.System, system) };
            message.AddRange(recent);
            message.Add(new ChatMessage(ChatRole.User, userPrompt)); //question will added to the last
            return message;
        }
    }
}
