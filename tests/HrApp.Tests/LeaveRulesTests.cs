using HrApp.Api.Services;
using System;
using System.Collections.Generic;
using System.Text;

namespace HrApp.Tests
{
    public class LeaveRulesTests
    {
        private static readonly HashSet<DateOnly> Holidays = [new DateOnly(2026, 12, 25)];

        [Fact]
        public void Dec21_to_Dec31_2026_is_8_working_days() =>
            Assert.Equal(8, LeaveRules.CountWorkingDays(new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 31), Holidays));

        [Fact]
        public void A_weekend_has_no_working_days() =>
            Assert.Equal(0, LeaveRules.CountWorkingDays(new DateOnly(2026, 12, 26), new DateOnly(2026, 12, 27), Holidays));

        [Fact]
        public void End_before_start_is_rejected() =>
            Assert.Throws<ArgumentException>(() =>
            LeaveRules.CountWorkingDays(new DateOnly(2026, 12, 31), new DateOnly(2026, 12, 21), Holidays));
    }
}
