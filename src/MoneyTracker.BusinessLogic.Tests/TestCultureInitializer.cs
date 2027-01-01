using System.Globalization;
using System.Runtime.CompilerServices;

namespace MoneyTracker.BusinessLogic.Tests;

/// <summary>
/// User-facing messages follow the UI culture: tests run in English regardless of the machine language.
/// </summary>
internal static class TestCultureInitializer
{
#pragma warning disable CA2255 // ModuleInitializer is intended here: it must run before any test.
    [ModuleInitializer]
#pragma warning restore CA2255
    internal static void Initialize()
    {
        var english = new CultureInfo("en-US");
        CultureInfo.DefaultThreadCurrentUICulture = english;
        CultureInfo.CurrentUICulture = english;
    }
}
