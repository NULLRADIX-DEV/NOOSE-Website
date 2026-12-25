using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Infrastructure.CurrentUser;
using NOOSE_Website.Infrastructure.Errors;
using NOOSE_Website.Services.Errors;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>SQL and HTTP client chatter stays below Warning unless the config names the category.</summary>
public class LoggingDefaultsTests
{
    private static ILoggerFactory Factory(Dictionary<string, string?>? config = null, ILoggerProvider? extra = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(config ?? new Dictionary<string, string?>())
            .Build();
        return LoggerFactory.Create(lb =>
        {
            LoggingDefaults.Apply(
                lb.AddConfiguration(configuration.GetSection("Logging")).AddProvider(new CaptureProvider()));
            if (extra is not null)
            {
                lb.AddProvider(extra);
            }
        });
    }

    private sealed class CaptureProvider : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new CaptureLogger();

        public void Dispose() { }
    }

    private sealed class CaptureLogger : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) { }
    }

    [Fact]
    public void Ef_commands_log_nothing_below_warning_by_default()
    {
        using var factory = Factory(new() { ["Logging:LogLevel:Default"] = "Information" });
        var logger = factory.CreateLogger(LoggingDefaults.EfCommands);

        Assert.False(logger.IsEnabled(LogLevel.Information));
        Assert.True(logger.IsEnabled(LogLevel.Warning));
    }

    [Fact]
    public void Http_client_requests_log_nothing_below_warning_by_default()
    {
        using var factory = Factory(new() { ["Logging:LogLevel:Default"] = "Information" });
        var logger = factory.CreateLogger(LoggingDefaults.HttpClients);

        Assert.False(logger.IsEnabled(LogLevel.Information));
        Assert.True(logger.IsEnabled(LogLevel.Warning));
    }

    [Fact]
    public void Other_categories_keep_information()
    {
        using var factory = Factory(new() { ["Logging:LogLevel:Default"] = "Information" });

        Assert.True(factory.CreateLogger("NOOSE.Datenbank").IsEnabled(LogLevel.Information));
    }

    [Fact]
    public void Config_naming_the_category_can_raise_it_again()
    {
        using var factory = Factory(new()
        {
            ["Logging:LogLevel:Default"] = "Information",
            [$"Logging:LogLevel:{LoggingDefaults.EfCommands}"] = "Information",
        });

        Assert.True(factory.CreateLogger(LoggingDefaults.EfCommands).IsEnabled(LogLevel.Information));
    }

    [Fact]
    public void Boundary_warnings_reach_the_error_log_whatever_the_config()
    {
        var collector = new ErrorCollector();
        using var factory = Factory(
            new() { ["Logging:LogLevel:Microsoft.AspNetCore"] = "None" },
            new ErrorLogProvider(collector, new CircuitServicesAccessor(), new HttpContextAccessor()));
        var logger = factory.CreateLogger(ErrorLogProvider.BoundaryCategory);

        Assert.True(logger.IsEnabled(LogLevel.Warning));
        logger.LogWarning("Grenze");
        Assert.Single(collector.Snapshot());
    }
}
