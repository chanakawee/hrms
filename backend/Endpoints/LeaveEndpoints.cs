using HrApp.Api.Data;
using HrApp.Api.Services;

namespace HrApp.Api.Endpoints
{
    public static class LeaveEndpoints
    {
        public static void MapLeave(this WebApplication app)
        {
            app.MapGet("/api/leave/calcualte", async (DateOnly start, DateOnly end, HrDbContext db) =>
            {
                if (end < start) return Results.BadRequest(new { error = "End date is before start date" });
                var holidays = (await db.Holidays.Where(h => h.Date >= start && h.Date <= end).Select(h => h.Date).ToListAsync()).ToHashSet();

                return Results.Ok(new { days = LeaveRules.CountWorkingDays(start, end, holidays) });
            });
        }
    }
}
