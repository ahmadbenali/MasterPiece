using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;

namespace NorthBank.Web.Services;

public class ContactService(NorthBankDbContext db) : IContactService
{
    public async Task SendAsync(ContactFormDto dto)
    {
        if (!string.IsNullOrEmpty(dto.Code)) return;   // a bot: save nothing, and do not tell it

        db.ContactMessages.Add(new ContactMessage
        {
            Name = dto.Name.Trim(), Email = dto.Email.Trim(), Subject = dto.Subject.Trim(), Text = dto.Message.Trim(), CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
    }

    // shortcut: loads every new message, add paging when hundreds can wait at the same time
    public async Task<ContactInboxDto> GetAsync() => new(
        await Rows(db.ContactMessages.Where(m => m.HandledAt == null).OrderBy(m => m.CreatedAt).ThenBy(m => m.ContactMessageId)).ToListAsync(),
        await Rows(db.ContactMessages.Where(m => m.HandledAt != null).OrderByDescending(m => m.HandledAt).ThenByDescending(m => m.ContactMessageId).Take(50)).ToListAsync());

    public async Task<string?> MarkHandledAsync(long id, int staffUserId, string staffRole)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        // one UPDATE with the check inside: when two people press the button, only the first one changes the row
        var changed = await db.ContactMessages.Where(m => m.ContactMessageId == id && m.HandledAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.HandledAt, DateTime.UtcNow).SetProperty(m => m.HandledByUserId, staffUserId));
        if (changed == 0) return "This message was already handled.";

        db.AuditLogs.Add(new AuditLog
        {
            UserId = staffUserId, Action = "HandleMessage", EntityType = "ContactMessage", EntityId = id.ToString(),
            Details = $"Role: {staffRole}", CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return null;
    }

    private IQueryable<ContactMessageDto> Rows(IQueryable<ContactMessage> messages) =>
        messages.Select(m => new ContactMessageDto(m.ContactMessageId, m.Name, m.Email, m.Subject, m.Text, m.CreatedAt, m.HandledAt,
            db.Users.Where(u => u.UserId == m.HandledByUserId).Select(u => u.FullName).FirstOrDefault()));
}
