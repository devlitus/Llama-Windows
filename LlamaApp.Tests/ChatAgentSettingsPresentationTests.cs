using LlamaApp.Llama;
using LlamaApp.Views;
using Xunit;

namespace LlamaApp.Tests;

public sealed class ChatAgentSettingsPresentationTests
{
    private static readonly string[] None = [];

    [Fact]
    public void ToolLabels_MatchSupportedServerTools_InOrder()
    {
        Assert.Equal(LlamaManager.SupportedServerTools, ChatAgentSettingsPresentation.ToolLabels.Keys);
        Assert.All(ChatAgentSettingsPresentation.ToolLabels.Values, l => Assert.False(string.IsNullOrWhiteSpace(l)));
    }

    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(false, true, false, false)]
    [InlineData(true, false, true, false)]
    [InlineData(true, true, true, true)]
    public void Enablement_FollowsAgentModeAndProxy(bool agent, bool proxy, bool tools, bool priv)
    {
        Assert.Equal(tools, ChatAgentSettingsPresentation.ToolsAndProxyEnabled(agent));
        Assert.Equal(priv, ChatAgentSettingsPresentation.PrivateUrlsEnabled(agent, proxy));
    }

    [Fact]
    public void Warning_NullWhenOffOrOnlyAgentMode()
    {
        Assert.Null(ChatAgentSettingsPresentation.Warning(false, ["write_file"], true, true));
        Assert.Null(ChatAgentSettingsPresentation.Warning(true, None, false, false));
    }

    [Theory]
    [InlineData("write_file")]
    [InlineData("edit_file")]
    [InlineData("exec_shell_command")]
    public void Warning_DangerousTool_IncludesDangerNotice(string tool)
    {
        var w = ChatAgentSettingsPresentation.Warning(true, [tool], false, false);
        Assert.Contains("ejecutar órdenes y modificar archivos", w);
    }

    [Fact]
    public void Warning_ReadOnlyTool_HasNoDangerNotice()
    {
        var w = ChatAgentSettingsPresentation.Warning(true, ["read_file"], false, false);
        Assert.DoesNotContain("ejecutar órdenes", w);
    }

    [Fact]
    public void Warning_PrivateUrlsNoticeOnlyWithProxy()
    {
        Assert.Contains("red local", ChatAgentSettingsPresentation.Warning(true, None, true, true));
        Assert.DoesNotContain("red local", ChatAgentSettingsPresentation.Warning(true, None, true, false));
        Assert.Null(ChatAgentSettingsPresentation.Warning(true, None, false, true));
    }

    [Fact]
    public void Warning_CorsNoticeWithAnyToolOrProxy()
    {
        Assert.Contains("CORS", ChatAgentSettingsPresentation.Warning(true, ["get_info"], false, false));
        Assert.Contains("CORS", ChatAgentSettingsPresentation.Warning(true, None, true, false));
    }
}
