using MoneyTracker.BusinessLogic.Common.Exceptions;

namespace MoneyTracker.Api.Endpoints.Accounts.Contracts;

/// <summary>How the investments are valued in projections and targets: <c>market</c> (default) or <c>invested</c>.</summary>
public static class InvestmentValuationQuery
{
    public const string MarketValuation = "market";
    public const string InvestedValuation = "invested";

    private const string ValidationMessage = "Investments must be 'market' or 'invested'.";

    /// <summary>True for <c>invested</c>, false for <c>market</c> or nothing; anything else is a bad request.</summary>
    public static bool UsesInvestedAmount(string? investments)
    {
        if (string.IsNullOrWhiteSpace(investments) || string.Equals(investments, MarketValuation, StringComparison.OrdinalIgnoreCase))
            return false;
        if (string.Equals(investments, InvestedValuation, StringComparison.OrdinalIgnoreCase))
            return true;
        throw new BadRequestException(ValidationMessage);
    }
}
