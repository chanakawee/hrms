using HrApp.Api.Data;
using static HrApp.Api.Auth.TokenService;

namespace HrApp.Api.Services
{
    public class LeaveService(HrDbContext db)
    {
        public async Task<HashSet<DateOnly>> HolidaysAync(DateOnly start, DateOnly end, CancellationToken ct = default)
        => (await db.Holidays.Where(h=>h.Date >= start && h.Date <= end).Select(h=>h.Date).ToListAsync(ct)).ToHashSet();

        public async Task<int> CountWorkingDaysAsync(DateOnly start, DateOnly end, CancellationToken ct = default)
            => LeaveRules.CountWorkingDays(start, end, await HolidaysAync(start, end, ct));

        public IQueryable<LeaveRequest> Mine(CurrentUser user) =>
            db.LeaveRequests.Where(r=>r.EmployeeId == user.Id);
    }
}
