using NOOSE_Website.Infrastructure.CurrentUser;
using NOOSE_Website.Services.Errors;

namespace NOOSE_Website.Infrastructure.Errors;

/// <summary>Counts logged errors for the error overview; the filled-in log text is never read.</summary>
/// <remarks>Built by the logger factory, so nothing it needs may itself need a logger.</remarks>
public sealed class ErrorLogProvider(ErrorCollector collector, CircuitServicesAccessor circuit, IHttpContextAccessor http)
    : ILoggerProvider
{
    /// <summary>Category of the error boundaries, which only log warnings.</summary>
    public const string BoundaryCategory = "Microsoft.AspNetCore.Components.Web.ErrorBoundary";

    // logs before our frames
    private const string EfCategories = "Microsoft.EntityFrameworkCore";
    private const string TemplateKey = "{OriginalFormat}";
    private const string NoTemplate = "(ohne Vorlage)";

    public ILogger CreateLogger(string categoryName) => new ErrorLogger(categoryName, collector, circuit, http);

    public void Dispose() { }

    private static string TemplateOf<TState>(TState state)
    {
        if (state is IEnumerable<KeyValuePair<string, object?>> values)
        {
            foreach (var value in values)
            {
                if (value.Key == TemplateKey && value.Value is string template)
                {
                    return template;
                }
            }
        }
        return NoTemplate;
    }

    private sealed class ErrorLogger(
        string category, ErrorCollector collector, CircuitServicesAccessor circuit, IHttpContextAccessor http) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel)
        {
            if (logLevel == LogLevel.None || category.StartsWith(EfCategories, StringComparison.Ordinal))
            {
                return false;
            }
            return logLevel >= LogLevel.Error || logLevel == LogLevel.Warning && category == BoundaryCategory;
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            try
            {
                if (!IsEnabled(logLevel))
                {
                    return;
                }
                var page = ErrorPage.Current(circuit, http, category);
                if (exception is not null)
                {
                    collector.Record(exception, page);
                }
                else
                {
                    collector.RecordLog(category, TemplateOf(state), page);
                }
            }
            catch
            {
                /* best effort */
            }
        }
    }
}
