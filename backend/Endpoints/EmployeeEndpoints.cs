using HrApp.Api.Services;
using static HrApp.Api.Auth.TokenService;

namespace HrApp.Api.Endpoints
{
    public static class EmployeeEndpoints
    {
        public static void MapEmployees(this WebApplication app)
        {
            app.MapGroup("/api/employees").RequireAuthorization("ManagerOrHr")
                .MapGet("/", async (ClaimsPrincipal principle, AccessService access) =>
                {
                    var people = await access.VisibleEmployees(CurrentUser.From(principle))
                    .OrderBy(e => e.FullName)
                    .Select(e => new { e.Id, e.FullName, e.Email, Role = e.Role.ToString(), e.JobTitle })
                    .ToListAsync();
                    return Results.Ok(people);
                });
        }
    }
}
