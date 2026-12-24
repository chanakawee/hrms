using static HrApp.Api.Auth.TokenService;

namespace HrApp.Api.Agent
{
    public class ChatService(ILlmClient llm)
    {
        private const string SystemPrompt = "You are an HR assistant inside an HR management system. Be short and polite.";

        public async Task<string> AskAsync(CurrentUser user, string userMessage, CancellationToken ct)
        {
            var message = new List<ChatMessage> {
                new(ChatRole.System, SystemPrompt+"\nSigned-in user: "+user.Name+" ("+user.Role+")"),
                new(ChatRole.User, userMessage)
            };
            var reply = await llm.CompleteAsync(message, [], ct);
            return reply.Text ?? "";
        }
    }
}
