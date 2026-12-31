namespace MoneyTracker.BusinessLogic.Features.Accounts.DeleteProjectionBenchmark;

public class DeleteProjectionBenchmarkCommand(int year)
{
    public int Year { get; } = year;
}
