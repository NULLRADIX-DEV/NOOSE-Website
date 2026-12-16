using System.Net;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Infrastructure.Discord;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Webhook posts leave through the queue and its worker; results posts stay direct.</summary>
public sealed class DiscordWebhookWorkerTests
{
    private const string Hook = "https://discord.test/api/webhooks/1/secret-token?thread_id=7";

    [Fact]
    public void JobToString_NeverShowsTheUrl()
        => Assert.DoesNotContain("secret-token", new DiscordWebhookJob(Hook, new { }).ToString());

    private sealed class LogSink : ILogger<DiscordWebhookWorker>
    {
        public List<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            Lines.Add(state.ToString() ?? string.Empty);
            return null;
        }

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
            => Lines.Add(formatter(state, exception) + exception);
    }

    private sealed class ScriptedHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        public List<string> Urls { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            lock (Urls)
            {
                Urls.Add(request.RequestUri!.ToString());
            }
            return await respond(request);
        }
    }

    private static IHttpClientFactory Factory(HttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("discord").Returns(_ => new HttpClient(handler, disposeHandler: false));
        return factory;
    }

    private static async Task WaitAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }
        Assert.True(condition(), "The condition did not hold in time.");
    }

    private static async Task<DiscordWebhookService> ServiceAsync(SqliteTestContext ctx, IHttpClientFactory factory,
        IDiscordWebhookQueue queue)
    {
        await using (var db = ctx.NewContext())
        {
            db.SystemSettings.Add(new SystemSetting { Key = SystemSettingKeys.DiscordEnabled, Value = "true" });
            db.SystemSettings.Add(new SystemSetting
            {
                Key = SystemSettingKeys.DiscordWebhookPrefix + NotificationType.JobAssigned, Value = Hook,
            });
            db.SystemSettings.Add(new SystemSetting
            {
                Key = SystemSettingKeys.DiscordWebhookPrefix + NotificationType.Announcement, Value = Hook,
            });
            await db.SaveChangesAsync();
        }
        return new DiscordWebhookService(factory, ctx.Factory, new MemoryCache(new MemoryCacheOptions()),
            NullLogger<DiscordWebhookService>.Instance, new FakeBotRoutes(), new DiscordPostQueue(), queue,
            new ServiceCollection().BuildServiceProvider());
    }

    [Fact]
    public async Task Webhook_worker_delivers_and_never_logs_the_url()
    {
        var calls = 0;
        var handler = new ScriptedHandler(_ => Task.FromResult(
            new HttpResponseMessage(Interlocked.Increment(ref calls) == 1 ? HttpStatusCode.NoContent : HttpStatusCode.BadRequest)));
        var queue = new DiscordWebhookQueue();
        var logs = new LogSink();
        var worker = new DiscordWebhookWorker(queue, Factory(handler), logs);

        await worker.StartAsync(CancellationToken.None);
        queue.Enqueue(new DiscordWebhookJob(Hook, new { content = "eins" }));
        queue.Enqueue(new DiscordWebhookJob(Hook, new { content = "zwei" }));
        await WaitAsync(() => Volatile.Read(ref calls) == 2);
        await worker.StopAsync(CancellationToken.None);

        Assert.Equal([Hook, Hook], handler.Urls);
        Assert.Contains(logs.Lines, l => l.Contains("400"));
        Assert.DoesNotContain(logs.Lines, l => l.Contains("secret-token") || l.Contains("discord.test"));
    }

    [Fact]
    public async Task Failing_post_does_not_stop_the_worker()
    {
        var calls = 0;
        var handler = new ScriptedHandler(request =>
            Interlocked.Increment(ref calls) == 1
                ? throw new HttpRequestException($"no route to {request.RequestUri}")
                : Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent)));
        var queue = new DiscordWebhookQueue();
        var logs = new LogSink();
        var worker = new DiscordWebhookWorker(queue, Factory(handler), logs);

        await worker.StartAsync(CancellationToken.None);
        queue.Enqueue(new DiscordWebhookJob(Hook, new { content = "kaputt" }));
        queue.Enqueue(new DiscordWebhookJob(Hook, new { content = "danach" }));
        await WaitAsync(() => Volatile.Read(ref calls) == 2);
        await worker.StopAsync(CancellationToken.None);

        Assert.Contains(logs.Lines, l => l.Contains(nameof(HttpRequestException)));
        Assert.DoesNotContain(logs.Lines, l => l.Contains("secret-token") || l.Contains("discord.test"));
    }

    [Fact]
    public async Task Enqueue_returns_before_the_post_completes()
    {
        var release = new TaskCompletionSource<HttpResponseMessage>();
        var handler = new ScriptedHandler(_ => release.Task);
        var queue = new DiscordWebhookQueue();
        using var ctx = new SqliteTestContext();
        var service = await ServiceAsync(ctx, Factory(handler), queue);

        await service.PushAsync(NotificationType.JobAssigned, "/aufgaben/a", null).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(queue.TryDequeue(out var job));
        Assert.Equal(Hook, job.Url);
        Assert.Empty(handler.Urls);
        release.SetResult(new HttpResponseMessage(HttpStatusCode.NoContent));
    }

    [Fact]
    public async Task Result_posts_stay_direct()
    {
        var handler = new ScriptedHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent)));
        var queue = new DiscordWebhookQueue();
        using var ctx = new SqliteTestContext();
        var service = await ServiceAsync(ctx, Factory(handler), queue);

        var sent = await service.PushCustomAsync(NotificationType.Announcement, "**Bester Agent** ist a1", "/bestenliste")
            .WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(sent);
        Assert.Single(handler.Urls);
        Assert.False(queue.TryDequeue(out _));
    }

    [Fact]
    public async Task An_urgent_post_is_dequeued_before_earlier_normal_posts()
    {
        var queue = new DiscordWebhookQueue();
        queue.Enqueue(new DiscordWebhookJob(Hook, new { content = "eins" }));
        queue.Enqueue(new DiscordWebhookJob(Hook, new { content = "zwei" }));
        queue.Enqueue(new DiscordWebhookJob(Hook, new { content = "alarm" }), urgent: true);
        queue.Enqueue(new DiscordWebhookJob(Hook, new { content = "drei" }));

        var order = new List<string>();
        for (var i = 0; i < 4; i++)
        {
            var job = await queue.DequeueAsync(CancellationToken.None).AsTask().WaitAsync(TimeSpan.FromSeconds(5));
            order.Add(job.Payload.ToString()!);
        }

        Assert.Equal(["{ content = alarm }", "{ content = eins }", "{ content = zwei }", "{ content = drei }"], order);
    }

    [Fact]
    public async Task Dequeue_waits_for_a_post_and_stops_on_cancel()
    {
        var queue = new DiscordWebhookQueue();
        using var cts = new CancellationTokenSource();
        var waiting = queue.DequeueAsync(cts.Token).AsTask();
        Assert.False(waiting.IsCompleted);

        queue.Enqueue(new DiscordWebhookJob(Hook, new { content = "spaet" }));
        Assert.Equal(Hook, (await waiting.WaitAsync(TimeSpan.FromSeconds(5))).Url);

        var cancelled = queue.DequeueAsync(cts.Token).AsTask();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelled.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task An_emergency_alarm_without_a_bot_route_is_queued_urgent()
    {
        var handler = new ScriptedHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent)));
        var queue = new DiscordWebhookQueue();
        using var ctx = new SqliteTestContext();
        var service = await ServiceAsync(ctx, Factory(handler), queue);
        await using (var db = ctx.NewContext())
        {
            db.SystemSettings.Add(new SystemSetting
            {
                Key = SystemSettingKeys.DiscordWebhookPrefix + NotificationType.EmergencyAlarm, Value = Hook,
            });
            await db.SaveChangesAsync();
        }

        await service.PushAsync(NotificationType.JobAssigned, "/aufgaben/a", null).WaitAsync(TimeSpan.FromSeconds(5));
        await service.PushAsync(NotificationType.EmergencyAlarm, "/alarm/1", null).WaitAsync(TimeSpan.FromSeconds(5));

        var first = await queue.DequeueAsync(CancellationToken.None).AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Contains("alarm/1", first.Payload.ToString()!);
    }
}
