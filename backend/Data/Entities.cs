namespace HrApp.Api.Data
{
    public enum UserRole { Employee, Manager, Hr }

    public class Department
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }

    public class Employee
    {
        public int Id { set; get; }
        public string FullName { get; set; } = "";
        public string Email { get; set; } = "";
        public string PasswordHash { get; set; } = "";
        public UserRole Role { get; set; }
        public string JobTitle { get; set; } = "";
        public bool IsActive { get; set; } = true;

        public int DepartmentId { get; set; }
        public Department? Department { get; set; }
        public int? ManagerId { get; set; }
        public Employee? Manager { get; set; }
    }

    public class Holiday
    {
        public int Id { get; set; }
        public DateOnly Date { get; set; }
        public string Name { get; set; } = "";
    }

    public enum RequestStatus { Pending, Approved, Rejected, Cancelled }

    public class LeaveBalance
    {
        public int Id { get; set; }
        public int EmployeeId { get; set; }
        public Employee? Employee { get; set; }
        public string LeaveType { get; set; } = ""; //Annual, Sick, Casual
        public decimal RemainingDays { get; set; }
    }

    public class LeaveRequest
    {
        public int Id { get; set; }
        public int EmployeeId { get; set; }
        public Employee? Employee { get; set; }
        public string LeaveType { get; set; } = "";
        public DateOnly From { get; set; }
        public DateOnly To { get; set; }
        public int Days { get; set; }
        public string Reason { get; set; } = "";
        public RequestStatus Status { get; set; } = RequestStatus.Pending;
        public int? DecidedById { get; set; }
        public string? DecisionComment { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
