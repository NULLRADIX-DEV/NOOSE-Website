using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace NOOSE_Website.Infrastructure;

/// <summary>Code-side log levels so a missing appsettings line never floods the console.</summary>
public static class LoggingDefaults
{
    public const string EfCommands = "Microsoft.EntityFrameworkCore.Database.Command";
    public const string HttpClients = "System.Net.Http.HttpClient";

    public static ILoggingBuilder Apply(ILoggingBuilder logging)
    {
        // config wins ties
        logging.Services.Configure<LoggerFilterOptions>(options =>
        {
            options.Rules.Insert(0, new LoggerFilterRule(null, HttpClients, LogLevel.Warning, null));
            options.Rules.Insert(0, new LoggerFilterRule(null, EfCommands, LogLevel.Warning, null));
        });
        return logging;
    }
}
