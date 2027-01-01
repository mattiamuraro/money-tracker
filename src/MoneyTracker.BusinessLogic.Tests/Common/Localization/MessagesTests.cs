using System.Collections;
using System.Globalization;
using System.Resources;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Common.Localization;

namespace MoneyTracker.BusinessLogic.Tests.Common.Localization;

public class MessagesTests
{
    private static readonly CultureInfo Italian = new("it-IT");

    [Fact]
    public void Format_Should_ReturnEnglish_ForInvariantCulture_AndItalian_ForItalian()
    {
        Assert.Equal("Category with code 'FOOD' already exists.",
            Messages.Format(CultureInfo.InvariantCulture, "CategoryCodeAlreadyExists", "FOOD"));
        Assert.Equal("Esiste già una categoria con codice 'FOOD'.",
            Messages.Format(Italian, "CategoryCodeAlreadyExists", "FOOD"));
    }

    [Fact]
    public void Get_Should_FollowCurrentUiCulture()
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = Italian;
            Assert.Equal("La password è obbligatoria.", Messages.Get("PasswordRequired"));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Fact]
    public void LocalizedException_Should_KeepEnglishMessage_AndExposeTranslatableMessage()
    {
        var exception = new ConflictException(LocalizedMessage.Of("CategoryHasPayments"));

        Assert.StartsWith("Cannot delete a category", exception.Message);
        Assert.StartsWith("Non puoi eliminare una categoria", exception.LocalizedMessage!.ToString(Italian));
    }

    [Fact]
    public void ItalianResources_Should_TranslateEveryKey_WithTheSamePlaceholders()
    {
        var manager = new ResourceManager(
            "MoneyTracker.BusinessLogic.Common.Localization.Messages", typeof(Messages).Assembly);
        var neutral = manager.GetResourceSet(CultureInfo.InvariantCulture, true, true)!;
        var italian = manager.GetResourceSet(new CultureInfo("it"), true, false)!;

        static string Placeholders(string text) =>
            string.Join(',', System.Text.RegularExpressions.Regex.Matches(text, @"\{\d+\}").Select(m => m.Value).Order());

        var count = 0;
        foreach (DictionaryEntry entry in neutral)
        {
            var key = (string)entry.Key;
            var translated = italian.GetString(key);
            Assert.False(string.IsNullOrWhiteSpace(translated), $"Missing Italian text for {key}");
            Assert.Equal(Placeholders((string)entry.Value!), Placeholders(translated!));
            count++;
        }

        Assert.True(count > 50);
    }
}
