using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations;
using Jellyfin.Database.Implementations.Entities;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Jellyfin.Plugin.MissingEpisodesCounter.Counting;

/// <summary>
/// Reads the missing episodes of some series from Jellyfin's database and counts the unwatched ones.
/// </summary>
/// <remarks>
/// <para>
/// From the database rather than through <c>ILibraryManager</c>, for two reasons. A page shows a
/// hundred series, and the library manager would need a query and a set of full items for each of
/// them. And it depends on <c>IUserDataManager</c>, which this plugin wraps and which would then
/// depend on it.
/// </para>
/// <para>
/// The database is no contract with plugins. If a later Jellyfin changes it, the count throws, and
/// the callers answer with what Jellyfin says itself.
/// </para>
/// </remarks>
/// <param name="contextFactory">Opens Jellyfin's database.</param>
/// <param name="itemTypeLookup">Knows the name an episode has in the database.</param>
/// <param name="queryHelpers">Applies the user's access rights to a query.</param>
internal sealed class MissingEpisodeCounter(
    IDbContextFactory<JellyfinDbContext> contextFactory,
    IItemTypeLookup itemTypeLookup,
    IItemQueryHelpers queryHelpers)
{
    private const string LastNumberProperty = nameof(MediaBrowser.Controller.Entities.TV.Episode.IndexNumberEnd);

    /// <summary>
    /// Counts the unwatched missing episodes of some series.
    /// </summary>
    /// <param name="seriesKeys">The presentation keys of the series.</param>
    /// <param name="user">The user whose watched state and access rights apply.</param>
    /// <returns>The counts.</returns>
    public MissingEpisodeCounts CountUnwatched(IEnumerable<string> seriesKeys, User user)
    {
        var requested = seriesKeys.Distinct(StringComparer.Ordinal).ToArray();
        if (requested.Length == 0)
        {
            return MissingEpisodeCounts.None;
        }

        var episodeType = itemTypeLookup.BaseItemKindNames[BaseItemKind.Episode];
        using var context = contextFactory.CreateDbContext();

        // The access filter is the one Jellyfin applies to the episodes it counts itself.
        var missingItems = queryHelpers.ApplyAccessFiltering(
            context,
            EpisodesOf(context, episodeType, requested).Where(e => e.IsVirtualItem),
            new InternalItemsQuery(user));

        var userId = user.Id;
        var missing = missingItems
            .Select(e => new MissingEpisode(
                e.Id,
                e.SeriesPresentationUniqueKey!,
                e.ParentIndexNumber!.Value,
                e.IndexNumber!.Value,
                e.UserData!.Any(u => u.UserId == userId && u.Played)))
            .ToList();

        // Everything below only has to look at series that would otherwise be counted.
        var affected = missing.Where(e => !e.Watched).Select(e => e.SeriesKey).Distinct(StringComparer.Ordinal).ToArray();
        if (affected.Length == 0)
        {
            return MissingEpisodeCounts.None;
        }

        // Without the access filter: a file that is there is there, and an alternate version can be
        // the one that covers a second number.
        var availableItems = EpisodesOf(context, episodeType, affected).Where(e => !e.IsVirtualItem);
        var available = availableItems
            .Select(e => new
            {
                e.Id,
                SeriesKey = e.SeriesPresentationUniqueKey!,
                Season = e.ParentIndexNumber!.Value,
                Number = e.IndexNumber!.Value,

                // The last number of a double episode has no column of its own.
                Data = EF.Functions.Like(e.Data!, "%\"" + LastNumberProperty + "\":%") ? e.Data : null
            })
            .AsEnumerable()
            .Select(e => new AvailableEpisode(e.Id, e.SeriesKey, e.Season, e.Number, ReadLastNumber(e.Data) ?? e.Number))
            .ToList();

        var missingIds = ProviderIdsOf(context, EpisodesOf(context, episodeType, affected).Where(e => e.IsVirtualItem));
        var availableIds = ProviderIdsOf(context, availableItems);

        return MissingEpisodeRules.CountUnwatched(missing, available, missingIds, availableIds);
    }

    private static IQueryable<BaseItemEntity> EpisodesOf(JellyfinDbContext context, string episodeType, string[] seriesKeys)
    {
        // Type, series key, folder and virtual are the columns of one index (BaseItemConfiguration, v12.4).
        return context.BaseItems
            .AsNoTracking()
            .Where(e => e.Type == episodeType
                && seriesKeys.Contains(e.SeriesPresentationUniqueKey!)
                && !e.IsFolder
                && e.ParentIndexNumber != null
                && e.IndexNumber != null);
    }

    private static List<EpisodeProviderId> ProviderIdsOf(JellyfinDbContext context, IQueryable<BaseItemEntity> episodes)
    {
        return episodes
            .Join(context.BaseItemProviders.AsNoTracking(), e => e.Id, p => p.ItemId, (e, p) => new EpisodeProviderId(p.ItemId, p.ProviderId, p.ProviderValue))
            .ToList();
    }

    private static int? ReadLastNumber(string? data)
    {
        if (data is null)
        {
            return null;
        }

        using var document = JsonDocument.Parse(data);
        return document.RootElement.TryGetProperty(LastNumberProperty, out var value) && value.TryGetInt32(out var number)
            ? number
            : null;
    }
}
