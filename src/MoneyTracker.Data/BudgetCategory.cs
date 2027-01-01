namespace MoneyTracker.Data;

/// <summary>Payment category whose spending erodes a budget. A category belongs to at most one active budget.</summary>
public class BudgetCategory
{
    public Guid BudgetId { get; set; }
    public Guid PaymentCategoryId { get; set; }

    public Budget Budget { get; set; } = null!;
    public PaymentCategory PaymentCategory { get; set; } = null!;
}
