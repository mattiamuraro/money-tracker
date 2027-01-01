using System.ComponentModel.DataAnnotations;

namespace MoneyTracker.Api.Endpoints.Accounts.Contracts;

/// <summary>
/// Request DTO for creating or updating an account.
/// For credit cards <see cref="Balance"/> is the amount owed; for investments it is the current value.
/// </summary>
public class AccountRequest
{
    [Required]
    [MaxLength(100)]
    public required string Name { get; set; }

    public Guid AccountTypeId { get; set; }

    public decimal Balance { get; set; }

    public decimal? InvestedAmount { get; set; }

    public DateOnly BalanceDate { get; set; }
}
