using System.Globalization;
using LlamaApp.Views;
using Xunit;

namespace LlamaApp.Tests;

/// <summary>
/// Counts and sizes use a fixed decimal point (matching the Hugging Face
/// catalog) even when Windows runs in a comma-decimal language such as Spanish.
/// Mutates the thread culture, so it restores it in a finally.
/// </summary>
public class FixedCultureFormattingTests
{
    private static void UnderSpanish(Action body)
    {
        var saved = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("es-ES");
            body();
        }
        finally { CultureInfo.CurrentCulture = saved; }
    }

    [Fact]
    public void FormatCount_Keeps_Decimal_Point_Under_Spanish_Culture() =>
        UnderSpanish(() =>
        {
            Assert.Equal("1.2M", HubRowPresentation.FormatCount(1_234_567));
            Assert.Equal("1.2K", HubRowPresentation.FormatCount(1_234));
        });

    [Fact]
    public void FormatBytes_Keeps_Decimal_Point_Under_Spanish_Culture() =>
        UnderSpanish(() => Assert.Equal("2.5 GB", DownloadProgressPresentation.FormatBytes(2_526_080_992)));
}
