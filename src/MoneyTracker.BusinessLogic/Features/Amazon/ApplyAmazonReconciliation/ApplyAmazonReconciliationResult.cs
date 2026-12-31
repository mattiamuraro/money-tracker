namespace MoneyTracker.BusinessLogic.Features.Amazon.ApplyAmazonReconciliation;

public class ApplyAmazonReconciliationResult
{
    /// <summary>Payments now explained by an Amazon charge.</summary>
    public int Linked { get; set; }

    /// <summary>Payments whose category changed.</summary>
    public int CategoriesChanged { get; set; }

    public int Ignored { get; set; }

    public AmazonReconciliationUndo Undo { get; set; } = new();
}
