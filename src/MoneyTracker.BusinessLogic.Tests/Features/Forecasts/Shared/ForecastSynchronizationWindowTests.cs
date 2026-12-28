using Microsoft.Extensions.Time.Testing;

namespace MoneyTracker.BusinessLogic.Tests.Features.Forecasts.Shared;

public class ForecastSynchronizationWindowTests
{
    [Fact]
    public void GetWindow_ShouldReturnFirstDayOfCurrentMonth_AndThreeMonthRange()
    {
        var type = typeof(MoneyTracker.BusinessLogic.Common.Extensions.BusinessLogicServiceCollectionExtensions)
            .Assembly
            .GetType("MoneyTracker.BusinessLogic.Features.Forecasts.Shared.ForecastSynchronizationWindow");
        Assert.NotNull(type);

        var method = type!.GetMethod("GetWindow", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        Assert.NotNull(method);

        var timeProvider = new FakeTimeProvider(new DateTimeOffset(2026, 2, 15, 10, 0, 0, TimeSpan.Zero));

        var tuple = method!.Invoke(null, [timeProvider])!;
        var startDate = (DateOnly)tuple.GetType().GetField("Item1")!.GetValue(tuple)!;
        var endDate = (DateOnly)tuple.GetType().GetField("Item2")!.GetValue(tuple)!;

        Assert.Equal(new DateOnly(2026, 2, 1), startDate);
        Assert.Equal(new DateOnly(2026, 4, 30), endDate);
    }

    [Fact]
    public void GetWindow_ShouldUseTheProviderTimeZone_ToDetermineToday()
    {
        var method = typeof(MoneyTracker.BusinessLogic.Common.Extensions.BusinessLogicServiceCollectionExtensions)
            .Assembly
            .GetType("MoneyTracker.BusinessLogic.Features.Forecasts.Shared.ForecastSynchronizationWindow")!
            .GetMethod("GetWindow", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;

        // 31 Jan 23:30 UTC is already 1 Feb in Rome (UTC+1).
        var timeProvider = new FakeTimeProvider(new DateTimeOffset(2026, 1, 31, 23, 30, 0, TimeSpan.Zero));
        timeProvider.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("UTC+1", TimeSpan.FromHours(1), "UTC+1", "UTC+1"));

        var tuple = method.Invoke(null, [timeProvider])!;
        var startDate = (DateOnly)tuple.GetType().GetField("Item1")!.GetValue(tuple)!;

        Assert.Equal(new DateOnly(2026, 2, 1), startDate);
    }
}
