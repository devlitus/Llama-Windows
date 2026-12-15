using System.Text.Json;
using System.Text.RegularExpressions;
using LlamaApp.Views;
using Xunit;

namespace LlamaApp.Tests;

/// <summary>
/// Tests for the script that translates the llama.cpp WebUI's Settings page
/// to Spanish. The script can't run here (no browser), so these pin what
/// matters: the dictionaries are embedded as valid, escaped JSON (a value
/// must never break out of the literal), the script is scoped to the
/// Settings root and its portals, and the closed dictionary stays inside the
/// approved scope.
/// </summary>
public sealed class WebUiSettingsTranslationTests
{
    // The generated script has `const strings = {...};` on one line (the
    // serializer emits no indentation), so a line match extracts the JSON.
    private static string ExtractLiteral(string script, string name)
    {
        var match = Regex.Match(script, $@"^\s*const {name} = (.*);\r?$", RegexOptions.Multiline);
        Assert.True(match.Success, $"const {name} not found in the script");
        return match.Groups[1].Value;
    }

    [Fact]
    public void BuildScript_EmbedsDictionariesAsValidJson()
    {
        var script = WebUiSettingsTranslation.BuildScript();

        var strings = JsonSerializer.Deserialize(
            ExtractLiteral(script, "strings"), ViewsJsonContext.Default.DictionaryStringString);
        var templates = JsonSerializer.Deserialize(
            ExtractLiteral(script, "templates"), ViewsJsonContext.Default.DictionaryStringString);

        Assert.Equal(WebUiSettingsTranslation.Strings, strings);
        Assert.Equal(WebUiSettingsTranslation.Templates, templates);
    }

