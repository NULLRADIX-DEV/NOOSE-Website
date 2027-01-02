using System.Net;
using AspNet.Security.OAuth.Discord;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NOOSE_Website.Components.Account;

namespace NOOSE_Website.Tests.Components;

/// <summary>Runs the real Discord handler: a failed login ends on the login page, never on the error page.</summary>
public sealed class DiscordLoginFailureTests : IDisposable
{
    private const string Callback = "/Account/ExternalLogin?returnUrl=%2Fkarriere%2Fa&source=invite&inviteToken=t%2B1";

    private readonly ErrorCapture _errors = new();
    private readonly ServiceProvider _services;

    public DiscordLoginFailureTests()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IDataProtectionProvider, EphemeralDataProtectionProvider>();
        services.AddLogging(logging => logging.AddProvider(_errors));
        services.AddAuthentication().AddDiscord(options =>
        {
            options.ClientId = "id";
            options.ClientSecret = "secret";
            options.SignInScheme = "extern";
            options.BackchannelHttpHandler = new DiscordDown();
            options.Events.OnRemoteFailure = DiscordLoginFailure.HandleAsync;
        });
        _services = services.BuildServiceProvider();
    }

    public void Dispose() => _services.Dispose();

    [Fact]
    public async Task A_return_without_the_cookie_asks_for_a_new_login_and_keeps_the_target()
    {
        var (state, _) = await StartAsync();

        var query = await ReturnAsync($"?code=c&state={Uri.EscapeDataString(state)}", cookie: null);

        Assert.Equal(DiscordLoginFailure.ExpiredText, query["fehler"]);
        AssertTargetKept(query);
        Assert.Empty(_errors.Messages);
    }

    [Fact]
    public async Task A_cancelled_login_says_so_and_is_no_error()
    {
        var (state, cookie) = await StartAsync();

        var query = await ReturnAsync($"?error=access_denied&state={Uri.EscapeDataString(state)}", cookie);

        Assert.Equal(DiscordLoginFailure.CancelledText, query["fehler"]);
        AssertTargetKept(query);
        Assert.Empty(_errors.Messages);
    }

    [Fact]
    public async Task A_fault_at_discord_still_reaches_the_error_overview()
    {
        var (state, cookie) = await StartAsync();

        var query = await ReturnAsync($"?code=c&state={Uri.EscapeDataString(state)}", cookie);

        Assert.Equal(DiscordLoginFailure.FailedText, query["fehler"]);
        AssertTargetKept(query);
        Assert.Contains("Discord-Anmeldung fehlgeschlagen.", _errors.Messages);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?code=c&state=kaputt")]
    public async Task A_call_without_a_valid_state_is_no_error(string address)
    {
        var query = await ReturnAsync(address, cookie: null);

        Assert.Equal(DiscordLoginFailure.ExpiredText, query["fehler"]);
        Assert.Single(query);
        Assert.Empty(_errors.Messages);
    }

    private static void AssertTargetKept(Dictionary<string, Microsoft.Extensions.Primitives.StringValues> query)
    {
        Assert.Equal("/karriere/a", query["returnUrl"]);
        Assert.Equal("invite", query["source"]);
        Assert.Equal("t+1", query["inviteToken"]);
    }

    private async Task<(string State, string Cookie)> StartAsync()
    {
        await using var scope = _services.CreateAsyncScope();
        var context = Request(scope, "/Account/PerformExternalLogin");
        await context.ChallengeAsync(DiscordAuthenticationDefaults.AuthenticationScheme,
            new AuthenticationProperties { RedirectUri = Callback });

        var address = new Uri(context.Response.Headers.Location.ToString());
        return (QueryHelpers.ParseQuery(address.Query)["state"].ToString(),
            context.Response.Headers.SetCookie.ToString().Split(';')[0]);
    }

    private async Task<Dictionary<string, Microsoft.Extensions.Primitives.StringValues>> ReturnAsync(
        string address, string? cookie)
    {
        await using var scope = _services.CreateAsyncScope();
        var context = Request(scope, "/signin-discord");
        context.Request.QueryString = new QueryString(address);
        if (cookie is not null)
        {
            context.Request.Headers.Cookie = cookie;
        }

        var handlers = scope.ServiceProvider.GetRequiredService<IAuthenticationHandlerProvider>();
        var handler = (IAuthenticationRequestHandler)(await handlers.GetHandlerAsync(
            context, DiscordAuthenticationDefaults.AuthenticationScheme))!;

        Assert.True(await handler.HandleRequestAsync());
        Assert.Equal(StatusCodes.Status302Found, context.Response.StatusCode);
        var target = context.Response.Headers.Location.ToString();
        Assert.StartsWith("/Account/Login?", target, StringComparison.Ordinal);
        return QueryHelpers.ParseQuery(target[target.IndexOf('?')..]);
    }

    private static DefaultHttpContext Request(AsyncServiceScope scope, string path)
    {
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("fib.test");
        context.Request.Path = path;
        return context;
    }

    private sealed class DiscordDown : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)
            {
                Content = new StringContent("{}"),
            });
    }

    private sealed class ErrorCapture : ILoggerProvider, ILogger
    {
        public List<string> Messages { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;

        public void Dispose() { }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Error;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
            {
                Messages.Add(formatter(state, exception));
            }
        }
    }
}
