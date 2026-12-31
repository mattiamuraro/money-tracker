namespace MoneyTracker.BusinessLogic.Features.Accounts.SaveProjectionBenchmark;

/// <param name="useInvestedAmount">Count the investments at the invested capital instead of their current market value.</param>
public class SaveProjectionBenchmarkCommand(bool useInvestedAmount = false)
{
    public bool UseInvestedAmount { get; } = useInvestedAmount;
}
