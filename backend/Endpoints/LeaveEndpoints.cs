using HrApp.Api.Data;
using HrApp.Api.Services;
using static HrApp.Api.Auth.TokenService;

namespace HrApp.Api.Endpoints
{

    public record LeaveInput(string? LeaveType, DateOnly From, DateOnly To, string? Reason);
    public record DecisionInput(bool Approve, string? Comment);

    public static class LeaveEndpoints
    {
        public static void MapLeave(this WebApplication app)
        {
            var group = app.MapGroup("/api/leave");

            group.MapGet("/balances", async (ClaimsPrincipal principle, HrDbContext db) =>
            {
                var id = CurrentUser.From(principle).Id;
                return Results.Ok(await db.LeaveBalances.Where(b => b.EmployeeId == id)
                .OrderBy(b => b.LeaveType).Select(b => new { b.LeaveType, b.RemainingDays }).ToListAsync());
            });

            group.MapGet("/calculate", async (DateOnly start, DateOnly end, LeaveService leave) =>
            {
                if (end < start) return Results.BadRequest(new { error = "End date is before " });
                return Results.Ok(new { days = await leave.CountWorkingDaysAsync(start, end) });
            });

            group.MapGet("/requests", async (ClaimsPrincipal principle, string? scope, LeaveService leave) =>
            {
                var user = CurrentUser.From(principle);
                scope = (scope ?? "mine").ToLowerInvariant();
                if (scope is not ("mine" or "team" or "all")) return Results.BadRequest(new { error = "Unknown scope." });
                if (scope == "team" && !user.IsManagerOrHr) return Results.Forbid();

                var rows = await leave.Query(user, scope).OrderByDescending(r => r.CreatedAt).Take(200).ToListAsync();
                return Results.Ok(rows.Select(r => LeaveRequestDto.Of(r, user)));
            });

            group.MapPost("/requests/{id:int}/cancel", async (int id, ClaimsPrincipal principle, LeaveService leave) =>
            {
                var (ok, message) = await leave.CancelAsync(CurrentUser.From(principle), id);
                return ok ? Results.Ok() : Results.BadRequest(new { error = message });
            });

            // Approve or reject: the policy blocks Employees before any code runs.
            group.MapPost("/requests/{id:int}/decision", async (int id, DecisionInput input, ClaimsPrincipal principle, LeaveService leave) =>
            {
                var (ok, message) = await leave.DecideAsync(CurrentUser.From(principle), id, input.Approve, input.Comment);
                return ok ? Results.Ok() : Results.BadRequest(new { error = message });
            }).RequireAuthorization("ManagerOrHr");
        }
    }
}
