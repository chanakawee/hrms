namespace HrApp.Api.Services
{
    public class LeaveRules
    {
        public static bool IsOffDay(DateOnly d, IReadOnlySet<DateOnly> holidays) =>
            d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || holidays.Contains(d);

        public static int CountWorkingDays(DateOnly start, DateOnly end, IReadOnlySet<DateOnly> holidays)
        {
            if (end < start) throw new ArgumentException("End date is before start date.");
            var days = 0;
            for (var d = start; d <= end; d = d.AddDays(1))
                if (!IsOffDay(d, holidays)) days++;
            return days;
        }
    }
}
