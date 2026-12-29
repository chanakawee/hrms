using HrApp.Api.Services;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;

namespace HrApp.Tests
{
    public class LeaveServiceTests
    {
        [Fact]
        public async Task Approving_deducts_the_balance()
        {
            var db = await TestDb.CreateAsync();
            var leave = new LeaveService(db);
            var chanaka = await TestDb.UserAsync(db, "chanaka@demo.test");
            var dilini = await TestDb.UserAsync(db, "dilini@demo.test");
            var start = TestDb.FutureMonday();

            var (ok, _, request) = await leave.SubmitAsync(chanaka, "Annual", start, start.AddDays(2), "Trip");
            Assert.True(ok);
            var before = (await db.LeaveBalances.FirstAsync(b => b.EmployeeId == chanaka.Id && b.LeaveType == "Annual")).RemainingDays;

            Assert.True((await leave.DecideAsync(dilini, request!.Id, approve: true, comment: null)).Ok);

            var after = (await db.LeaveBalances.FirstAsync(b => b.EmployeeId == chanaka.Id && b.LeaveType == "Annual")).RemainingDays;
            Assert.Equal(before - request.Days, after);
        }

        [Fact]
        public async Task An_employee_cannot_decide_requests()
        {
            var db = await TestDb.CreateAsync();
            var chanaka = await TestDb.UserAsync(db, "chanaka@demo.test");
            Assert.False((await new LeaveService(db).DecideAsync(chanaka, 2, approve: true, comment: null)).Ok);
        }

        [Fact]
        public async Task Nobody_can_decide_their_own_request()
        {
            var db = await TestDb.CreateAsync();
            var leave = new LeaveService(db);
            var hr = await TestDb.UserAsync(db, "hr@demo.test");
            var start = TestDb.FutureMonday();

            var (_, _, request) = await leave.SubmitAsync(hr, "Annual", start, start, "Day off");

            Assert.False((await leave.DecideAsync(hr, request!.Id, approve: true, comment: null)).Ok);
        }

        [Fact]
        public async Task HR_can_decide_any_request()
        {
            var db = await TestDb.CreateAsync();
            var hr = await TestDb.UserAsync(db, "hr@demo.test");
            Assert.True((await new LeaveService(db).DecideAsync(hr, 2, approve: true, comment: null)).Ok);   // request 2 is chanaka's
        }

        [Fact]
        public async Task A_pending_request_reserves_days()
        {
            var db = await TestDb.CreateAsync();
            var leave = new LeaveService(db);
            var chanaka = await TestDb.UserAsync(db, "chanaka@demo.test");
            var monday = TestDb.FutureMonday();

            var first = await leave.SubmitAsync(chanaka, "Annual", monday, monday.AddDays(11), "Two weeks");    // about 10 days
            var second = await leave.SubmitAsync(chanaka, "Annual", monday.AddDays(14), monday.AddDays(18), "One more week");

            Assert.True(first.Ok);
            Assert.False(second.Ok);
            Assert.Contains("Not enough", second.Message);
        }

        [Fact]
        public async Task Nobody_can_cancel_someone_elses_request()
        {
            var db = await TestDb.CreateAsync();
            var hr = await TestDb.UserAsync(db, "hr@demo.test");
            Assert.False((await new LeaveService(db).CancelAsync(hr, 2)).Ok);      // request 2 is chanaka's
        }
    }
}
