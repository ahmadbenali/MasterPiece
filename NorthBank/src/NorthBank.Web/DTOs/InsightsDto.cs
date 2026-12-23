namespace NorthBank.Web.DTOs;

// the Spending insights page. Months has 6 items, oldest first; the last one is this month.
public record InsightsDto(decimal MoneyIn, decimal MoneyOut, List<MonthSpendingDto> Months, List<CategorySpendingDto> Categories)
{
    public decimal Saved => MoneyIn - MoneyOut;

    // percent; null = no money came in, so there is nothing to divide by
    public decimal? SavingsRate => MoneyIn > 0 ? Saved / MoneyIn * 100 : null;
}

public record MonthSpendingDto(DateTime Month, decimal Amount);

public record CategorySpendingDto(string? Name, decimal Amount);   // Name null = not sorted
