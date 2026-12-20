using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NOOSE_Website.Infrastructure.Discord.Bot;
using NOOSE_Website.Services.Discord.Bot;

namespace NOOSE_Website.Tests.Services.Discord;

/// <summary>What the settings page shows about the bot: a resumed session counts as connected, the token hint only without a token.</summary>
public class DiscordBotStatusTests
{
    [Fact]
    public async Task Resumed_session_counts_as_connected_again()
    {
        var status = new DiscordBotStatus { Configured = true, Connected = false };

        await new DiscordResumeHandler(status).HandleAsync();

        Assert.True(status.Connected);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("   ", false)]
    [InlineData("test-token", true)]
    public void Configured_follows_the_bot_token(string? token, bool expected)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Discord:BotToken"] = token })
            .Build();
        var services = new ServiceCollection();

        services.AddFibDiscordBot(configuration);
        using var provider = services.BuildServiceProvider();

        Assert.Equal(expected, provider.GetRequiredService<DiscordBotStatus>().Configured);
    }
}
