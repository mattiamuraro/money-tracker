using System.Globalization;
using MoneyTracker.Api.ExtensionMethods;
using MoneyTracker.BusinessLogic.Common.Exceptions;

namespace MoneyTracker.Api.Endpoints.Accounts.Contracts;

/// <summary>
/// Projection end: either <see cref="Date"/> (yyyy-MM-dd, any horizon) or <see cref="Month"/> (yyyy-MM, its last day);
/// <see cref="Investments"/> picks how the investments are valued (<c>market</c>, the default, or <c>invested</c>).
/// </summary>
public class BalanceProjectionQuery
{
    private const string MonthValidationMessage = "Month is required and must use yyyy-MM format.";
    private const string DateValidationMessage = "Date must use yyyy-MM-dd format and be within 10 years.";
    private const int MaxHorizonYears = 10;

    public string? Month { get; set; }
    public string? Date { get; set; }
    public string? Investments { get; set; }

    public bool UsesInvestedAmount() => InvestmentValuationQuery.UsesInvestedAmount(Investments);

    public (int Year, int Month) GetRequiredYearMonth()
        => Month.GetRequiredYearMonth(MonthValidationMessage);

    public DateOnly GetEndDate(DateOnly today)
    {
        if (string.IsNullOrWhiteSpace(Date))
        {
            var (year, month) = GetRequiredYearMonth();
            return new DateOnly(year, month, 1).AddMonths(1).AddDays(-1);
        }

        if (!DateOnly.TryParseExact(Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            || date > today.AddYears(MaxHorizonYears)
            || date < today.AddYears(-MaxHorizonYears))
            throw new BadRequestException(DateValidationMessage);

        return date;
    }
}
