using HrApp.Api.Auth;

namespace HrApp.Api.Agent
{
    public class AllowAllPolicy : IPermissionPolicy
    {
        public Permission Decide(string toolName, TokenService.CurrentUser user) => Permission.Allow;
    }

    public class NoApproval : IApprovalService
    {
        public Task<bool> AskAsync(string toolName, string argsJson, TokenService.CurrentUser user, CancellationToken ct) => Task.FromResult(false);
    }

    public class NullSessionStore : ISessionStore // the subagent's working messages are thrown away
    {
        public Task AppendAsync(string sessionId, ChatMessage message) => Task.CompletedTask;

        public Task<List<ChatMessage>> LoadAsync(string sessionId) => Task.FromResult(new List<ChatMessage>());
    }
}
