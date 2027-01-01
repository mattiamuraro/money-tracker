namespace MoneyTracker.Api.Endpoints.Accounts.Contracts;

public class AccountTypeResponse
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public required string Code { get; set; }
    public bool IsLiability { get; set; }
    public bool AllowsNegativeBalance { get; set; }
    public bool IsInvestment { get; set; }
}
