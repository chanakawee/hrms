using HrApp.Api.Auth;
using System.Collections.Concurrent;

namespace HrApp.Api.Agent
{
    public record PendingApproval(string Id, string Action);
    public class ApiApprovalService : IApprovalService
    {
        private readonly ConcurrentDictionary<string, (int UserId, string Action, TaskCompletionSource<bool> Tcs)> _pending = new();
        public async Task<bool> AskAsync(string tool, string argsJson, TokenService.CurrentUser user, CancellationToken ct)
        {
            var id = Guid.NewGuid().ToString("N");
            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _pending[id] = (user.Id, $"{tool} {argsJson}", tcs);
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(TimeSpan.FromMinutes(2));
                using var registartion = timeout.Token.Register(() => tcs.TrySetResult(false));
                return await tcs.Task;
            }
            finally { _pending.TryRemove(id, out _); }
        }

        public IEnumerable<PendingApproval> PendingFor(int userId) =>
            _pending.Where(p=>p.Value.UserId == userId).Select(p=>new PendingApproval(p.Key, p.Value.Action));

        public bool Resolve(string id, int userId, bool approved) =>
            _pending.TryGetValue(id, out var p) && p.UserId == userId && p.Tcs.TrySetResult(approved);
    }
}
