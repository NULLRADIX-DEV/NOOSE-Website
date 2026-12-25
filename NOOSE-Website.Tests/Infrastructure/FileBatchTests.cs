using Microsoft.AspNetCore.Components.Forms;
using NOOSE_Website.Infrastructure.Storage;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>One bad file never costs the others.</summary>
public sealed class FileBatchTests
{
    [Fact]
    public async Task Send_DeliversEveryFileInOrder()
    {
        var arrived = new List<(string Name, byte[] Bytes)>();
        var started = new List<int>();

        var failures = await FileBatch.SendAsync([Good("a.pdf", 1), Good("b.pdf", 2), Good("c.pdf", 3)], 10, started.Add,
            (file, content) =>
            {
                arrived.Add((file.Name, ((MemoryStream)content).ToArray()));
                return Task.CompletedTask;
            });

        Assert.Empty(failures);
        Assert.Equal(["a.pdf", "b.pdf", "c.pdf"], arrived.Select(a => a.Name));
        Assert.Equal(new byte[] { 1, 2, 3 }, arrived.SelectMany(a => a.Bytes));
        Assert.Equal(new[] { 0, 1, 2 }, started);
    }

    [Fact]
    public async Task Send_NamesAnUnreadableFileAndKeepsGoing()
    {
        var arrived = new List<string>();

        var failures = await FileBatch.SendAsync([Good("a.pdf", 1), new UnreadableFile("b.pdf"), Good("c.pdf", 3)], 10, _ => { },
            (file, _) =>
            {
                arrived.Add(file.Name);
                return Task.CompletedTask;
            });

        Assert.Equal(new[] { "a.pdf", "c.pdf" }, arrived);
        var failure = Assert.Single(failures);
        Assert.Equal("b.pdf", failure.File.Name);
        Assert.Equal(FileBatch.Unreadable, failure.Message);
    }

    [Fact]
    public async Task Send_ShowsOwnRefusalsButNoFrameworkText()
    {
        var refusals = new Dictionary<string, Exception>
        {
            ["a.pdf"] = new InvalidOperationException("Bitte einen Titel angeben."),
            ["b.pdf"] = new InvalidOperationException("transient failure", new TimeoutException()),
            ["c.pdf"] = new UnauthorizedAccessException("Access to the path is denied.", new IOException()),
            ["d.pdf"] = new IOException("disk full"),
        };

        var failures = await FileBatch.SendAsync(refusals.Keys.Select(name => Good(name, 1)).ToList(), 10, _ => { },
            (file, _) => Task.FromException(refusals[file.Name]));

        Assert.Equal(["Bitte einen Titel angeben.", FileBatch.NotSaved, FileBatch.NotSaved, FileBatch.NotSaved],
            failures.Select(f => f.Message));
    }

    [Fact]
    public async Task Send_OpensTheNextFileOnlyAfterThePreviousArrived()
    {
        var gate = new TaskCompletionSource();
        var started = new List<int>();

        var run = FileBatch.SendAsync([Good("a.pdf", 1), Good("b.pdf", 2)], 10, started.Add, (_, _) => gate.Task);
        Assert.Equal(new[] { 0 }, started);

        gate.SetResult();
        await run;
        Assert.Equal(new[] { 0, 1 }, started);
    }

    [Fact]
    public async Task Send_StopsOnceCancelled()
    {
        using var gone = new CancellationTokenSource();
        var arrived = 0;

        await FileBatch.SendAsync([Good("a.pdf", 1), Good("b.pdf", 2)], 10, _ => { },
            (_, _) =>
            {
                arrived++;
                gone.Cancel();
                return Task.CompletedTask;
            }, gone.Token);

        Assert.Equal(1, arrived);
    }

    private static IBrowserFile Good(string name, byte content) => new PastedBrowserFile([content], name, "application/pdf");

    private sealed class UnreadableFile(string name) : IBrowserFile
    {
        public string Name => name;
        public DateTimeOffset LastModified => DateTimeOffset.UnixEpoch;
        public long Size => 1;
        public string ContentType => "application/pdf";

        public Stream OpenReadStream(long maxAllowedSize = 512000, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("input is gone");
    }
}
