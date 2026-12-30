namespace MoneyTracker.BusinessLogic.Features.Accounts.GetBalanceProjection;

/// <summary>Projected liquid balance at the end of <see cref="EndDate"/> (a month end or any horizon).</summary>
public class GetBalanceProjectionQuery(DateOnly endDate)
{
    public DateOnly EndDate { get; } = endDate;

    public static GetBalanceProjectionQuery ForMonth(int year, int month) =>
        new(new DateOnly(year, month, 1).AddMonths(1).AddDays(-1));
}
