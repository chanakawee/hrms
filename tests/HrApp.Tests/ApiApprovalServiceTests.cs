using HrApp.Api.Agent;
using HrApp.Api.Data;
using System;
using System.Collections.Generic;
using System.Text;
using static HrApp.Api.Auth.TokenService;

namespace HrApp.Tests
{
    public class ApiApprovalServiceTests
    {
        private static readonly CurrentUser Chanaka = new(1, "Chanaka", UserRole.Employee);

        [Fact]
        public async Task Approving_releases_the_waiting_loop()
        {
            var svc = new ApiApprovalService();
            var waiting = svc.AskAsync("submit_leave_request", "{}", Chanaka, default);

            var pending = Assert.Single(svc.PendingFor(Chanaka.Id));
            Assert.True(svc.Resolve(pending.Id, Chanaka.Id, approved: true));

            Assert.True(await waiting);
        }

        [Fact]
        public async Task Only_the_user_who_was_asked_can_answer()
        {
            var svc = new ApiApprovalService();
            var waiting = svc.AskAsync("t", "{}", Chanaka, default);
            var pending = Assert.Single(svc.PendingFor(1));

            Assert.False(svc.Resolve(pending.Id, userId: 2, approved: true));   // someone else is refused
            Assert.True(svc.Resolve(pending.Id, userId: 1, approved: false));
            Assert.False(await waiting);
        }

        [Fact]
        public async Task No_answer_counts_as_no()
        {
            using var cts = new CancellationTokenSource();
            var waiting = new ApiApprovalService().AskAsync("t", "{}", Chanaka, cts.Token);

            cts.Cancel();

            Assert.False(await waiting);
        }
    }
}
