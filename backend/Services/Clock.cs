namespace HrApp.Api.Services
{
    public static class Clock
    {
        public static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);
    }
}
