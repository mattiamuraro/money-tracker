namespace MoneyTracker.BusinessLogic.Features.Amazon.ImportAmazonCharges;

public class ImportAmazonChargesResult
{
    /// <summary>Charges seen for the first time.</summary>
    public int Imported { get; set; }

    /// <summary>Charges already imported by a previous export, left untouched.</summary>
    public int AlreadyPresent { get; set; }

    /// <summary>Refunds in the export, not imported.</summary>
    public int RefundsSkipped { get; set; }

    /// <summary>Charges still to reconcile after the import.</summary>
    public int Pending { get; set; }
}
