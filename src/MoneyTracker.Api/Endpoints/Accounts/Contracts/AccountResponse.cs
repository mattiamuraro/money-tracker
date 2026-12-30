namespace MoneyTracker.Api.Endpoints.Accounts.Contracts;

public class AccountResponse
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public Guid AccountTypeId { get; set; }
    public required string AccountTypeCode { get; set; }
    public decimal Balance { get; set; }
    public decimal? InvestedAmount { get; set; }
    public DateOnly BalanceDate { get; set; }
    public bool IsLiability { get; set; }
    public DateTime ModifiedAt { get; set; }
}
