using System.ComponentModel.DataAnnotations;

namespace MoneyTracker.Api.Endpoints.Budgets.Contracts;

/// <summary>Request DTO for creating or updating a budget.</summary>
public class BudgetRequest
{
    [Required]
    [MaxLength(100)]
    public required string Name { get; set; }

    public decimal MonthlyAmount { get; set; }

    /// <summary>Payment categories whose spending erodes the budget.</summary>
    public List<Guid> CategoryIds { get; set; } = [];
}
