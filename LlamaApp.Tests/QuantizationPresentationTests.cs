using LlamaApp.Views;
using Xunit;

namespace LlamaApp.Tests;

/// <summary>
/// Unit tests for <see cref="QuantizationPresentation"/> — the friendly
/// quality names behind the family details variant picker. A friendly name
/// must exist for every known quant tier, and an unknown quant must fall
/// back to its own label (never render blank).
/// </summary>
public class QuantizationPresentationTests
{
    [Theory]
    [InlineData("Q2_K", "Compacta")]
    [InlineData("Q3_K_M", "Compacta")]
    [InlineData("IQ2_XXS", "Compacta")]
    [InlineData("IQ4_XS", "Compacta")]
    [InlineData("Q4_0", "Equilibrada")]
    [InlineData("Q4_K_M", "Equilibrada")]
    [InlineData("mxfp4", "Equilibrada")]
    [InlineData("MXFP4", "Equilibrada")]
    [InlineData("Q5_K_M", "Más calidad")]
    [InlineData("Q6_K", "Más calidad")]
    [InlineData("Q8_0", "Más calidad")]
    [InlineData("F16", "Más calidad")]
    [InlineData("BF16", "Más calidad")]
    [InlineData("F32", "Más calidad")]
    public void Known_Quants_Map_To_Friendly_Names(string quant, string expected)
    {
        Assert.Equal(expected, QuantizationPresentation.FriendlyName(quant));
    }

    [Theory]
    [InlineData("Q9_K")]    // unknown Q tier keeps its label
    [InlineData("GGML")]    // not a quant at all
    public void Unknown_Quants_Fall_Back_To_The_Raw_Label(string quant)
    {
        Assert.Equal(quant, QuantizationPresentation.FriendlyName(quant));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_Quants_Never_Throw(string? quant)
    {
        // Blank input round-trips rather than crashing the variant row.
        Assert.Equal(quant ?? "", QuantizationPresentation.FriendlyName(quant));
    }

    [Fact]
    public void Mapping_Is_Case_Insensitive_For_Prefixes()
    {
        Assert.Equal("Equilibrada", QuantizationPresentation.FriendlyName("q4_k_m"));
        Assert.Equal("Compacta", QuantizationPresentation.FriendlyName("iq3_k"));
    }
}
