using static HrApp.Api.Auth.TokenService;

namespace HrApp.Api.Data
{
    public record LeaveRequestDto(
    int Id, int EmployeeId, string EmployeeName, string LeaveType, DateOnly From, DateOnly To,
    int Days, string Reason, string Status, string? DecisionComment, bool CanDecide, bool CanCancel)
    {
        public static LeaveRequestDto Of(LeaveRequest r, CurrentUser viewer) => new(
            r.Id, r.EmployeeId, r.Employee?.FullName ?? "", r.LeaveType, r.From, r.To, r.Days, r.Reason,
            r.Status.ToString(), r.DecisionComment,
            CanDecide: r.Status == RequestStatus.Pending && viewer.IsManagerOrHr && r.EmployeeId != viewer.Id
                       && (viewer.IsHr || r.Employee?.ManagerId == viewer.Id),
            CanCancel: r.Status == RequestStatus.Pending && r.EmployeeId == viewer.Id);
    }
}
