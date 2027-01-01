using MoneyTracker.BusinessLogic.Features.Amazon.Shared;

namespace MoneyTracker.BusinessLogic.Tests.Features.Amazon;

public class AmazonChargeMatcherTests
{
    private static readonly DateOnly Day = new(2026, 12, 10);

    private static MatchableCharge Charge(decimal amount, int dayOffset = 0) => new(Guid.CreateVersion7(), Day.AddDays(dayOffset), amount);
    private static MatchablePayment Payment(decimal amount, int dayOffset = 0) => new(Guid.CreateVersion7(), Day.AddDays(dayOffset), amount);

    [Fact]
    public void SameAmountWithinWindow_IsMatchedWithCertainty()
    {
        var charge = Charge(23.40m);
        var payment = Payment(23.40m, 2);

        var match = Assert.Single(AmazonChargeMatcher.Match([charge], [payment]));

        Assert.Equal(charge.Id, match.ChargeId);
        Assert.Equal(payment.Id, match.PaymentId);
        Assert.False(match.IsUncertain);
    }

    [Theory]
    [InlineData(-4)]
    [InlineData(8)]
    public void PaymentOutsideWindow_IsNotMatched(int dayOffset)
    {
        Assert.Empty(AmazonChargeMatcher.Match([Charge(10m)], [Payment(10m, dayOffset)]));
    }

    [Theory]
    [InlineData(-3)]
    [InlineData(7)]
    public void PaymentAtWindowEdge_IsMatched(int dayOffset)
    {
        Assert.Single(AmazonChargeMatcher.Match([Charge(10m)], [Payment(10m, dayOffset)]));
    }

    [Fact]
    public void DifferentAmount_IsNotMatched()
    {
        Assert.Empty(AmazonChargeMatcher.Match([Charge(10m)], [Payment(10.01m)]));
    }

    [Fact]
    public void ClosestDateWins_AndEachSideIsUsedOnce()
    {
        var early = Charge(15m, 0);
        var late = Charge(15m, 4);
        var paymentForLate = Payment(15m, 5);
        var paymentForEarly = Payment(15m, 1);

        var matches = AmazonChargeMatcher.Match([early, late], [paymentForLate, paymentForEarly]);

        Assert.Equal(2, matches.Count);
        Assert.Contains(matches, m => m.ChargeId == early.Id && m.PaymentId == paymentForEarly.Id && m.IsUncertain);
        Assert.Contains(matches, m => m.ChargeId == late.Id && m.PaymentId == paymentForLate.Id && m.IsUncertain);
    }

    [Fact]
    public void LaterBookingBeatsEarlierOneAtSameDistance()
    {
        var charge = Charge(9.99m);
        var before = Payment(9.99m, -1);
        var after = Payment(9.99m, 1);

        var match = Assert.Single(AmazonChargeMatcher.Match([charge], [before, after]));

        Assert.Equal(after.Id, match.PaymentId);
        Assert.True(match.IsUncertain);
    }

    [Fact]
    public void UnmatchedOnBothSides_AreLeftOut()
    {
        var charge = Charge(50m);
        var otherCharge = Charge(12m);
        var payment = Payment(50m, 1);
        var otherPayment = Payment(70m);

        var match = Assert.Single(AmazonChargeMatcher.Match([charge, otherCharge], [payment, otherPayment]));

        Assert.Equal(charge.Id, match.ChargeId);
    }
}
