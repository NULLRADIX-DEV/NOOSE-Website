using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NOOSE_Website.Infrastructure.Errors;

namespace NOOSE_Website.Infrastructure;

/// <summary>Code-side log levels: a quiet console by default, and what the error overview always receives.</summary>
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
            // beats general rules
            var errorLog = typeof(ErrorLogProvider).FullName;
            options.Rules.Insert(0, new LoggerFilterRule(errorLog, null, LogLevel.Error, null));
            options.Rules.Insert(0, new LoggerFilterRule(errorLog, ErrorLogProvider.BoundaryCategory, LogLevel.Warning, null));
        });
        return logging;
    }
}
