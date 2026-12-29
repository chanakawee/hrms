using HrApp.Api.Data;
using static HrApp.Api.Auth.TokenService;

namespace HrApp.Api.Services
{
    public class LeaveService(HrDbContext db)
    {
        public async Task<HashSet<DateOnly>> HolidaysAync(DateOnly start, DateOnly end, CancellationToken ct = default)
        => (await db.Holidays.Where(h => h.Date >= start && h.Date <= end).Select(h => h.Date).ToListAsync(ct)).ToHashSet();

        public async Task<int> CountWorkingDaysAsync(DateOnly start, DateOnly end, CancellationToken ct = default)
            => LeaveRules.CountWorkingDays(start, end, await HolidaysAync(start, end, ct));

        // scope: "mine" (own requests), "team" (direct reports), "all" (everyone; callers check the role first)
        public IQueryable<LeaveRequest> Query(CurrentUser user, string scope)
        {
            var q = db.LeaveRequests.Include(r => r.Employee).AsQueryable();
            return scope switch
            {
                "all" => q,
                "team" => q.Where(r => r.Employee!.ManagerId == user.Id),
                _ => q.Where(r => r.EmployeeId == user.Id)
            };
        }

        public async Task<(bool Ok, string Message, LeaveRequest? Request)> SubmitAsync(
            CurrentUser user, string type, DateOnly start, DateOnly end, string? reason, CancellationToken ct = default)
        {
            type = new[] { "Annual", "Sick", "Casual" }.FirstOrDefault(t => t.Equals(type, StringComparison.OrdinalIgnoreCase)) ?? "";
            if (type == "") return (false, "Leave type must be Annual, Sick or Casual", null);
            if (end < start) return (false, "End date is before start date", null);
            if (start < Clock.Today) return (false, "Start date is in the past", null);

            var days = await CountWorkingDaysAsync(start, end, ct);
            if (days == 0) return (false, "The dates contain no working days.", null);

            var balance = await db.LeaveBalances.FirstOrDefaultAsync(b => b.EmployeeId == user.Id && b.LeaveType == type, ct);
            var reserved = (await db.LeaveRequests.Where(r => r.EmployeeId == user.Id && r.LeaveType == type && r.Status == RequestStatus.Pending)
                .SumAsync(r => (int?)r.Days, ct)) ?? 0;
            var available = (balance?.RemainingDays ?? 0) - reserved; // pending requests reserve days
            if (available < days)
                return (false, $"Not enough {type} leave. Needed {days}, available {available:0.#}.", null);

            var overlaps = await db.LeaveRequests.AnyAsync(r => r.EmployeeId == user.Id &&
            (r.Status == RequestStatus.Pending || r.Status == RequestStatus.Approved) &&
            r.From <= end && start <= r.To, ct);
            if (overlaps)
                return (false, "These dates overlap another request.", null);

            var request = new LeaveRequest
            {
                EmployeeId = user.Id,
                LeaveType = type,
                From = start,
                To = end,
                Days = days,
                Reason = (reason ?? "").Trim(),
                Status = RequestStatus.Pending,
                CreatedAt = DateTime.UtcNow
            };
            db.LeaveRequests.Add(request);
            await db.SaveChangesAsync();
            return (true, "OK", request);

        }

        public async Task<(bool Ok, string Message)> CancelAsync(CurrentUser user, int id, CancellationToken ct = default)
        {
            var r = await db.LeaveRequests.FirstOrDefaultAsync(x => x.Id == id && x.EmployeeId == user.Id, ct);
            if (r is null) return (false, "Request not found"); // not yours: it "does not exist" for you
            if (r.Status != RequestStatus.Pending)
                return (false, $"Only pending requests can be cancelled. This one is {r.Status}");

            r.Status = RequestStatus.Cancelled;
            await db.SaveChangesAsync();
            return (true, "Cancelled.");
        }

        public async Task<(bool Ok, string Message)> DecideAsync(CurrentUser user, int id, bool approve, string? comment, CancellationToken ct = default)
        {
            if (!user.IsManagerOrHr) return (false, "Only managers and HR can decide requests.");
            var r = await db.LeaveRequests.Include(x => x.Employee).FirstOrDefaultAsync(x => x.Id == id, ct);

            if (r is null || r.Employee is null) return (false, "Request not found.");
            if (r.EmployeeId == user.Id) return (false, "You cannot decide your own request.");
            if (!user.IsHr && r.Employee.ManagerId != user.Id) return (false, "Request not found for your team.");
            if (r.Status != RequestStatus.Pending) return (false, $"Request is already {r.Status}.");
            if (approve)
            {
                var balance = await db.LeaveBalances.FirstOrDefaultAsync(b => b.EmployeeId == r.EmployeeId && b.LeaveType == r.LeaveType, ct);
                if (balance is null || balance.RemainingDays < r.Days)
                    return (false, "The employee no longer has enough balance.");
                balance.RemainingDays -= r.Days; // days are deducted on approval
            }
            r.Status = approve ? RequestStatus.Approved : RequestStatus.Rejected;
            r.DecidedById = user.Id;
            r.DecisionComment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
            await db.SaveChangesAsync(ct);
            return (true, approve ? "Approved." : "Rejected");

        }
    }
}
