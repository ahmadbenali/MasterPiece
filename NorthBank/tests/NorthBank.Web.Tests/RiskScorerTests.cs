using System;
using System.Collections.Generic;
using System.Text;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests
{
    public class RiskScorerTests
    {
        // a calm, normal transfer: no signal applies
        private static RiskFacts Quiet() => new(
            Amount: 100m, AverageDebit: 100m, PriorTransferCount: 10, NewRecipient: false,
            TransfersLast10Min: 1, DailyTotalWithThis: 100m, DailyLimit: 2500m,
            FailedLoginsLast24h: 0, OtherCustomersSameNewRecipient24h: 0);

        // the starting limits: hold at 0.70, large from $1,000, fast from 3
        private static RiskResult Score(RiskFacts facts) => RiskScorer.Score(facts, new FraudRule());

        private static void AssertOnly(RiskFacts facts, string name, decimal weight)
        {
            var r = Score(facts);
            var f = Assert.Single(r.Factors);
            Assert.Equal(name, f.Name);
            Assert.Equal(weight, f.Weight);
            Assert.Equal(weight, r.Score);
            Assert.Equal("Low", r.Level);
        }

        [Fact]
        public void Quiet_transfer_is_Low_with_score_0()
        {
            var r = Score(Quiet());
            Assert.Equal(0m, r.Score);
            Assert.Equal("Low", r.Level);
            Assert.Empty(r.Factors);
        }

        [Fact] public void UnusualAmount_alone() => AssertOnly(Quiet() with { Amount = 500m }, "UnusualAmount", 0.30m);
        [Fact] public void NewRecipient_alone() => AssertOnly(Quiet() with { NewRecipient = true }, "NewRecipient", 0.25m);
        [Fact] public void ManyTransfersFast_alone() => AssertOnly(Quiet() with { TransfersLast10Min = 3 }, "ManyTransfersFast", 0.20m);
        [Fact] public void HighDailyTotal_alone() => AssertOnly(Quiet() with { DailyTotalWithThis = 2000m }, "HighDailyTotal", 0.15m);
        [Fact] public void RecentWrongPasswords_alone() => AssertOnly(Quiet() with { FailedLoginsLast24h = 3 }, "RecentWrongPasswords", 0.15m);
        [Fact] public void PopularNewRecipient_alone() => AssertOnly(Quiet() with { OtherCustomersSameNewRecipient24h = 3 }, "PopularNewRecipient", 0.25m);

        [Fact]
        public void An_amount_for_the_manager_is_always_held_even_to_a_known_recipient()
        {
            Assert.Equal("Medium", Score(Quiet() with { Amount = 2249.99m, DailyLimit = 100_000m }).Level);
            var r = Score(Quiet() with { Amount = 2250m, DailyLimit = 100_000m });
            Assert.Equal((0.40m, "High", "LargeAmount"), (r.Score, r.Level, Assert.Single(r.Factors).Name));

            // a manager amount below the large amount still gives a reason
            var low = RiskScorer.Score(Quiet() with { Amount = 600m }, new FraudRule { ManagerAmount = 600m });
            Assert.Equal(("High", "LargeAmount"), (low.Level, Assert.Single(low.Factors).Name));
        }

        [Fact]
        public void Amount_over_3x_average_triggers_UnusualAmount()
        {
            Assert.Contains(Score(Quiet() with { Amount = 300.01m }).Factors, x => x.Name == "UnusualAmount");
        }

        [Fact]
        public void Amount_exactly_3x_average_does_not()
        {
            Assert.Empty(Score(Quiet() with { Amount = 300m }).Factors);
        }

        [Fact]
        public void Large_amount_to_a_known_recipient_is_Medium_even_when_it_is_normal_for_the_customer()
        {
            var r = Score(Quiet() with { Amount = 1000m, AverageDebit = 1000m });
            Assert.Equal("LargeAmount", Assert.Single(r.Factors).Name);
            Assert.Equal(0.40m, r.Score);
            Assert.Equal("Medium", r.Level);
            Assert.Empty(Score(Quiet() with { Amount = 999.99m, AverageDebit = 1000m }).Factors);
        }

        [Fact]
        public void Large_amount_replaces_UnusualAmount_so_one_amount_is_never_counted_twice()
        {
            Assert.Equal("LargeAmount", Assert.Single(Score(Quiet() with { Amount = 1000m }).Factors).Name);   // also over 3x average
        }

        [Fact]
        public void New_customer_under_3_transfers_uses_1000_dollar_rule()
        {
            var newCustomer = Quiet() with { PriorTransferCount = 2, AverageDebit = null };
            Assert.Empty(Score(newCustomer with { Amount = 999.99m }).Factors);
            Assert.Single(Score(newCustomer with { Amount = 1000m }).Factors);
        }

        [Fact]
        public void Daily_total_at_80_percent_of_limit_triggers()
        {
            Assert.Single(Score(Quiet() with { DailyTotalWithThis = 2000m }).Factors);
            Assert.Empty(Score(Quiet() with { DailyTotalWithThis = 1999.99m }).Factors);
        }

        [Fact]
        public void Null_limit_never_triggers_HighDailyTotal()
        {
            Assert.Empty(Score(Quiet() with { DailyLimit = null, DailyTotalWithThis = 99999m }).Factors);
        }

        [Fact]
        public void Two_fast_transfers_do_not_trigger()
        {
            Assert.Empty(Score(Quiet() with { TransfersLast10Min = 2 }).Factors);
        }

        [Fact]
        public void Two_failed_logins_or_two_other_customers_do_not_trigger()
        {
            Assert.Empty(Score(Quiet() with { FailedLoginsLast24h = 2 }).Factors);
            Assert.Empty(Score(Quiet() with { OtherCustomersSameNewRecipient24h = 2 }).Factors);
        }

        [Fact]
        public void Score_0_35_is_Low()   // fast 0.20 + wrong passwords 0.15
        {
            var r = Score(Quiet() with { TransfersLast10Min = 3, FailedLoginsLast24h = 3 });
            Assert.Equal(0.35m, r.Score);
            Assert.Equal("Low", r.Level);
        }

        [Fact]
        public void Border_0_40_is_Medium()   // new recipient 0.25 + high daily total 0.15
        {
            var r = Score(Quiet() with { NewRecipient = true, DailyTotalWithThis = 2000m });
            Assert.Equal(0.40m, r.Score);
            Assert.Equal("Medium", r.Level);
        }

        [Fact]
        public void Score_0_65_is_Medium()   // unusual 0.30 + fast 0.20 + daily 0.15
        {
            var r = Score(Quiet() with { Amount = 500m, TransfersLast10Min = 3, DailyTotalWithThis = 2000m });
            Assert.Equal(0.65m, r.Score);
            Assert.Equal("Medium", r.Level);
        }

        [Fact]
        public void Border_0_70_is_High()   // unusual 0.30 + new recipient 0.25 + daily 0.15
        {
            var r = Score(Quiet() with { Amount = 500m, NewRecipient = true, DailyTotalWithThis = 2000m });
            Assert.Equal(0.70m, r.Score);
            Assert.Equal("High", r.Level);
        }

        [Fact]
        public void Score_is_capped_at_1()   // six signals (large amount replaces unusual) add up to 1.40
        {
            var all = Quiet() with
            {
                Amount = 1000m,
                NewRecipient = true,
                TransfersLast10Min = 3,
                DailyTotalWithThis = 2000m,
                FailedLoginsLast24h = 3,
                OtherCustomersSameNewRecipient24h = 3,
            };
            var r = Score(all);
            Assert.Equal(1m, r.Score);
            Assert.Equal("High", r.Level);
            Assert.Equal(6, r.Factors.Count);
        }

        [Fact]
        public void Reason_names_are_shown_as_words() =>
            Assert.Equal("Large Amount, New Recipient", RiskFactor.Words("LargeAmount, NewRecipient"));
    }
}
