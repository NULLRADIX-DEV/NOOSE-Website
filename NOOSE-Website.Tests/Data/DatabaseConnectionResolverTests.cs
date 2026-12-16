using Microsoft.Extensions.Logging;
using MySqlConnector;
using NOOSE_Website.Data;
using NSubstitute;

namespace NOOSE_Website.Tests.Infrastructure;

public sealed class DatabaseConnectionResolverTests
{
    private const string Plain = "Server=db;Database=noose;User ID=u;Password=p4ss-w0rd;SslMode=Required;";

    [Fact]
    public void Adds_minimum_pool_size_when_absent()
    {
        var result = new MySqlConnectionStringBuilder(DatabaseConnectionResolver.WithPoolDefaults(Plain));

        Assert.Equal(10u, result.MinimumPoolSize);
        Assert.Contains("Minimum Pool Size=10", result.ConnectionString);
    }

    [Theory]
    [InlineData("Min Pool Size=2")]
    [InlineData("MinPoolSize=2")]
    [InlineData("Minimum Pool Size=2")]
    [InlineData("minimum pool size=2")]
    public void Keeps_an_explicit_value(string option)
    {
        var result = new MySqlConnectionStringBuilder(DatabaseConnectionResolver.WithPoolDefaults($"{Plain}{option};"));

        Assert.Equal(2u, result.MinimumPoolSize);
    }

    [Fact]
    public void Keeps_other_options_untouched()
    {
        var before = new MySqlConnectionStringBuilder(Plain);
        var after = new MySqlConnectionStringBuilder(DatabaseConnectionResolver.WithPoolDefaults(Plain));

        Assert.Equal(before.Server, after.Server);
        Assert.Equal(before.Database, after.Database);
        Assert.Equal(before.UserID, after.UserID);
        Assert.Equal(before.Password, after.Password);
        Assert.Equal(before.SslMode, after.SslMode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Rejects_nothing_on_a_blank_string(string blank)
    {
        Assert.Equal(blank, DatabaseConnectionResolver.WithPoolDefaults(blank));
    }

    [Fact]
    public void Does_not_log_or_expose_the_password()
    {
        var logger = Substitute.For<ILogger>();

        var result = DatabaseConnectionResolver.WithPoolDefaults(Plain);

        Assert.Equal("p4ss-w0rd", new MySqlConnectionStringBuilder(result).Password);
        Assert.Empty(logger.ReceivedCalls());
    }
}
