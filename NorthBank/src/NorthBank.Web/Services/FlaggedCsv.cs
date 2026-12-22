using System.Globalization;
using System.Text;
using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

public static class FlaggedCsv
{
    public static string Build(IEnumerable<HeldTransferDto> rows)
    {
        var csv = new StringBuilder("Id,Time (UTC),Sender,Recipient,Amount,Score,Level,Reasons,Status\r\n");
        foreach (var t in rows)
            csv.Append(CultureInfo.InvariantCulture, $"{t.TransactionId},{t.CreatedAt:yyyy-MM-dd HH:mm},{Text(t.SenderName)},{Text(t.Recipient)},")
                .Append(CultureInfo.InvariantCulture, $"{t.Amount:0.00},{t.Score:0.00},{Text(t.Level)},{Text(t.Reasons)},{Text(t.Status)}\r\n");
        return csv.ToString();
    }

    // customers type the names: a cell that starts with = + - @ would run as a formula in Excel, so ' makes it plain text
    private static string Text(string value) =>
        "\"" + (value.Length > 0 && "=+-@\t\r".Contains(value[0]) ? "'" : "") + value.Replace("\"", "\"\"") + "\"";
}
