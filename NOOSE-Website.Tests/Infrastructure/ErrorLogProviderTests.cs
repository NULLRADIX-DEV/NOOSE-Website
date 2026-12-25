using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NOOSE_Website.Infrastructure.CurrentUser;
using NOOSE_Website.Infrastructure.Errors;
using NOOSE_Website.Infrastructure.Usage;
using NOOSE_Website.Services.Errors;

namespace NOOSE_Website.Tests.Infrastructure;

public sealed class ErrorLogProviderTests
{
    private const string Category = "NOOSE.Dienst";
    private const string FrameworkCategory = "Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware";
    private const string PersonId = "7f3c1a52-0000-4000-8000-000000000001";

    private readonly ErrorCollector _collector = new();
    private readonly CircuitServicesAccessor _circuit = new();
    private readonly Request _request = new();

    private sealed class Request : IHttpContextAccessor
    {
        public HttpContext? HttpContext { get; set; }
    }

    [Route("/personen/{Id:guid}")]
    private sealed class PersonPage : ComponentBase
    {
    }

    private sealed class FakeNav : NavigationManager
    {
        public FakeNav(string uri) => Initialize("https://noose.test/", uri);
    }

    // never initialized, so throws
    private sealed class BrokenNav : NavigationManager
    {
    }

    private sealed class FailingStore(ILogger logger) : IErrorStore
    {
        public int Calls { get; private set; }

        public async Task FlushAsync(CancellationToken ct = default)
        {
            Calls++;
            await Task.Yield();
            logger.LogError(new InvalidOperationException("Datenbank fehlt."), "Schreiben fehlgeschlagen");
            throw new InvalidOperationException("Datenbank fehlt.");
        }

        public Task<int> PurgeAsync(DateTime nowUtc, CancellationToken ct = default) => Task.FromResult(0);
    }

    private ErrorLogProvider Provider() => new(_collector, _circuit, _request);

    private ILogger Logger(string category = Category) => Provider().CreateLogger(category);

    private static RouteEndpoint Endpoint(string pattern)
        => new(_ => Task.CompletedTask, RoutePatternFactory.Parse(pattern), 0, null, null);

    private static ServiceProvider CircuitServices(NavigationManager nav)
        => new ServiceCollection()
            .AddSingleton(new LoadTimeMeter { PageType = typeof(PersonPage) })
            .AddSingleton(nav)
            .BuildServiceProvider();

    [Fact]
    public void Error_with_exception_is_recorded()
    {
        Logger().LogError(new InvalidOperationException("Kaputt."), "Fehler");

        var delta = Assert.Single(_collector.Snapshot());
        Assert.Equal(typeof(InvalidOperationException).FullName, delta.Sample.Type);
        Assert.Equal(ErrorPage.Background, delta.Sample.Page);
    }

    [Fact]
    public void Warning_is_not()
    {
        Logger().LogWarning(new InvalidOperationException("Kaputt."), "Hinweis");

        Assert.Empty(_collector.Snapshot());
    }

    [Fact]
    public void Boundary_warning_is()
    {
        Logger(ErrorLogProvider.BoundaryCategory).LogWarning(new InvalidOperationException("Kaputt."), "Grenze");

        Assert.Single(_collector.Snapshot());
    }

    [Theory]
    [InlineData("Microsoft.EntityFrameworkCore.Update")]
    [InlineData("Microsoft.EntityFrameworkCore.Query")]
    public void Ef_categories_are_skipped(string category)
    {
        Logger(category).LogError(new InvalidOperationException("Kaputt."), "Fehler");

        Assert.Empty(_collector.Snapshot());
    }

    [Fact]
    public void Log_without_exception_stores_the_template()
    {
        var logger = Logger();

        logger.LogError("Job {Name} failed for {Agent}", "x", "Max Muster");
        var first = Assert.Single(_collector.Snapshot());
        logger.LogError("Job {Name} failed for {Agent}", "y", "Erika Muster");
        var second = Assert.Single(_collector.Snapshot());

        Assert.Equal("Job {Name} failed for {Agent}", first.Sample.Text);
        Assert.Equal(first.Sample.Number, second.Sample.Number);
        Assert.Equal(2, second.Count);
    }

    [Fact]
    public void Http_error_keeps_the_original_page()
    {
        var context = new DefaultHttpContext();
        context.SetEndpoint(Endpoint("/Error"));
        context.Features.Set<IExceptionHandlerFeature>(
            new ExceptionHandlerFeature { Endpoint = Endpoint("/personen/{Id:guid}") });
        _request.HttpContext = context;

        Logger(FrameworkCategory).LogError(new InvalidOperationException("Kaputt."), "Unbehandelt");

        Assert.Equal("/personen/{Id}", Assert.Single(_collector.Snapshot()).Sample.Page);
    }

    [Fact]
    public void Circuit_error_names_the_template()
    {
        using var services = CircuitServices(new FakeNav($"https://noose.test/personen/{PersonId}"));
        _circuit.Services = services;
        try
        {
            Logger().LogError(new InvalidOperationException("Kaputt."), "Fehler");
        }
        finally
        {
            _circuit.Services = null;
        }

        Assert.Equal("/personen/{Id}", Assert.Single(_collector.Snapshot()).Sample.Page);
    }

    [Fact]
    public void Page_of_a_worker_is_background()
    {
        Assert.Equal(ErrorPage.Background, ErrorPage.Current(_circuit, _request, Category));
        Assert.Null(ErrorPage.Current(_circuit, _request, FrameworkCategory));

        var context = new DefaultHttpContext();
        context.SetEndpoint(Endpoint("/_blazor/negotiate"));
        _request.HttpContext = context;

        Assert.Null(ErrorPage.Current(_circuit, _request, Category));
    }

    [Fact]
    public void Provider_never_throws()
    {
        using var services = CircuitServices(new BrokenNav());
        _circuit.Services = services;
        try
        {
            Logger().LogError(new InvalidOperationException("Kaputt."), "Fehler");
        }
        finally
        {
            _circuit.Services = null;
        }

        Assert.Null(Assert.Single(_collector.Snapshot()).Sample.Page);
    }

    [Fact]
    public async Task Nothing_is_collected_while_flushing()
    {
        using var factory = LoggerFactory.Create(lb => lb.AddProvider(Provider()));
        factory.CreateLogger(Category).LogError("Vorher");
        var before = _collector.Snapshot();
        var store = new FailingStore(factory.CreateLogger("NOOSE.Speicher"));
        using var services = new ServiceCollection().AddSingleton<IErrorStore>(store).BuildServiceProvider();
        var worker = new ErrorFlushWorker(services.GetRequiredService<IServiceScopeFactory>(),
            factory.CreateLogger<ErrorFlushWorker>());

        await worker.RunOnceAsync(CancellationToken.None);

        Assert.Equal(1, store.Calls);
        Assert.Equal(before, _collector.Snapshot());

        // collecting resumes afterwards
        factory.CreateLogger(Category).LogError("Nachher");
        Assert.Equal(2, _collector.Snapshot().Count);
    }
}
