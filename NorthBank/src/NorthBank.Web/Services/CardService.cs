using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;

namespace NorthBank.Web.Services;

public class CardService(NorthBankDbContext db, IAuthService auth) : ICardService
{
    private const string NoCard = "You have no card yet.";

    private IQueryable<Card> Of(int customerId) =>
        db.Cards.Where(c => db.Accounts.Any(a => a.AccountId == c.AccountId && a.CustomerId == customerId));

    public Task<CardDto?> GetAsync(int customerId) => Of(customerId)
        .Select(c => new CardDto(c.Last4, db.Users.Where(u => u.UserId == customerId).Select(u => u.FullName).Single(), c.ExpiresOn,
            c.Status == "Frozen", c.OnlinePaymentsEnabled, c.ContactlessEnabled, c.DailySpendingLimit))
        .SingleOrDefaultAsync();

    // no password here: stopping a lost card must be quick. It only makes the card safer.
    public Task<string?> FreezeAsync(int customerId) => SetStatusAsync(customerId, "Frozen", "FreezeCard");

    public async Task<string?> UnfreezeAsync(int customerId, string? currentPassword) =>
        await auth.CheckPasswordAsync(customerId, currentPassword ?? "") ?? await SetStatusAsync(customerId, "Active", "UnfreezeCard");

    private async Task<string?> SetStatusAsync(int customerId, string status, string action)
    {
        var card = await Of(customerId).SingleOrDefaultAsync();
        if (card is null) return NoCard;
        if (card.Status == status) return null;   // already so, e.g. done in another tab

        card.Status = status;
        Log(customerId, card, action, null);
        await db.SaveChangesAsync();   // the change and the log together
        return null;
    }

    public async Task<string?> SaveSettingsAsync(int customerId, CardSettingsFormDto dto)
    {
        if (dto.DailyLimit < 1 || dto.DailyLimit > Card.MaxDailyLimit || decimal.Round(dto.DailyLimit, 2) != dto.DailyLimit)
            return $"Choose a daily limit from $1 to {Card.MaxDailyLimit:C}.";
        if (await auth.CheckPasswordAsync(customerId, dto.CurrentPassword) is { } error) return error;

        var card = await Of(customerId).SingleOrDefaultAsync();
        if (card is null) return NoCard;

        var before = Describe(card);
        card.OnlinePaymentsEnabled = dto.OnlinePayments;
        card.ContactlessEnabled = dto.Contactless;
        card.DailySpendingLimit = dto.DailyLimit;
        Log(customerId, card, "ChangeCardSettings", $"Before: {before}. After: {Describe(card)}");
        await db.SaveChangesAsync();
        return null;
    }

    private static string Describe(Card c) =>
        $"online {(c.OnlinePaymentsEnabled ? "on" : "off")}, contactless {(c.ContactlessEnabled ? "on" : "off")}, {c.DailySpendingLimit:C} a day";

    private void Log(int customerId, Card card, string action, string? details) => db.AuditLogs.Add(new AuditLog
    {
        UserId = customerId, Action = action, EntityType = "Card", EntityId = card.CardId.ToString(), Details = details, CreatedAt = DateTime.UtcNow,
    });
}
