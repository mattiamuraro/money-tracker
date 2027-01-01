using MoneyTracker.BusinessLogic.Features.Amazon.ApplyAmazonReconciliation;

namespace MoneyTracker.BusinessLogic.Features.Amazon.UndoAmazonReconciliation;

/// <summary>Undoes a reconciliation with the data returned when it was applied.</summary>
public class UndoAmazonReconciliationCommand
{
    public AmazonReconciliationUndo Undo { get; set; } = new();
}
