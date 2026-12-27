using System.Reflection;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Controllers;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class CaseNoteTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

    private async Task<(long Id, Account From, Account To)> Send(decimal amount)
    {
        var from = await fixture.SeedCustomerAsync(5000m);
        var to = await fixture.SeedCustomerAsync(0m);
        await using var db = fixture.NewContext();
        await new TransferService(db).SendAsync(from.CustomerId, new TransferDto
        {
            Reference = "TX-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6)),
            Recipient = "Some Person", Bank = "NorthBank", Destination = to.AccountNumber, Amount = amount,
        });
        return (await db.Transactions.Where(t => t.AccountId == from.AccountId).Select(t => t.TransactionId).SingleAsync(), from, to);
    }

    private async Task<string?> Add(long id, int staff, string? text, string? name = null, byte[]? file = null)
    {
        await using var db = fixture.NewContext();
        return await new CaseService(db).AddNoteAsync(id, staff, text, name, file);
    }

    private async Task<List<CaseNoteDto>?> Notes(long id)
    {
        await using var db = fixture.NewContext();
        return await new CaseService(db).GetNotesAsync(id);
    }

    private async Task<string?> Decide(long id, int staff, bool approve, string? reason)
    {
        await using var db = fixture.NewContext();
        var review = new FraudReviewService(db);
        return approve ? await review.ApproveAsync(id, staff, "Manager", reason) : await review.RejectAsync(id, staff, "Manager", reason);
    }

    [Fact]
    public async Task Notes_are_listed_newest_first_before_and_after_the_decision()
    {
        var (id, from, _) = await Send(2400m);
        Assert.Empty((await Notes(id))!);
        Assert.Null(await Add(id, from.CustomerId, "  Called the customer.\r\nNo answer.  "));
        Assert.Null(await Decide(id, from.CustomerId, approve: false, "She did not send it."));
        Assert.NotNull(await Decide(id, from.CustomerId, approve: true, "Second try"));   // decided once
        Assert.Null(await Add(id, from.CustomerId, "She called back."));

        Assert.Equal([("She called back.", false), ("She did not send it.", true), ("Called the customer.\nNo answer.", false)],
            (await Notes(id))!.Select(n => (n.Text, n.IsDecision)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("too long")]
    public async Task Without_a_good_text_there_is_no_note_and_no_decision(string? text)
    {
        if (text == "too long") text = new string('x', CaseNote.MaxLength + 1);
        var (id, from, to) = await Send(2400m);
        Assert.NotNull(await Add(id, from.CustomerId, text));
        Assert.NotNull(await Decide(id, from.CustomerId, approve: true, text));
        Assert.NotNull(await Decide(id, from.CustomerId, approve: false, text));
        Assert.Empty((await Notes(id))!);

        await using var db = fixture.NewContext();
        Assert.Equal("OnHold", await db.Transactions.Where(t => t.TransactionId == id).Select(t => t.Status).SingleAsync());
        Assert.Equal(0m, await db.Accounts.Where(a => a.AccountId == to.AccountId).Select(a => a.Balance).SingleAsync());
    }

    [Fact]
    public void A_new_line_counts_once_as_in_the_browser() =>
        Assert.NotNull(CaseNote.Clean(new string('x', CaseNote.MaxLength - 2) + "\r\ny"));

    [Fact]
    public async Task A_decision_that_fails_leaves_no_reason_behind()
    {
        var (id, from, to) = await Send(2400m);
        await using (var db = fixture.NewContext())
            await db.Accounts.Where(a => a.AccountId == to.AccountId).ExecuteUpdateAsync(s => s.SetProperty(a => a.Status, "Suspended"));
        Assert.NotNull(await Decide(id, from.CustomerId, approve: true, "Looks fine"));
        Assert.Empty((await Notes(id))!);
    }

    [Fact]
    public async Task A_transfer_that_was_never_held_has_no_case()
    {
        var (id, from, _) = await Send(10m);
        Assert.Null(await Notes(id));
        Assert.NotNull(await Add(id, from.CustomerId, "Hello"));
    }

    [Theory]
    [InlineData("89504E470D0A1A0A", @"C:\x\evil.html", "evil.png", "image/png")]
    [InlineData("FFD8FFE0", "../../photo.JPEG", "photo.jpg", "image/jpeg")]
    [InlineData("255044462D312E37", "call record.pdf", "call record.pdf", "application/pdf")]
    [InlineData("89504E470D0A1A0A", "", "file.png", "image/png")]
    [InlineData("3C68746D6C3E", "picture.png", null, null)]   // really a web page
    [InlineData("", "empty.pdf", null, null)]
    public async Task The_file_type_comes_from_its_content_never_from_its_name(string hex, string name, string? savedAs, string? type)
    {
        var (id, from, _) = await Send(2400m);
        var content = Convert.FromHexString(hex);
        var error = await Add(id, from.CustomerId, "See the file", name, content);
        var notes = (await Notes(id))!;
        if (savedAs is null)
        {
            Assert.NotNull(error);
            Assert.Empty(notes);   // no note without its file
            return;
        }
        Assert.Null(error);
        Assert.Equal(savedAs, notes.Single().FileName);
        await using var db = fixture.NewContext();
        var file = (await new CaseService(db).GetFileAsync(notes.Single().Id))!;
        Assert.Equal(type, file.ContentType);
        Assert.Equal(content, file.Content);
    }

    [Fact]
    public async Task A_file_over_5_MB_is_refused()
    {
        var (id, from, _) = await Send(2400m);
        var exact = new byte[CaseService.MaxFileBytes];
        Png.CopyTo(exact, 0);
        Assert.Null(await Add(id, from.CustomerId, "Exactly 5 MB", "a.png", exact));
        Assert.NotNull(await Add(id, from.CustomerId, "One byte more", "a.png", [.. exact, 0]));
        Assert.Single((await Notes(id))!);
    }

    [Fact]
    public void Adding_a_note_is_POST_only_and_needs_the_antiforgery_token()
    {
        var method = typeof(AdminController).GetMethod(nameof(AdminController.AddNote))!;
        Assert.NotNull(method.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
    }
}
