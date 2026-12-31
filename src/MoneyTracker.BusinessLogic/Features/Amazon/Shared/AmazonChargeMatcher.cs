namespace MoneyTracker.BusinessLogic.Features.Amazon.Shared;

/// <summary>Amazon charge to match: id, charge date and amount.</summary>
public sealed record MatchableCharge(Guid Id, DateOnly Date, decimal Amount);

/// <summary>Card payment to match: id, date on the statement and amount.</summary>
public sealed record MatchablePayment(Guid Id, DateOnly Date, decimal Amount);

/// <summary>
/// Proposed pairing. <see cref="IsUncertain"/> when the charge or the payment had more than one
/// candidate, so the user should take a look.
/// </summary>
public sealed record ChargeMatch(Guid ChargeId, Guid PaymentId, bool IsUncertain);

/// <summary>
/// Pairs Amazon charges with the card payments recorded from the statement. A pair needs the same
/// amount to the cent and a payment date from <see cref="DaysBefore"/> days before to
/// <see cref="DaysAfter"/> days after the charge (the bank usually books it a few days later).
/// Closest dates win, a later booking beats an earlier one at the same distance; every charge and
/// every payment is used at most once.
/// </summary>
public static class AmazonChargeMatcher
{
    public const int DaysBefore = 3;
    public const int DaysAfter = 7;

    public static bool IsCandidate(MatchableCharge charge, MatchablePayment payment)
    {
        if (charge.Amount != payment.Amount)
            return false;

        var days = payment.Date.DayNumber - charge.Date.DayNumber;
        return days >= -DaysBefore && days <= DaysAfter;
    }

    public static List<ChargeMatch> Match(
        IReadOnlyCollection<MatchableCharge> charges,
        IReadOnlyCollection<MatchablePayment> payments)
    {
        var candidates = (
            from charge in charges
            from payment in payments
            where IsCandidate(charge, payment)
            let days = payment.Date.DayNumber - charge.Date.DayNumber
            select new { Charge = charge, Payment = payment, Cost = days >= 0 ? days * 2 : -days * 2 + 1 })
            .ToList();

        var chargeCandidates = candidates.GroupBy(c => c.Charge.Id).ToDictionary(g => g.Key, g => g.Count());
        var paymentCandidates = candidates.GroupBy(c => c.Payment.Id).ToDictionary(g => g.Key, g => g.Count());

        var usedCharges = new HashSet<Guid>();
        var usedPayments = new HashSet<Guid>();
        var result = new List<ChargeMatch>();

        foreach (var candidate in candidates
            .OrderBy(c => c.Cost)
            .ThenBy(c => c.Charge.Date)
            .ThenBy(c => c.Charge.Id)
            .ThenBy(c => c.Payment.Id))
        {
            if (usedCharges.Contains(candidate.Charge.Id) || usedPayments.Contains(candidate.Payment.Id))
                continue;

            usedCharges.Add(candidate.Charge.Id);
            usedPayments.Add(candidate.Payment.Id);
            var uncertain = chargeCandidates[candidate.Charge.Id] > 1 || paymentCandidates[candidate.Payment.Id] > 1;
            result.Add(new ChargeMatch(candidate.Charge.Id, candidate.Payment.Id, uncertain));
        }

        return result;
    }
}
