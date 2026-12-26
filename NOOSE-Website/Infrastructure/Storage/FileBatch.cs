using Microsoft.AspNetCore.Components.Forms;

namespace NOOSE_Website.Infrastructure.Storage;

/// <summary>Sends chosen files one by one and keeps the failed ones.</summary>
public static class FileBatch
{
    public const string Unreadable = "ließ sich nicht lesen. Wähle die Datei noch einmal aus.";
    public const string NotSaved = "ließ sich nicht speichern. Versuche es später noch einmal.";

    /// <summary>A file that did not arrive, with the text for the agent.</summary>
    public sealed record Failure(IBrowserFile File, string Message, Exception Cause);

    /// <summary>Call it while the file input is still on the page.</summary>
    public static async Task<List<Failure>> SendAsync(IReadOnlyList<IBrowserFile> files, long maxBytes,
        Action<int> starting, Func<IBrowserFile, Stream, Task> send, CancellationToken cancellationToken = default)
    {
        var failures = new List<Failure>();
        for (var i = 0; i < files.Count && !cancellationToken.IsCancellationRequested; i++)
        {
            var file = files[i];
            starting(i);
            // one at a time
            using var buffer = new MemoryStream();
            try
            {
                await using var stream = file.OpenReadStream(maxBytes, cancellationToken);
                await stream.CopyToAsync(buffer, cancellationToken);
            }
            catch (Exception ex)
            {
                failures.Add(new Failure(file, Unreadable, ex));
                continue;
            }

            buffer.Position = 0;
            try
            {
                await send(file, buffer);
            }
            catch (Exception ex)
            {
                // framework errors wrap
                var own = ex is InvalidOperationException or UnauthorizedAccessException && ex.InnerException is null;
                failures.Add(new Failure(file, own ? ex.Message : NotSaved, ex));
            }
        }
        return failures;
    }
}
