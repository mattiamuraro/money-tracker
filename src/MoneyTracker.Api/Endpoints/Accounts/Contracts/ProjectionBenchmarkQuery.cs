namespace MoneyTracker.Api.Endpoints.Accounts.Contracts;

/// <summary><see cref="Investments"/> picks how the investments are valued in the target (<c>market</c>, the default, or <c>invested</c>).</summary>
public class ProjectionBenchmarkQuery
{
    public string? Investments { get; set; }

    public bool UsesInvestedAmount() => InvestmentValuationQuery.UsesInvestedAmount(Investments);
}
