using HrApp.Api.Services;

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

            var hrHarain = Make("Harain HR", "hr@demo.test", UserRole.Hr, "HR Director", hrDept);
            var managerDil = Make("Dilani Manager", "dilini@demo.test", UserRole.Manager, "Engineering Manager", eng, hrHarain);
            var employeeChanaka = Make("Chanaka Employee", "chanaka@demo.test", UserRole.Employee, "Developer", eng, managerDil);
            db.Employees.AddRange(hrHarain, managerDil, employeeChanaka);
            await db.SaveChangesAsync(); // save employeed and load the employeeId's

            var holidays = new[] {
                new Holiday { Date = new DateOnly(2026, 12, 23), Name = "Poya Day" },
                new Holiday { Date = new DateOnly(2026, 12, 25), Name = "Christmas Day" },
                new Holiday { Date = new DateOnly(2027, 1, 14), Name = "Thai Pongal Day" },
                new Holiday { Date = new DateOnly(2027, 2, 4), Name = "Independence Day" }
            };

            db.Holidays.AddRange(holidays);
            var holidayDates = holidays.Select(h => h.Date).ToHashSet();

            // Two requests for Chanaka. The dates are relative to today, so the data always looks current.
            DateOnly Monday(DateOnly d) => d.AddDays(-(((int)d.DayOfWeek + 6) % 7));
            var thisMonday = Monday(Clock.Today);

            var approvedLeave = new LeaveRequest
            {
                EmployeeId = employeeChanaka.Id,
                LeaveType = "Annual",
                From = thisMonday.AddDays(-14),
                To = thisMonday.AddDays(-13),
                Reason = "Family Trip",
                Status = RequestStatus.Approved,
                DecidedById = managerDil.Id,
                CreatedAt = DateTime.UtcNow.AddDays(-20),
            };
            var pendingLeave = new LeaveRequest
            {
                EmployeeId = employeeChanaka.Id,
                LeaveType = "Casual",
                From = thisMonday.AddDays(63),
                To = thisMonday.AddDays(63),
                Reason = "Personal",
                Status = RequestStatus.Pending,
                CreatedAt = DateTime.UtcNow.AddDays(-1)
            };
            foreach (var r in new[] { approvedLeave, pendingLeave })
                r.Days = LeaveRules.CountWorkingDays(r.From, r.To, holidayDates);
            db.LeaveRequests.AddRange(approvedLeave, pendingLeave);

            foreach (var p in new[] { hrHarain, managerDil, employeeChanaka })
                db.LeaveBalances.AddRange(
                   new LeaveBalance { EmployeeId = p.Id, LeaveType = "Annual", RemainingDays = p == employeeChanaka ? 14 - approvedLeave.Days : 14 },
                   new LeaveBalance { EmployeeId = p.Id, LeaveType = "Sick", RemainingDays = 7 },
                   new LeaveBalance { EmployeeId = p.Id, LeaveType = "Casual", RemainingDays = 5 }
                    );

            await db.SaveChangesAsync();

        }
    }
}
