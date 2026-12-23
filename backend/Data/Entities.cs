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
}
