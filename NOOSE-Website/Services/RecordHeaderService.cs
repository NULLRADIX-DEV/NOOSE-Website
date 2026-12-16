using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Models.Abductions;
using NOOSE_Website.Models.Common;

namespace NOOSE_Website.Services;

public sealed class RecordHeaderService(
    ITagService tags, IWatchlistService watchlist, IChannelShareService shares, IAbductionService abductions,
    IDbContextFactory<AppDbContext> dbFactory, RecordOpenOptions options) : IRecordHeaderService
{
    private readonly SemaphoreSlim _gate = new(Math.Max(1, options.MaxConcurrency));

    public async Task<RecordHeaderState> GetAsync(
        string entityType, string entityId, ClaimsPrincipal viewer, CancellationToken cancellationToken = default)
    {
        if (!await IsVisibleAsync(entityType, entityId, viewer, cancellationToken))
        {
            return RecordHeaderState.Empty;
        }
        var partner = viewer.IsPartner();
        var tagRows = partner
            ? Task.FromResult<IReadOnlyList<Tag>>([])
            : Gated(async () => (IReadOnlyList<Tag>)await tags.GetForRecordAsync(entityType, entityId, cancellationToken), cancellationToken);
        var compromises = Gated(async () => (IReadOnlyList<CompromisedRecord>)await abductions.GetActiveForTargetAsync(entityType, entityId, cancellationToken), cancellationToken);
        var followed = partner
            ? Task.FromResult(false)
            : Gated(() => watchlist.IsFollowedAsync(entityType, entityId, viewer, cancellationToken), cancellationToken);
        var channels = partner
            ? Task.FromResult<IReadOnlyList<ShareChannel>>([])
            : Gated(() => shares.GetChannelsAsync(viewer, cancellationToken), cancellationToken);
        await Task.WhenAll(tagRows, compromises, followed, channels);
        return new RecordHeaderState(await tagRows, await followed, await channels, await compromises);
    }

    public async Task<bool> IsFollowedAsync(
        string entityType, string entityId, ClaimsPrincipal viewer, CancellationToken cancellationToken = default)
    {
        // the same viewers FollowButton shows nothing to; no read for them at all
        if (!viewer.MayWrite())
        {
            return false;
        }
        try
        {
            // inside the try: the access-log row is already written, so a fault here must not fail phase 1
            return await IsVisibleAsync(entityType, entityId, viewer, cancellationToken)
                && await watchlist.IsFollowedAsync(entityType, entityId, viewer, cancellationToken);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            /* best effort */
            return false;
        }
    }

    public async Task<bool> HasShareChannelsAsync(ClaimsPrincipal viewer, CancellationToken cancellationToken = default)
    {
        if (viewer.IsPartner())
        {
            return false;
        }
        try
        {
            return (await shares.GetChannelsAsync(viewer, cancellationToken)).Count > 0;
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            /* best effort */
            return false;
        }
    }

    private async Task<bool> IsVisibleAsync(string entityType, string entityId, ClaimsPrincipal viewer, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await Visibility.IsRecordVisibleAsync(db, entityType, entityId, ViewerScope.From(viewer), cancellationToken);
    }

    private async Task<T> Gated<T>(Func<Task<T>> step, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            return await step();
        }
        finally
        {
            _gate.Release();
        }
    }
}
