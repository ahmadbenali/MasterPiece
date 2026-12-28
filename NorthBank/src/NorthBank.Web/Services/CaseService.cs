using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;

namespace NorthBank.Web.Services;

public class CaseService(NorthBankDbContext db) : ICaseService
{
    public async Task<CasesDto> GetAsync()
    {
        // same order as Previous and Next on the case pages: highest score first, then the oldest
        var open = await (from alert in db.FraudAlerts
                          join t in db.Transactions on alert.TransactionId equals t.TransactionId
                          where t.Status == "OnHold"
                          join a in db.Accounts on t.AccountId equals a.AccountId
                          join customer in db.Users on a.CustomerId equals customer.UserId
                          join c in db.CustomerConfirmations on t.TransactionId equals c.TransactionId into answers
                          from c in answers.DefaultIfEmpty()
                          join s in db.Users on alert.AssignedTo equals s.UserId into staff
                          from s in staff.DefaultIfEmpty()
                          orderby alert.CombinedRiskScore descending, t.CreatedAt, t.TransactionId
                          select new OpenCaseDto(alert.AlertId, t.TransactionId, customer.FullName, t.Amount, t.CounterpartyName ?? "",
                              alert.CombinedRiskScore, alert.FlaggedAt, c == null ? null : c.Response,
                              alert.AssignedTo, s == null ? null : s.FullName)).ToListAsync();

        var decisions = db.AuditLogs.Where(l => l.EntityType == "Transaction"
            && (l.Action == "ApproveTransfer" || l.Action == "RejectTransfer"));
        var closed = await (from l in decisions
                            join t in db.Transactions on l.EntityId equals t.TransactionId.ToString()
                            join alert in db.FraudAlerts on t.TransactionId equals alert.TransactionId
                            join a in db.Accounts on t.AccountId equals a.AccountId
                            join customer in db.Users on a.CustomerId equals customer.UserId
                            join s in db.Users on l.UserId equals s.UserId
                            orderby l.AuditId descending
                            select new ClosedCaseDto(alert.AlertId, t.TransactionId, customer.FullName, t.Amount, t.Status, s.FullName, l.CreatedAt))
            .Take(20).ToListAsync();

        var today = DateTime.UtcNow.Date;
        return new CasesDto(open, closed, await decisions.CountAsync(l => l.CreatedAt >= today),
            await db.FraudRules.AsNoTracking().SingleAsync());
    }

