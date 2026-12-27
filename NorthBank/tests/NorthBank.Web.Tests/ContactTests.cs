using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

// the contact form on the homepage and the staff inbox
public class ContactTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    private static ContactFormDto Form(string subject = "ATM in Irbid") => new()
    {
        Name = "Sara K.", Email = "sara@test.local", Subject = subject, Message = "Is there an ATM in Irbid?",
    };

    private async Task<T> Service<T>(Func<ContactService, Task<T>> work)
    {
        await using var db = fixture.NewContext();
        return await work(new ContactService(db));
    }

    private Task Send(ContactFormDto dto) => Service(async s => { await s.SendAsync(dto); return true; });

    private async Task<ContactMessageDto> SendNew()
    {
        var subject = Guid.NewGuid().ToString();
        await Send(Form(subject));
        return (await Service(s => s.GetAsync())).New.Single(m => m.Subject == subject);
    }

    private async Task<int> StaffId()
    {
        await using var db = fixture.NewContext();
        var user = new User { Email = $"{Guid.NewGuid():N}@test.local", PasswordHash = "x", FullName = "Omar Agent", Role = "Admin", CreatedAt = DateTime.UtcNow };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user.UserId;
    }

    private static List<string?> Errors(ContactFormDto dto)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(dto, new ValidationContext(dto), results, validateAllProperties: true);
        return results.Select(r => r.ErrorMessage).ToList();
    }

    [Fact]
    public async Task A_message_is_saved_without_extra_spaces_and_is_new()
    {
        var subject = Guid.NewGuid().ToString();
        var dto = Form($"  {subject} ");
        dto.Name = " Sara K. ";
        await Send(dto);

        var saved = (await Service(s => s.GetAsync())).New.Single(m => m.Subject == subject);
        Assert.Equal(("Sara K.", "sara@test.local", "Is there an ATM in Irbid?"), (saved.Name, saved.Email, saved.Text));
        Assert.Null(saved.HandledAt);
    }

    [Fact]
    public async Task A_bot_that_fills_the_hidden_field_saves_nothing()
    {
        var dto = Form(Guid.NewGuid().ToString());
        dto.Code = "buy now";
        await Send(dto);
        await using var db = fixture.NewContext();
        Assert.False(await db.ContactMessages.AnyAsync(m => m.Subject == dto.Subject));
    }

    [Fact]
    public void Empty_and_wrong_fields_are_refused()
    {
        Assert.Empty(Errors(Form()));
        Assert.Equal(4, Errors(new ContactFormDto()).Count);
        Assert.Equal(["Write a message."], Errors(new ContactFormDto { Name = "A", Email = "a@b.c", Subject = "S", Message = " \r\n " }));
        Assert.Equal(["Enter a valid email."], Errors(new ContactFormDto { Name = "A", Email = "nobody", Subject = "S", Message = "M" }));
    }

    [Fact]
    public void A_new_line_counts_as_one_character()
    {
        var dto = Form();
        dto.Message = string.Concat(Enumerable.Repeat("a\r\n", 500));   // 1,000 characters in the browser, 1,500 on the way to the server
        Assert.Empty(Errors(dto));
        dto.Message += "a";
        Assert.Equal(["Message is too long."], Errors(dto));
    }

    [Fact]
    public async Task Only_the_first_of_two_people_handles_a_message()
    {
        var (first, second) = (await StaffId(), await StaffId());
        var id = (await SendNew()).Id;

        var answers = await Task.WhenAll(
            Service(s => s.MarkHandledAsync(id, first, "Admin")),
            Service(s => s.MarkHandledAsync(id, second, "Manager")));

        Assert.Single(answers, a => a is null);
        Assert.Single(answers, "This message was already handled.");
        var inbox = await Service(s => s.GetAsync());
        Assert.DoesNotContain(inbox.New, m => m.Id == id);
        Assert.Equal("Omar Agent", inbox.Handled.Single(m => m.Id == id).HandledBy);
        await using var db = fixture.NewContext();
        Assert.Equal(1, await db.AuditLogs.CountAsync(a => a.Action == "HandleMessage" && a.EntityId == id.ToString()));
    }

    [Fact]
    public async Task The_menu_number_is_the_number_of_new_messages()
    {
        await SendNew();
        await Service(async s => await s.MarkHandledAsync((await SendNew()).Id, await StaffId(), "Admin"));
        await using var db = fixture.NewContext();
        Assert.Equal((await new ContactService(db).GetAsync()).New.Count, (await new FraudReviewService(db).GetMenuCountsAsync()).Messages);
    }

    [Fact]
    public void The_reply_link_cannot_get_extra_fields()
    {
        var link = new ContactMessageDto(1, "A", "a?bcc=x&y@test.local", "Hi & bye?", "", default, null, null).ReplyLink;
        Assert.Equal("mailto:a%3Fbcc%3Dx%26y@test.local?subject=Re%3A%20Hi%20%26%20bye%3F", link);
    }
}
