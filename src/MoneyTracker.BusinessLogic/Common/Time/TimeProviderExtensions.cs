namespace MoneyTracker.BusinessLogic.Common.Time;

/// <summary>
/// Helpers to derive calendar dates from an injected <see cref="TimeProvider"/>,
/// so business rules based on "today" are consistent and testable.
/// </summary>
public static class TimeProviderExtensions
{
    /// <summary>
    /// Returns today's date in the time zone configured on the provider (<see cref="TimeProvider.LocalTimeZone"/>).
    /// </summary>
    public static DateOnly GetLocalToday(this TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        return DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);
    }
}
