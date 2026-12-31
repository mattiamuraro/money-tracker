using MoneyTracker.BusinessLogic.Features.Amazon.Shared;

namespace MoneyTracker.BusinessLogic.Tests.Features.Amazon;

public class AmazonTextTests
{
    [Fact]
    public void BuildDescription_UsesFirstProduct_AndCountsTheOthers()
    {
        Assert.Equal("Amazon - Cavo USB-C (+2)", AmazonText.BuildDescription(["  Cavo   USB-C ", "Mouse", "Tappetino"]));
        Assert.Equal("Amazon - Mouse", AmazonText.BuildDescription(["Mouse"]));
        Assert.Equal("Amazon", AmazonText.BuildDescription([]));
    }

    [Fact]
    public void BuildDescription_FitsThePaymentDescription()
    {
        var description = AmazonText.BuildDescription([new string('x', 300), "other"]);

        Assert.Equal(AmazonText.DescriptionMaxLength, description.Length);
        Assert.EndsWith("… (+1)", description);
    }

    [Fact]
    public void NormalizeTitle_DropsCaseAccentsAndPunctuation()
    {
        Assert.Equal("caffe in grani 1 kg", AmazonText.NormalizeTitle("  Caffè in grani — 1 KG!"));
    }
}