    [Fact]
    public void BuildScript_EscapesQuotesNewlinesAndClosingScriptTags()
    {
        var added = new[]
        {
            "say \"hi\"", "line1\nline2", "</script><b>x</b>", "back\\slash",
        };
        foreach (var key in added) WebUiSettingsTranslation.Strings[key] = "t:" + key;
        try
        {
            var script = WebUiSettingsTranslation.BuildScript();

            // The raw payloads must not appear verbatim anywhere in the script.
            Assert.DoesNotContain("</script>", script, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("line1\nline2", script);
            Assert.DoesNotContain("say \"hi\"", script);

            // And the JSON must round-trip back to the original keys.
            var strings = JsonSerializer.Deserialize(
                ExtractLiteral(script, "strings"), ViewsJsonContext.Default.DictionaryStringString)!;
            foreach (var key in added) Assert.Equal("t:" + key, strings[key]);
        }
        finally
        {
            foreach (var key in added) WebUiSettingsTranslation.Strings.Remove(key);
        }
    }

    [Fact]
    public void BuildScript_ActsOnlyUnderTheSettingsRootAndTheThreePortals()
    {
        var script = WebUiSettingsTranslation.BuildScript();

        Assert.Contains("--settings-tabs-top", script);
        // The serializer escapes the quotes, so compare the decoded array.
        var portals = JsonSerializer.Deserialize(
            ExtractLiteral(script, "portalSelectors"), ViewsJsonContext.Default.StringArray)!;
        Assert.Equal(
            new[]
            {
                "[data-slot=\"select-content\"]",
                "[data-slot=\"alert-dialog-content\"]",
                "[data-slot=\"tooltip-content\"]",
            },
            portals);
        Assert.Equal(3, WebUiSettingsTranslation.PortalSelectors.Length);

        // A pass without the root must do nothing (cheap during streaming).
        var guard = script.IndexOf("if (roots.length === 0) return;", StringComparison.Ordinal);
        var walkRoot = script.IndexOf("walk(root)", StringComparison.Ordinal);
        Assert.True(guard >= 0 && walkRoot > guard, "pass() must bail out before walking when there is no root");

        // The document is only observed, never translated wholesale.
        Assert.DoesNotContain("walk(document", script);
        Assert.Contains("DOMContentLoaded", script);
        Assert.Contains("requestAnimationFrame", script);
        Assert.Contains("characterData: true", script);
    }

    [Fact]
    public void BuildScript_IncludesTheSettingsDialogButOnlyByTitle()
    {
        var script = WebUiSettingsTranslation.BuildScript();

        // The desktop Settings button opens a dialog, not /settings.
        Assert.Equal("[data-slot=\"dialog-content\"]", Decode(script, "dialogSelector"));
        Assert.Equal("[data-slot=\"dialog-title\"]", Decode(script, "dialogTitleSelector"));
        // The route root is still a root.
        Assert.Contains("document.querySelector(rootSelector)", script);

        // Only the Settings title qualifies, in both languages: the first pass
        // rewrites "Settings" to "Ajustes" and the dialog must stay a root.
        var titles = JsonSerializer.Deserialize(
            ExtractLiteral(script, "dialogTitles"), ViewsJsonContext.Default.StringArray)!;
        Assert.Equal(new[] { "Settings", "Ajustes" }, titles);
        Assert.Equal("Ajustes", WebUiSettingsTranslation.Strings["Settings"]);
        Assert.Contains("dialogTitles.includes(title.textContent.trim())", script);

        // The "MCP Servers" dialog must never be a root.
        Assert.DoesNotContain("MCP Servers", titles);
        // Dialogs are never walked as generic portals (that would translate all).
        Assert.DoesNotContain(WebUiSettingsTranslation.DialogSelector, WebUiSettingsTranslation.PortalSelectors);
    }

    private static string Decode(string script, string name)
        => JsonSerializer.Deserialize(ExtractLiteral(script, name), ViewsJsonContext.Default.String)!;

    [Theory]
    [InlineData("textarea")]
    [InlineData("input")]
    [InlineData("[contenteditable]")]
    [InlineData("code")]
    [InlineData("pre")]
    public void BuildScript_ExcludesUserInputAndCode(string selector)
    {
        Assert.Contains(selector, WebUiSettingsTranslation.ExcludedSelector.Split(", "));
        // The exclusion is what the text walk consults.
        var script = WebUiSettingsTranslation.BuildScript();
        Assert.Contains("closest(excludedSelector)", script);
        var excluded = JsonSerializer.Deserialize(
            ExtractLiteral(script, "excludedSelector"), ViewsJsonContext.Default.String)!;
        Assert.Contains(selector, excluded.Split(", "));
    }

    [Fact]
    public void Strings_DoNotContainOutOfScopeTexts()
    {
        Assert.DoesNotContain(OverlayPromptInjection.ComposerPlaceholder, WebUiSettingsTranslation.Strings.Keys);
        Assert.DoesNotContain("New chat", WebUiSettingsTranslation.Strings.Keys);
    }

    [Fact]
    public void Strings_HaveNoEmptyOrUntranslatedEntries()
    {
        Assert.NotEmpty(WebUiSettingsTranslation.Strings);
        foreach (var (key, value) in WebUiSettingsTranslation.Strings)
        {
            Assert.False(string.IsNullOrWhiteSpace(key), "empty key");
            Assert.False(string.IsNullOrWhiteSpace(value), $"empty translation for '{key}'");
            Assert.NotEqual(key, value);
            // Keys are looked up trimmed; a padded key would never match.
            Assert.Equal(key.Trim(), key);
        }
    }

    [Fact]
    public void Strings_TranslationsAreNotKeys()
    {
        // Svelte rewrites nodes and the observer re-runs; a translation that
        // is itself a key would be translated again on every pass.
        foreach (var value in WebUiSettingsTranslation.Strings.Values)
            Assert.DoesNotContain(value, WebUiSettingsTranslation.Strings.Keys);
    }

    [Fact]
    public void Strings_KeepApiKeyHelpAsTwoFragments()
    {
        Assert.Equal("Indica la API key si usas la opción",
            WebUiSettingsTranslation.Strings["Set the API Key if you are using"]);
        Assert.Equal("del servidor.",
            WebUiSettingsTranslation.Strings["option for the server."]);
    }

    [Theory]
    [InlineData("System", "Sistema")]
    [InlineData("Light", "Claro")]
    [InlineData("Dark", "Oscuro")]
    public void Strings_TranslateTheThemeOptionsSeparately(string english, string spanish)
        => Assert.Equal(spanish, WebUiSettingsTranslation.Strings[english]);

    [Fact]
    public void Templates_HaveExactlyOneArgumentOnBothSides()
    {
        Assert.Equal(3, WebUiSettingsTranslation.Templates.Count);
        foreach (var (source, target) in WebUiSettingsTranslation.Templates)
        {
            Assert.Equal(1, Regex.Count(source, Regex.Escape("{0}")));
            Assert.Equal(1, Regex.Count(target, Regex.Escape("{0}")));
        }
    }

    [Fact]
    public void Templates_AreTheApprovedOnes()
    {
        Assert.Equal("Restablecer {0}", WebUiSettingsTranslation.Templates["Reset {0} to default"]);
        Assert.Equal("Herramientas de {0}", WebUiSettingsTranslation.Templates["{0} tools"]);
        Assert.Equal("Predeterminado ({0})", WebUiSettingsTranslation.Templates["Default ({0})"]);
    }
}
