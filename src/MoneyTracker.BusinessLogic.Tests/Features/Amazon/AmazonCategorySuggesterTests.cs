using MoneyTracker.BusinessLogic.Features.Amazon.Shared;

namespace MoneyTracker.BusinessLogic.Tests.Features.Amazon;

public class AmazonCategorySuggesterTests
{
    private static readonly Guid Tech = Guid.CreateVersion7();
    private static readonly Guid Home = Guid.CreateVersion7();

    [Fact]
    public void NothingLearned_GivesNoSuggestion()
    {
        Assert.Null(AmazonCategorySuggester.Suggest(["Cavo USB-C"], []));
    }

    [Fact]
    public void SameTitle_IgnoringCaseAccentsAndPunctuation_SuggestsItsCategory()
    {
        var learned = new List<LearnedProduct> { new("Caffè in grani, 1 kg", Home), new("Cavo USB-C 2m", Tech) };

        Assert.Equal(Home, AmazonCategorySuggester.Suggest(["CAFFE IN GRANI 1 KG"], learned));
    }

    [Fact]
    public void SimilarTitle_SuggestsCategoryOfMostSimilarProduct()
    {
        var learned = new List<LearnedProduct>
        {
            new("Anker cavo USB-C intrecciato 2 metri nero", Tech),
            new("Detersivo lavatrice liquido 50 lavaggi", Home),
        };

        Assert.Equal(Tech, AmazonCategorySuggester.Suggest(["Anker cavo USB-C intrecciato 1 metro"], learned));
    }

    [Fact]
    public void UnrelatedTitle_GivesNoSuggestion()
    {
        var learned = new List<LearnedProduct> { new("Detersivo lavatrice liquido", Home) };

        Assert.Null(AmazonCategorySuggester.Suggest(["Libro giallo svedese"], learned));
    }

    [Fact]
    public void ProductsOfTheOrderVote_AndTheMajorityWins()
    {
        var learned = new List<LearnedProduct>
        {
            new("Spugne cucina", Home),
            new("Sacchetti freezer", Home),
            new("Mouse wireless", Tech),
        };

        Assert.Equal(Home, AmazonCategorySuggester.Suggest(["Spugne cucina", "Sacchetti freezer", "Mouse wireless"], learned));
    }
}
