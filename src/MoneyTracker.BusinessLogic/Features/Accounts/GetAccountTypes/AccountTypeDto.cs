namespace MoneyTracker.BusinessLogic.Features.Accounts.GetAccountTypes;

public class AccountTypeDto
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public required string Code { get; set; }
    public bool IsLiability { get; set; }
    public bool AllowsNegativeBalance { get; set; }
    public bool IsInvestment { get; set; }
}
