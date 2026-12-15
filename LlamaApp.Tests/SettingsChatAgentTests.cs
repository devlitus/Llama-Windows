using System.Text.Json;
using Xunit;

namespace LlamaApp.Tests;

/// <summary>
/// Tests for the persisted chat agent mode preferences: everything must be
/// off/empty by default (agent tools are opt-in) and survive a round-trip
/// through the source-generated <see cref="SettingsJsonContext"/>.
/// </summary>
public sealed class SettingsChatAgentTests
{
    [Fact]
    public void ChatAgentSettings_DefaultToOffAndEmpty()
    {
        var settings = new Settings();

        Assert.False(settings.EnableChatAgentMode);
        Assert.Empty(settings.ChatServerTools);
        Assert.False(settings.EnableMcpProxy);
        Assert.False(settings.McpProxyAllowPrivateUrls);
    }

    [Fact]
    public void ChatAgentSettings_MissingFromSavedJson_DefaultToOffAndEmpty()
    {
        // A settings.json written before these fields shipped must not turn
        // agent mode on after an upgrade.
        const string json = """{"ServerPort":9931,"IdleUnloadSeconds":-1}""";

        var settings = JsonSerializer.Deserialize(json, SettingsJsonContext.Default.Settings);

        Assert.NotNull(settings);
        Assert.False(settings.EnableChatAgentMode);
        Assert.NotNull(settings.ChatServerTools);
        Assert.Empty(settings.ChatServerTools);
        Assert.False(settings.EnableMcpProxy);
        Assert.False(settings.McpProxyAllowPrivateUrls);
    }

    [Fact]
    public void ChatAgentSettings_RoundTripThroughJson()
    {
        var settings = new Settings
        {
            EnableChatAgentMode = true,
            ChatServerTools = ["read_file", "exec_shell_command"],
            EnableMcpProxy = true,
            McpProxyAllowPrivateUrls = true,
        };

        var json = JsonSerializer.Serialize(settings, SettingsJsonContext.Default.Settings);
        var loaded = JsonSerializer.Deserialize(json, SettingsJsonContext.Default.Settings);

        Assert.NotNull(loaded);
        Assert.True(loaded.EnableChatAgentMode);
        Assert.Equal(["read_file", "exec_shell_command"], loaded.ChatServerTools);
        Assert.True(loaded.EnableMcpProxy);
        Assert.True(loaded.McpProxyAllowPrivateUrls);
    }
}