    public async Task<string?> TakeAsync(long caseId, int staffUserId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();   // the change and its log row, together
        // one SQL statement, so two people who click at the same moment cannot both get the case
        var taken = await db.FraudAlerts.Where(a => a.AlertId == caseId && a.Status == "Pending" && a.AssignedTo == null)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.AssignedTo, staffUserId));
        if (taken == 0) return "This case is closed, or somebody already took it.";

        Log("TakeCase", await TransferOfAsync(caseId), staffUserId);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return null;
    }

    public async Task<string?> ReleaseAsync(long caseId, int staffUserId, bool isManager)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();   // the change and its log row, together
        var owner = await db.FraudAlerts.Where(a => a.AlertId == caseId).Select(a => a.AssignedTo).SingleOrDefaultAsync();
        var released = await db.FraudAlerts
            .Where(a => a.AlertId == caseId && a.Status == "Pending" && a.AssignedTo != null && (isManager || a.AssignedTo == staffUserId)
                && a.AssignedTo == owner)   // nobody moved it since the line above, so the log names the right person
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.AssignedTo, (int?)null));
        if (released == 0) return "This case is closed, or it is not yours to release.";

        Log("ReleaseCase", await TransferOfAsync(caseId), staffUserId, owner == staffUserId ? null : $"From {await NameOfAsync(owner!.Value)}");
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return null;
    }

    public async Task<string?> AssignAsync(long caseId, int agentId, int managerId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();   // the new owner, the messages and the log row, together
        var oldOwner = await db.FraudAlerts.Where(a => a.AlertId == caseId).Select(a => a.AssignedTo).SingleOrDefaultAsync();
        var assigned = await db.FraudAlerts
            .Where(a => a.AlertId == caseId && a.Status == "Pending" && a.AssignedTo != agentId
                && a.AssignedTo == oldOwner   // nobody took or moved it since the line above, so the message goes to the right person
                && db.Users.Any(u => u.UserId == agentId && u.Role == "Admin" && u.Status == "Active"))
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.AssignedTo, agentId));
        if (assigned == 0) return "Nothing changed: the case is closed, the agent already has it, the agent is not active, or somebody else just changed it.";

        var transfer = await (from a in db.FraudAlerts
                              where a.AlertId == caseId
                              join t in db.Transactions on a.TransactionId equals t.TransactionId
                              select new { t.TransactionId, t.Amount }).SingleAsync();
        var link = $"/admin/investigation/{transfer.TransactionId}";
        db.Notifications.Add(Notification.For(agentId, $"A manager gave you case #{caseId}, a held transfer of {transfer.Amount:C}.", link));
        var agent = await NameOfAsync(agentId);
        if (oldOwner is int previous && previous != managerId)   // a manager who gives away their own case needs no message
            db.Notifications.Add(Notification.For(previous, $"A manager moved your case #{caseId}, a held transfer of {transfer.Amount:C}, to {agent}.", link));
        Log("AssignCase", transfer.TransactionId, managerId, oldOwner is int from ? $"From {await NameOfAsync(from)} to {agent}" : $"To {agent}");
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return null;
    }

    private Task<string> NameOfAsync(int userId) => db.Users.Where(u => u.UserId == userId).Select(u => u.FullName).SingleAsync();

    private Task<long> TransferOfAsync(long caseId) => db.FraudAlerts.Where(a => a.AlertId == caseId).Select(a => a.TransactionId).SingleAsync();

    // the log points to the transfer, like Approve and Reject, so Audit log and Reports open the case from it
    private void Log(string action, long transactionId, int staffUserId, string? details = null) => db.AuditLogs.Add(new AuditLog
    {
        UserId = staffUserId, Action = action, EntityType = "Transaction", EntityId = transactionId.ToString(), Details = details, CreatedAt = DateTime.UtcNow,
    });

    public const int MaxFileBytes = 5 * 1024 * 1024;
    public const string BadFile = "Choose a PNG, JPG or PDF file of up to 5 MB.";

    private Task<long?> CaseOfAsync(long transactionId) =>
        db.FraudAlerts.Where(a => a.TransactionId == transactionId).Select(a => (long?)a.AlertId).SingleOrDefaultAsync();

    public async Task<List<CaseNoteDto>?> GetNotesAsync(long transactionId)
    {
        if (await CaseOfAsync(transactionId) is not long caseId) return null;
        return await (from n in db.CaseNotes
                      where n.AlertId == caseId
                      join u in db.Users on n.UserId equals u.UserId
                      orderby n.CaseNoteId descending
                      select new CaseNoteDto(n.CaseNoteId, n.CreatedAt, u.FullName, n.Text, n.IsDecision,
                          n.File == null ? null : n.File.FileName)).ToListAsync();
    }

    public async Task<string?> AddNoteAsync(long transactionId, int staffUserId, string? text, string? fileName = null, byte[]? file = null)
    {
        if (CaseNote.Clean(text) is not string note) return "Write a note of up to 1,000 characters.";
        CaseFile? saved = null;
        if (file is not null)
        {
            if (file.Length > MaxFileBytes || TypeOf(file) is not var (contentType, extension)) return BadFile;
            saved = new CaseFile { FileName = SafeName(fileName, extension), ContentType = contentType, Content = file };
        }
        if (await CaseOfAsync(transactionId) is not long caseId) return "This transfer was never on hold, so it has no case.";

        db.CaseNotes.Add(new CaseNote { AlertId = caseId, UserId = staffUserId, Text = note, CreatedAt = DateTime.UtcNow, File = saved });
        Log("AddCaseNote", transactionId, staffUserId, saved is null ? null : $"With file {saved.FileName}");   // the text stays in the case only
        await db.SaveChangesAsync();   // the note, its file and the log row together
        return null;
    }

    public Task<CaseFileDto?> GetFileAsync(long noteId) =>
        db.CaseFiles.Where(f => f.CaseNoteId == noteId)
            .Select(f => new CaseFileDto(f.FileName, f.ContentType, f.Content)).SingleOrDefaultAsync();

    // look at the first bytes: the file name and type come from the browser and can lie
    private static (string ContentType, string Extension)? TypeOf(ReadOnlySpan<byte> file) =>
        file.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]) ? ("image/png", ".png")
        : file.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]) ? ("image/jpeg", ".jpg")
        : file.StartsWith("%PDF-"u8) ? ("application/pdf", ".pdf")
        : null;

    // only the last part of the path, with the ending that matches the real type: "C:\x\evil.html" becomes "evil.png"
    private static string SafeName(string? fileName, string extension)
    {
        var name = Path.GetFileNameWithoutExtension((fileName ?? "").Split('/', '\\')[^1]);
        name = new string(name.Where(c => !char.IsControl(c)).Take(100).ToArray()).Trim();
        return (name.Length == 0 ? "file" : name) + extension;
    }
}
