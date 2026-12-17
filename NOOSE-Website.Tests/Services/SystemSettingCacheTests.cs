using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Text.RegularExpressions;
using System.Data.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using NOOSE_Website.Data;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Services;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services;

/// <summary>The cached configuration is retired by every write.</summary>
public sealed class SystemSettingCacheTests : IDisposable
{
    private static readonly string[] ConfigurationKeys =
    [
        nameof(SystemSettingKeys.MaintenanceModeActive), nameof(SystemSettingKeys.MaintenanceModeText),
        nameof(SystemSettingKeys.BannerText), nameof(SystemSettingKeys.BannerLevel),
        nameof(SystemSettingKeys.ThemePrimary), nameof(SystemSettingKeys.ThemeSecondary), nameof(SystemSettingKeys.ThemeTertiary),
        nameof(SystemSettingKeys.LogoFileName), nameof(SystemSettingKeys.LogoContentType),
        nameof(SystemSettingKeys.DemoModeActive), nameof(SystemSettingKeys.WantedBoardMinHazard),
        nameof(SystemSettingKeys.MeetingWindowSize), nameof(SystemSettingKeys.MeetingAnomalyYellow),
        nameof(SystemSettingKeys.MeetingAnomalyRed), nameof(SystemSettingKeys.InlineEditing),
    ];

    private readonly List<string> _tempRoots = [];

    private static ClaimsPrincipal Admin() => ClaimsPrincipalBuilder.Agent("admin-1").AsAdmin().Build();

    private SystemSettingService Build(SqliteTestContext ctx)
    {
        var root = Path.Combine(Path.GetTempPath(), "noose-systemsetting-cache-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        _tempRoots.Add(root);
        var env = Substitute.For<IWebHostEnvironment>();
        env.ContentRootPath.Returns(root);
        return new SystemSettingService(ctx.Factory, new MemoryCache(new MemoryCacheOptions()), env,
            Options.Create(new FileUploadOptions()));
    }

    private static SystemConfigurationInput Input(string banner) => new()
    {
        BannerText = banner,
        BannerLevel = BannerLevels.Info,
        MeetingWindowSize = 6,
        MeetingAnomalyYellow = 2,
        MeetingAnomalyRed = 4,
    };

    private static MemoryStream Png() => new([0x89, 0x50, 0x4E, 0x47]);

    [Fact]
    public void Cache_duration_is_five_minutes()
        => Assert.Equal(TimeSpan.FromMinutes(5), SystemSettingService.CacheDuration);

    [Fact]
    public async Task Saved_banner_is_visible_to_the_next_read()
    {
        using var ctx = new SqliteTestContext();
        var svc = Build(ctx);
        await svc.SaveAsync(Input("Alt"), Admin());
        Assert.Equal("Alt", (await svc.GetAsync()).BannerText);

        await svc.SaveAsync(Input("Neu"), Admin());

        Assert.Equal("Neu", (await svc.GetAsync()).BannerText);
    }

    [Fact]
    public async Task A_load_that_straddles_a_save_is_not_served_afterwards()
    {
        using var ctx = new SqliteTestContext();
        var gate = new HoldAfterFirstRead();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(ctx.Connection).AddInterceptors(gate).Options;
        var env = Substitute.For<IWebHostEnvironment>();
        env.ContentRootPath.Returns(Path.GetTempPath());
        var svc = new SystemSettingService(new TestDbContextFactory(options), new MemoryCache(new MemoryCacheOptions()), env,
            Options.Create(new FileUploadOptions()));

        // save mid-load
        var slow = svc.GetAsync();
        await gate.Reached.Task;
        await svc.SaveAsync(Input("Neu"), Admin());
        gate.Release.SetResult();
        await slow;

        Assert.Equal("Neu", (await svc.GetAsync()).BannerText);
    }

    /// <summary>Parks the first query after it has read, until released.</summary>
    private sealed class HoldAfterFirstRead : DbCommandInterceptor
    {
        private int _seen;

        public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command,
            CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref _seen) == 1)
            {
                Reached.SetResult();
                await Release.Task;
            }
            return result;
        }
    }

    [Fact]
    public async Task Logo_set_and_remove_retire_the_cache()
    {
        using var ctx = new SqliteTestContext();
        var svc = Build(ctx);
        Assert.False((await svc.GetAsync()).HasLogo);

        await svc.LogoSetAsync(Png(), "logo.png", "image/png", 4, Admin());
        Assert.True((await svc.GetAsync()).HasLogo);

        await svc.LogoRemoveAsync(Admin());
        Assert.False((await svc.GetAsync()).HasLogo);
    }

    /// <summary>A row written elsewhere would stay invisible for the whole cache lifetime.</summary>
    [Fact]
    public void Every_write_of_a_configuration_key_goes_through_the_service()
    {
        var root = SourceRoot();
        var names = ConfigurationKeys.Select(k => $@"SystemSettingKeys\.{k}\b").ToList();
        var values = ConfigurationKeys
            .Select(k => (string)typeof(SystemSettingKeys).GetField(k)!.GetRawConstantValue()!)
            .Select(v => $"\"{Regex.Escape(v)}\"");
        var keyPattern = new Regex(string.Join("|", names.Concat(values)), RegexOptions.Compiled);
        var rowAccess = new Regex(@"\bSystemSettings\b", RegexOptions.Compiled);

        var sep = Path.DirectorySeparatorChar;
        var offenders = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{sep}bin{sep}") && !f.Contains($"{sep}obj{sep}") && !f.Contains($"{sep}Migrations{sep}"))
            .Where(f => Path.GetFileName(f) != "SystemSettingService.cs")
            .Select(f => (File: f, Text: File.ReadAllText(f)))
            .Where(x => rowAccess.IsMatch(x.Text) && keyPattern.IsMatch(x.Text))
            .Select(x => Path.GetRelativePath(root, x.File))
            .ToList();

        Assert.True(offenders.Count == 0,
            "Konfigurationsschlüssel außerhalb von SystemSettingService geschrieben: " + string.Join(", ", offenders));
    }

    private static string SourceRoot([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    public void Dispose()
    {
        foreach (var root in _tempRoots)
        {
            try
            {
                Directory.Delete(root, recursive: true);
            }
            catch (IOException)
            {
                /* ignore */
            }
        }
    }
}
