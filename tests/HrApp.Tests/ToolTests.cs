using HrApp.Api.Agent;
using HrApp.Api.Data;
using HrApp.Api.Services;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using static HrApp.Api.Auth.TokenService;


namespace HrApp.Tests
{
    public class ToolTests
    {
        [Fact]
        public async Task The_balance_tool_reads_only_the_callers_rows()
        {
            var db = await TestDb.CreateAsync();
            var chanaka = await db.Employees.FirstAsync(e => e.Email == "chanaka@demo.test");
            var json = await new GetLeaveBalanceTool(db).ExecuteAsync(
                "{}", new CurrentUser(chanaka.Id, chanaka.FullName, chanaka.Role), default);

            Assert.Equal(3, JsonDocument.Parse(json).RootElement.GetArrayLength()); //chanaka - annual, sick, cacual
        }

        [Fact]
        public async Task The_calculate_tool_uses_the_holiday_table()
        {
            var db = await TestDb.CreateAsync();
            var tool = new CalculateLeaveDaysTool(new LeaveService(db), db);
            var text = await tool.ExecuteAsync("""{"from":"2026-12-21","to":"2026-12-31"}""", new CurrentUser(1, "Chanaka", UserRole.Employee), default);

            Assert.StartsWith("7 working days", text); 
            Assert.Contains("Poya Day", text); //23 poya day
            Assert.Contains("Christmas Day", text);

        }
    }
}
