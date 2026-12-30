using Xunit;
using MoneyTracker.Api.Endpoints.Accounts.Contracts;
using MoneyTracker.BusinessLogic.Common.Exceptions;

namespace MoneyTracker.Api.Tests.Endpoints.Accounts.Contracts;

public class BalanceProjectionQueryTests
{
    private static readonly DateOnly Today = new(2026, 12, 30);

    [Fact]
    public void GetEndDate_WithMonth_ReturnsLastDayOfMonth()
    {
        Assert.Equal(new DateOnly(2027, 2, 28), new BalanceProjectionQuery { Month = "2027-02" }.GetEndDate(Today));
    }

    [Fact]
    public void GetEndDate_WithDate_TakesPrecedenceOverMonth()
    {
        var query = new BalanceProjectionQuery { Month = "2027-02", Date = "2027-12-31" };

        Assert.Equal(new DateOnly(2027, 12, 31), query.GetEndDate(Today));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(null, "31/12/2027")]
    [InlineData(null, "2040-01-01")]
    [InlineData("2027-13", null)]
    public void GetEndDate_InvalidInput_Throws(string? month, string? date)
    {
        var query = new BalanceProjectionQuery { Month = month, Date = date };

        Assert.Throws<BadRequestException>(() => query.GetEndDate(Today));
    }
}
