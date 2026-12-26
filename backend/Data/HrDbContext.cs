namespace HrApp.Api.Data
{
    public class HrDbContext(DbContextOptions<HrDbContext> options) : DbContext(options)
    {
        public DbSet<Department> Departments => Set<Department>();
        public DbSet<Employee> Employees => Set<Employee>();
        public DbSet<Holiday> Holidays => Set<Holiday>();

        public DbSet<LeaveBalance> LeaveBalances => Set<LeaveBalance>();
        public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();



        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Employee>(e =>
            {
                e.Property(x => x.FullName).HasMaxLength(200);
                e.Property(x => x.Email).HasMaxLength(200);
                e.Property(x => x.Role).HasConversion<string>().HasMaxLength(20);
                e.HasIndex(x => x.Email).IsUnique();
                e.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.Manager).WithMany().HasForeignKey(x => x.ManagerId).OnDelete(DeleteBehavior.NoAction);
            });

            modelBuilder.Entity<Holiday>(e =>
            {
                e.Property(x => x.Name).HasMaxLength(100);
                e.HasIndex(x => x.Date).IsUnique();
            });

            modelBuilder.Entity<LeaveBalance>(e =>
            {
                e.Property(x => x.LeaveType).HasMaxLength(20);
                e.Property(x => x.RemainingDays).HasPrecision(5, 1);
                e.HasIndex(x => new { x.EmployeeId, x.LeaveType }).IsUnique();
            });

            modelBuilder.Entity<LeaveRequest>(e =>
            {
                e.Property(x => x.LeaveType).HasMaxLength(20);
                e.Property(x => x.Reason).HasMaxLength(500);
                e.Property(x => x.DecisionComment).HasMaxLength(500);
                e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            });
        }
    }
}
