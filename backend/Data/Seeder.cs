namespace HrApp.Api.Data
{
    public static class Seeder
    {
        public const string DemoPassword = "123"; //TODO- change to Passw0rd!

        public static async Task SeedAsync(HrDbContext db, IPasswordHasher<Employee> hasher)
        {
            if (await db.Employees.AnyAsync()) return;

            var eng = new Department { Name = "Engineering" };
            var hrDept = new Department { Name = "Human Resources" };
            db.Departments.AddRange(eng, hrDept);

            Employee Make(string name, string email, UserRole role, string title, Department dept, Employee? manager = null)
            {
                var e = new Employee { FullName = name, Email = email, Role = role, JobTitle = title, Department = dept, Manager = manager };
                e.PasswordHash = hasher.HashPassword(e, DemoPassword);
                return e;
            }

            var hr = Make("Harain HR", "hr@demo.test", UserRole.Hr, "HR Director", hrDept);
            var dilManager = Make("Dilani Manager", "dilini@demo.test", UserRole.Manager, "Engineering Manager", eng, hr);
            var employee = Make("Chanaka Employee", "chanaka@demo.test", UserRole.Employee, "Developer", eng, dilManager);
            db.Employees.AddRange(hr, dilManager, employee);

            db.Holidays.AddRange(
                new Holiday { Date = new DateOnly(2026, 12, 23), Name = "Poya Day" },
                new Holiday { Date = new DateOnly(2026, 12, 25), Name = "Christmas Day" },
                new Holiday { Date = new DateOnly(2027, 1, 14), Name = "Thai Pongal Day" },
                new Holiday { Date = new DateOnly(2027, 2, 4), Name = "Independence Day" }
                );


            await db.SaveChangesAsync();

        }
    }
}
