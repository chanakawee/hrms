using HrApp.Api.Agent;
using HrApp.Api.Data;
using System;
using System.Collections.Generic;
using System.Text;
using static HrApp.Api.Auth.TokenService;

namespace HrApp.Tests
{
    public class PermissionPolicyTests
    {
        [Theory]
        [InlineData(UserRole.Employee, "get_leave_balance", Permission.Allow)]
        [InlineData(UserRole.Employee, "submit_leave_request", Permission.Ask)]
        [InlineData(UserRole.Employee, "approve_leave_request", Permission.Deny)]
        [InlineData(UserRole.Employee, "list_team_pending_requests", Permission.Deny)]
        [InlineData(UserRole.Employee, "check_leave_policy", Permission.Allow)]
        [InlineData(UserRole.Manager, "approve_leave_request", Permission.Ask)]
        [InlineData(UserRole.Manager, "list_team_pending_requests", Permission.Allow)]
        [InlineData(UserRole.Hr, "approve_leave_request", Permission.Ask)]        
        public void Policy_matches_the_matrix(UserRole role, string tool, Permission expected) =>
        Assert.Equal(expected, new HrPermissionPolicy().Decide(tool, new CurrentUser(1, "Test", role)));
    }
}
