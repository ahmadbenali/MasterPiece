using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Controllers;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class AuditTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    private async Task<AuditPageDto> Get(AuditFilterDto filter)
    {
        await using var db = fixture.NewContext();
        return await new AuditService(db).GetAsync(filter);
    }

    // a new staff member for each test, so tests in the same database do not see each other's rows
    private async Task<int> SeedStaff(string role = "Admin", string status = "Active")
    {
        await using var db = fixture.NewContext();
        var user = new User { Email = $"{Guid.NewGuid():N}@test.local", PasswordHash = "x", FullName = "Omar Agent", Role = role, Status = status, CreatedAt = DateTime.UtcNow };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user.UserId;
    }

    private async Task Log(int userId, string action, string type = "User", string id = "1", DateTime? at = null)
    {
        await using var db = fixture.NewContext();
        db.AuditLogs.Add(new AuditLog { UserId = userId, Action = action, EntityType = type, EntityId = id, CreatedAt = at ?? DateTime.UtcNow });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Filters_by_staff_action_and_whole_days()
    {
        var staff = await SeedStaff();
        var other = await SeedStaff();
        await Log(staff, "SuspendCustomer", at: new DateTime(2026, 12, 9, 23, 59, 59));
        await Log(staff, "SuspendCustomer", at: new DateTime(2026, 12, 10, 0, 0, 0));
        await Log(staff, "ApproveCustomer", at: new DateTime(2026, 12, 11, 23, 59, 59));
        await Log(staff, "SuspendCustomer", at: new DateTime(2026, 12, 12, 0, 0, 0));
        await Log(other, "SuspendCustomer", at: new DateTime(2026, 12, 10));

        Assert.Equal(4, (await Get(new() { StaffId = staff })).Total);
        Assert.Equal(3, (await Get(new() { StaffId = staff, Action = "SuspendCustomer" })).Total);
        var days = await Get(new() { StaffId = staff, From = new(2026, 12, 10), To = new(2026, 12, 11) });
        Assert.Equal(["ApproveCustomer", "SuspendCustomer"], days.Items.Select(i => i.Action));   // newest first, both days included
        Assert.Equal(4, (await Get(new() { StaffId = staff, From = DateOnly.MinValue, To = DateOnly.MaxValue })).Total);
        Assert.Equal(0, (await Get(new() { StaffId = -1 })).Total);
    }

    [Fact]
    public async Task Changes_made_by_customers_are_never_shown()
    {
        var customer = (await fixture.SeedCustomerAsync()).CustomerId;
        await Log(customer, "ChangePin", "Customer", customer.ToString());

        var page = await Get(new() { StaffId = customer });

        Assert.Empty(page.Items);
        Assert.DoesNotContain("ChangePin", page.Actions);
        Assert.DoesNotContain(page.Staff, s => s.UserId == customer);
    }

    [Fact]
    public async Task Pages_hold_25_rows_and_a_wrong_page_number_shows_the_nearest()
    {
        var staff = await SeedStaff();
        for (var i = 1; i <= AuditService.PageSize + 1; i++) await Log(staff, $"Action{i}");

        var first = await Get(new() { StaffId = staff });
        var tooFar = await Get(new() { StaffId = staff, PageNumber = 99 });
        var negative = await Get(new() { StaffId = staff, PageNumber = -5 });

        Assert.Equal((26, 1, 2, 25, "Action26"), (first.Total, first.PageNumber, first.PageCount, first.Items.Count, first.Items[0].Action));
        Assert.Equal((2, "Action1"), (tooFar.PageNumber, Assert.Single(tooFar.Items).Action));
        Assert.Equal(1, negative.PageNumber);
    }

    [Fact]
    public async Task Rows_name_what_they_are_about_and_link_to_it()
    {
        var staff = await SeedStaff("Manager");
        var agent = await SeedStaff(status: "Deleted");   // also: a user without an account, so the two ids below are different numbers
        var customer = await fixture.SeedCustomerAsync();
        Assert.NotEqual(customer.CustomerId, customer.AccountId);
        await Log(staff, "SuspendCustomer", "User", customer.CustomerId.ToString());
        await Log(staff, "CashDeposit", "Account", customer.AccountId.ToString());
        await Log(staff, "RejectTransfer", "Transaction", "20018");
        await Log(staff, "DeleteAgent", "Agent", agent.ToString());
        await Log(staff, "ChangeFraudRule", "FraudRule", "Hold score");
        await Log(staff, "SuspendCustomer", "User", "987654");   // not in the database: still shown

        var page = await Get(new() { StaffId = staff });

        var customerPage = $"/admin/customer/{customer.CustomerId}";
        Assert.Equal([("Test Person", customerPage), ("Account of Test Person", customerPage), ("Transfer 20018", "/admin/investigation/20018"),
            ("Agent Omar Agent", null), ("Hold score", null), ("User 987654", null)], page.Items.Reverse().Select(i => (i.On, i.Url)));
        Assert.Contains(page.Staff, s => s.UserId == agent && s.Status == "Deleted");   // their history still matters
    }

    [Fact]
    public void Only_a_manager_can_open_it() =>
        Assert.Equal("Manager", typeof(ManagerController).GetCustomAttribute<AuthorizeAttribute>()!.Roles);
}
