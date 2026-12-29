using HrApp.Api.Data;
using static HrApp.Api.Auth.TokenService;

namespace HrApp.Api.Services
{
    public class AccessService(HrDbContext db)
    {
        public IQueryable<Employee> VisibleEmployees(CurrentUser u) => u.Role switch
        {
            UserRole.Hr => db.Employees.Where(e => e.IsActive),
            UserRole.Manager => db.Employees.Where(e => e.IsActive && (e.ManagerId == u.Id || e.Id == u.Id)),
            _ => db.Employees.Where(e => e.Id == u.Id)
        };
    }
}
