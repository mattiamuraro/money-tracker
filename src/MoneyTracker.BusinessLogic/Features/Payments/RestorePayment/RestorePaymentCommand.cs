namespace MoneyTracker.BusinessLogic.Features.Payments.RestorePayment;

/// <summary>
/// Restores a soft-deleted payment (undo of a delete).
/// </summary>
public class RestorePaymentCommand
{
    public Guid PaymentId { get; set; }

    public RestorePaymentCommand(Guid paymentId)
    {
        PaymentId = paymentId;
    }
}
