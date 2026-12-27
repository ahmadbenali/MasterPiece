using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class PotTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    private async Task<T> With<T>(Func<PotService, Task<T>> work)
    {
        await using var db = fixture.NewContext();
        return await work(new PotService(db, new TransferService(db)));
    }

    private Task<string?> Create(Account a, string name = "Laptop", decimal goal = 800m) =>
        With(s => s.CreateAsync(a.CustomerId, new PotFormDto { Name = name, Goal = goal }));
    private Task<string?> Move(Account a, int pot, string direction, decimal amount, string? reference = null) =>
        With(s => s.MoveAsync(a.CustomerId, new PotMoveDto { PotId = pot, Direction = direction, Amount = amount, Reference = reference ?? PotService.NewReference() }));
    private Task<string?> Delete(Account a, int pot) => With(s => s.DeleteAsync(a.CustomerId, pot));
    private Task<PotsPageDto> Page(Account a) => With(s => s.GetPageAsync(a.CustomerId));

    private async Task<SendResult> Transfer(Account from, decimal amount)
    {
        await using var db = fixture.NewContext();
        return await new TransferService(db).SendAsync(from.CustomerId, new TransferDto
        {
            Reference = "TX-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6)), Recipient = "Some Person",
            Bank = "Other Bank", Destination = "GB29NWBK60161331926819", Amount = amount,
        });
    }

    // a customer with an empty pot
    private async Task<(Account Me, int Pot)> WithPot(decimal balance = 1000m)
    {
        var me = await fixture.SeedCustomerAsync(balance);
        Assert.Null(await Create(me));
        return (me, Assert.Single((await Page(me)).Pots).PotId);
    }

    // The money rules, checked in the database: "total" is all the money this customer must still have,
    // and every balance must be explained by the transactions.
    private async Task Holds(Account me, decimal account, decimal inPots, decimal start = 1000m)
    {
        await using var db = fixture.NewContext();
        Assert.Equal(account, await db.Accounts.Where(a => a.AccountId == me.AccountId).Select(a => a.Balance).SingleAsync());
        var pots = await db.SavingsPots.Where(p => p.CustomerId == me.CustomerId).ToListAsync();
        Assert.Equal(inPots, pots.Sum(p => p.Balance));

        var rows = await db.Transactions.Where(t => t.AccountId == me.AccountId).ToListAsync();
        decimal Net(IEnumerable<Transaction> of) => of.Sum(t => t.Direction == "Credit" ? t.Amount : -t.Amount);
        Assert.Equal(account, start + Net(rows));
        Assert.All(pots, p => Assert.Equal(p.Balance, -Net(rows.Where(t => t.PotId == p.PotId))));
    }

    [Fact]
    public async Task Create_shows_an_empty_pot_with_its_goal()
    {
        var (me, _) = await WithPot();
        var pot = Assert.Single((await Page(me)).Pots);
        Assert.Equal(("Laptop", 800m, 0m, 0, false), (pot.Name, pot.Goal, pot.Balance, pot.Percent, pot.Reached));
        await Holds(me, 1000m, 0m);
    }

    [Theory]
    [InlineData("", 800)]
    [InlineData("   ", 800)]
    [InlineData("Laptop", 0)]
    [InlineData("Laptop", -5)]
    [InlineData("Laptop", 1.234)]
    [InlineData("Laptop", 1000000.01)]
    public async Task Create_refuses_a_wrong_form(string name, decimal goal)
    {
        var me = await fixture.SeedCustomerAsync();
        Assert.NotNull(await Create(me, name, goal));
        Assert.NotNull(await Create(me, new string('x', 51)));
        Assert.Empty((await Page(me)).Pots);
    }

    [Fact]
    public async Task Create_many_times_at_once_makes_one_pot()
    {
        var me = await fixture.SeedCustomerAsync();
        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Create(me)));
        Assert.Single(results, r => r is null);
        Assert.Single((await Page(me)).Pots);
    }

    [Fact]
    public async Task The_pot_limit_holds_at_the_same_moment_and_a_deleted_pot_frees_a_place()
    {
        var me = await fixture.SeedCustomerAsync();
        var results = await Task.WhenAll(Enumerable.Range(0, PotService.MaxPots + 4).Select(i => Create(me, $"Pot {i}")));
        Assert.Equal(PotService.MaxPots, results.Count(r => r is null));

        var first = (await Page(me)).Pots[0];
        Assert.Null(await Delete(me, first.PotId));
        Assert.Null(await Create(me, first.Name));   // the name is free again too
    }

    [Fact]
    public async Task Move_in_and_out_keeps_the_money_and_writes_rows()
    {
        var (me, pot) = await WithPot();
        Assert.Null(await Move(me, pot, "in", 200.50m));
        await Holds(me, 799.50m, 200.50m);
        Assert.Equal(25, Assert.Single((await Page(me)).Pots).Percent);

        Assert.Null(await Move(me, pot, "out", 50.50m));
        await Holds(me, 850m, 150m);

        await using var db = fixture.NewContext();
        var rows = await db.Transactions.Where(t => t.PotId == pot).OrderBy(t => t.TransactionId)
            .Select(t => new { t.Direction, t.TransactionType, t.Description, t.Status }).ToListAsync();
        Assert.Equal([new { Direction = "Debit", TransactionType = "PotIn", Description = (string?)"Moved to pot: Laptop", Status = "Completed" },
            new { Direction = "Credit", TransactionType = "PotOut", Description = (string?)"Moved back from pot: Laptop", Status = "Completed" }], rows);
    }

    [Fact]
    public async Task A_pot_can_go_past_its_goal_and_the_bar_stops_at_100()
    {
        var (me, pot) = await WithPot();
        Assert.Null(await Move(me, pot, "in", 799.99m));
        Assert.Equal((99, false), ((await Page(me)).Pots[0].Percent, (await Page(me)).Pots[0].Reached));
        Assert.Null(await Move(me, pot, "in", 100m));
        Assert.Equal((100, true), ((await Page(me)).Pots[0].Percent, (await Page(me)).Pots[0].Reached));
    }

    [Fact]
    public async Task Too_much_money_is_refused_both_ways()
    {
        var (me, pot) = await WithPot();
        Assert.Contains("Not enough money in your account", await Move(me, pot, "in", 1000.01m));
        Assert.Null(await Move(me, pot, "in", 1000m));   // everything is allowed
        Assert.Contains("Not enough money in this pot", await Move(me, pot, "out", 1000.01m));
        await Holds(me, 0m, 1000m);
    }

    [Theory]
    [InlineData("in", 0, null)]
    [InlineData("in", -10, null)]
    [InlineData("out", -10, null)]
    [InlineData("in", 1.234, null)]
    [InlineData("sideways", 10, null)]
    [InlineData("in", 10, "")]
    [InlineData("in", 10, "TX-0123456789AB")]
    public async Task Move_refuses_a_wrong_form(string direction, decimal amount, string? reference)
    {
        var (me, pot) = await WithPot();
        Assert.NotNull(await Move(me, pot, direction, amount, reference));
        await Holds(me, 1000m, 0m);
    }

    [Theory]
    [InlineData("in")]
    [InlineData("out")]
    public async Task A_double_click_moves_once_and_says_so(string direction)
    {
        var (me, pot) = await WithPot();
        if (direction == "out") Assert.Null(await Move(me, pot, "in", 1000m));

        // the whole balance: the second click finds no money left, and must not say "not enough money"
        var reference = PotService.NewReference();
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Move(me, pot, direction, 1000m, reference)));

        Assert.Single(results, r => r is null);
        Assert.All(results.Where(r => r is not null), r => Assert.Equal(PotService.AlreadyMoved, r));
        await Holds(me, direction == "in" ? 0m : 1000m, direction == "in" ? 1000m : 0m);
    }

    [Fact]
    public async Task Many_moves_and_a_transfer_at_once_never_lose_or_make_money()
    {
        for (var round = 0; round < 5; round++)
        {
            var (me, pot) = await WithPot();
            Assert.Null(await Move(me, pot, "in", 300m));   // 700 and 300

            var moves = Enumerable.Range(0, 5).SelectMany(_ => new[] { Move(me, pot, "in", 250m), Move(me, pot, "out", 200m) }).ToList();
            var transfer = Transfer(me, 400m);
            await Task.WhenAll([.. moves, transfer]);

            // a move is done or refused for a reason, never a crash or a deadlock
            Assert.All(moves, m => Assert.True(m.Result is null || m.Result.StartsWith("Not enough money"), m.Result));
            var into = moves.Where((_, i) => i % 2 == 0).Count(m => m.Result is null) * 250m;
            var back = moves.Where((_, i) => i % 2 == 1).Count(m => m.Result is null) * 200m;
            var sent = (await transfer).Outcome == SendOutcome.Refused ? 0m : 400m;
            Assert.NotEqual(TransferService.Busy, (await transfer).Error);
            await Holds(me, 700m - into + back - sent, 300m + into - back);
        }
    }

    [Fact]
    public async Task Delete_gives_the_money_back_once_even_during_a_move()
    {
        for (var round = 0; round < 5; round++)
        {
            var (me, pot) = await WithPot();
            Assert.Null(await Move(me, pot, "in", 300m));

            var deletes = Enumerable.Range(0, 4).Select(_ => Delete(me, pot)).ToList();
            var move = Move(me, pot, "in", 100m);
            await Task.WhenAll([.. deletes, move]);

            Assert.Equal(1, deletes.Count(d => d.Result is null));
            Assert.Equal(3, deletes.Count(d => d.Result == PotService.NotFound));   // so never "the bank was busy" (a deadlock)
            Assert.True(await move is null or PotService.NotFound);
            await Holds(me, 1000m, 0m);
            Assert.Empty((await Page(me)).Pots);
        }
    }

    [Fact]
    public async Task Deleting_an_empty_pot_writes_no_row()
    {
        var (me, pot) = await WithPot();
        Assert.Null(await Delete(me, pot));
        Assert.Equal(PotService.NotFound, await Move(me, pot, "in", 10m));
        await Holds(me, 1000m, 0m);
        await using var db = fixture.NewContext();
        Assert.False(await db.Transactions.AnyAsync(t => t.PotId == pot));
    }

    [Fact]
    public async Task Another_customer_cannot_see_or_change_a_pot()
    {
        var (me, pot) = await WithPot();
        Assert.Null(await Move(me, pot, "in", 300m));
        var thief = await fixture.SeedCustomerAsync();

        Assert.Empty((await Page(thief)).Pots);
        Assert.Equal(PotService.NotFound, await Move(thief, pot, "in", 10m));
        Assert.Equal(PotService.NotFound, await Move(thief, pot, "out", 10m));
        Assert.Equal(PotService.NotFound, await Delete(thief, pot));
        await Holds(me, 700m, 300m);
        await Holds(thief, 1000m, 0m);
    }

    [Fact]
    public async Task A_suspended_account_moves_nothing()
    {
        var (me, pot) = await WithPot();
        Assert.Null(await Move(me, pot, "in", 300m));
        await using (var db = fixture.NewContext())
            await db.Accounts.Where(a => a.AccountId == me.AccountId).ExecuteUpdateAsync(s => s.SetProperty(a => a.Status, "Suspended"));

        Assert.Contains("not active", await Move(me, pot, "in", 10m));
        Assert.Contains("not active", await Move(me, pot, "out", 10m));
        Assert.Contains("not active", await Delete(me, pot));
        await Holds(me, 700m, 300m);
    }

    [Fact]
    public async Task Money_in_a_pot_cannot_be_sent_until_it_is_back()
    {
        var (me, pot) = await WithPot(100m);
        Assert.Null(await Move(me, pot, "in", 80m));
        Assert.Contains("Not enough money", (await Transfer(me, 50m)).Error);
        Assert.Null(await Move(me, pot, "out", 80m));
        Assert.Equal(SendOutcome.Sent, (await Transfer(me, 50m)).Outcome);
        await Holds(me, 50m, 0m, start: 100m);
    }

    [Fact]
    public async Task A_move_is_not_spending_not_a_transfer_and_not_shown_to_staff()
    {
        var (me, pot) = await WithPot(5000m);
        await using var db = fixture.NewContext();
        var review = new FraudReviewService(db);
        var before = await review.GetMenuCountsAsync();

        Assert.Null(await Move(me, pot, "in", 3000m));   // more than the $2,500 daily limit and the $1,000 "large amount"
        Assert.Null(await Move(me, pot, "out", 1000m));
        long id = await db.Transactions.Where(t => t.PotId == pot && t.Direction == "Debit").Select(t => t.TransactionId).SingleAsync();

        // Insights and categories
        var spending = new SpendingService(db);
        var month = await spending.GetInsightsAsync(me.CustomerId);
        Assert.Equal((0m, 0m, 0), (month.MoneyIn, month.MoneyOut, month.Categories.Count));
        Assert.NotNull(await spending.SetCategoryAsync(me.CustomerId, id, 1));

        // the daily limit, the fraud score and the staff pages
        var transfers = new TransferService(db);
        Assert.Equal(0m, (await transfers.GetLimitsAsync(me.CustomerId))!.SentToday);
        Assert.False(await db.FraudAssessments.AnyAsync(a => a.TransactionId == id));
        Assert.Equal(before, await review.GetMenuCountsAsync());
        Assert.DoesNotContain(await review.GetStreamAsync(100), r => r.AccountId == me.AccountId);
        Assert.Null(await review.GetCaseAsync(id));

        // History: only under "All"
        async Task<int> Rows(string? direction) =>
            (await transfers.GetHistoryPageAsync(me.CustomerId, new HistoryFilterDto { Direction = direction })).Items.Count(i => i.IsPotMove);
        Assert.Equal((2, 0, 0), (await Rows(null), await Rows("in"), await Rows("out")));

        // the customer and staff both see where the money is
        Assert.Equal((3000m, 2000m), (await transfers.GetAccountsAsync(me.CustomerId)).Select(a => (a.Balance, a.InPots)).Single());
        Assert.Equal(2000m, (await new CustomerAdminService(db).GetAsync()).Accounts.Single(a => a.AccountId == me.AccountId).InPots);
    }
}
