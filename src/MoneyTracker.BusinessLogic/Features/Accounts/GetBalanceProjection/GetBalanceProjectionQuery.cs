namespace MoneyTracker.BusinessLogic.Features.Accounts.GetBalanceProjection;

/// <summary>Projected balance at the end of <see cref="EndDate"/> (a month end or any horizon).</summary>
/// <param name="useInvestedAmount">Count the investments at the invested capital instead of their current market value.</param>
public class GetBalanceProjectionQuery(DateOnly endDate, bool useInvestedAmount = false)
{
    public DateOnly EndDate { get; } = endDate;
    public bool UseInvestedAmount { get; } = useInvestedAmount;

    public static GetBalanceProjectionQuery ForMonth(int year, int month) =>
        new(new DateOnly(year, month, 1).AddMonths(1).AddDays(-1));
}
