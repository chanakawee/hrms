using HrApp.Api.Data;
using HrApp.Api.Services;

namespace HrApp.Api.Endpoints
{
    public static class LeaveEndpoints
    {
        public static void MapLeave(this WebApplication app)
        {
            app.MapGet("/api/leave/calcualte", async (DateOnly start, DateOnly end, LeaveService leaveService) =>
            {
                if (end < start) return Results.BadRequest(new { error = "End date is before start date" });
                return Results.Ok(new { days = await leaveService.CountWorkingDaysAsync(start, end) });
            });
        }
    }
}
