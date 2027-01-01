using MoneyTracker.Data.Base;
using System.ComponentModel.DataAnnotations;

namespace MoneyTracker.Data;

/// <summary>
/// Monthly spending envelope ("Food", "Casa e varie"...) shared by a group of payment categories.
/// Payments and forecast expenses in those categories erode it; in the cash projection whatever is
/// left of the budget each month counts as an expected expense.
/// </summary>
public class Budget : SoftDeleteEntity
{
    [MaxLength(100)]
    public required string Name { get; set; }

    public decimal MonthlyAmount { get; set; }

    public ICollection<BudgetCategory> Categories { get; set; } = new List<BudgetCategory>();
}
