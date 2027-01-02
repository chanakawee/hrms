using static HrApp.Api.Auth.TokenService;

namespace HrApp.Api.Agent
{
    public enum Permission { Allow, Ask, Deny }

    public interface IPermissionPolicy
    {
        Permission Decide(string toolName, CurrentUser user);
    }
    public interface IApprovalService
    {
        Task<bool> AskAsync(string toolName, string argsJson, CurrentUser user, CancellationToken ct);
    }

    public class HrPermissionPolicy : IPermissionPolicy
    {
        private static readonly HashSet<string> ManagerOnly =
        ["list_team_pending_requests", "approve_leave_request"];

        // Anything that changes data asks the user first.
        private static readonly HashSet<string> NeedsApproval =
            ["submit_leave_request", "cancel_leave_request", "approve_leave_request"];

        public Permission Decide(string toolName, CurrentUser user)
        {
            if (ManagerOnly.Contains(toolName) && !user.IsManagerOrHr) return Permission.Deny;
            if (NeedsApproval.Contains(toolName)) return Permission.Ask;
            return Permission.Allow;
        }
    }
}
