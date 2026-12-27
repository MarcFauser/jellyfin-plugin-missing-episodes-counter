using System;
using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.MissingEpisodesCounter.Counting;

/// <summary>
/// Decides which of Jellyfin's entries for missing episodes count as unwatched.
/// </summary>
internal static class MissingEpisodeRules
{
    /// <summary>
    /// Counts the unwatched missing episodes per series and season.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>An episode counts once per number. A series spread over several folders has the same
    /// missing episode once in each of them.</item>
    /// <item>It counts as watched as soon as one of those entries is.</item>
    /// <item>It does not count when a file has its number, in any folder of the series. That includes
    /// the second half of a double episode.</item>
    /// <item>It does not count when a file of the same series is that very episode under another
    /// number, going by the id of an online database. The TheTVDB plugin creates such entries when
    /// the files are numbered in another order. An id is only trusted when
    /// it stands for one single number among the files, as in Jellyfin's own check for this
    /// (<c>SeriesMetadataService.GetPresentEpisodeIds</c>, v12.4): some releases carry one id for
    /// all of their episodes.</item>
    /// </list>
    /// </remarks>
    /// <param name="missing">The entries for missing episodes.</param>
    /// <param name="available">The episodes with a file, of the same series.</param>
    /// <param name="missingIds">The provider ids of <paramref name="missing"/>.</param>
    /// <param name="availableIds">The provider ids of <paramref name="available"/>.</param>
    /// <returns>The counts.</returns>
    public static MissingEpisodeCounts CountUnwatched(
        IReadOnlyCollection<MissingEpisode> missing,
        IReadOnlyCollection<AvailableEpisode> available,
        IEnumerable<EpisodeProviderId> missingIds,
        IEnumerable<EpisodeProviderId> availableIds)
    {
        var availableNumbers = new HashSet<(string SeriesKey, int Season, int Number)>();
        foreach (var episode in available)
        {
            for (var number = episode.Number; number <= episode.LastNumber; number++)
            {
                availableNumbers.Add((episode.SeriesKey, episode.Season, number));
            }
        }

        var presentElsewhere = FindPresentUnderAnotherNumber(missing, available, missingIds, availableIds);

        var bySeason = missing
            .GroupBy(episode => (episode.SeriesKey, episode.Season, episode.Number))
            .Where(entries => !availableNumbers.Contains(entries.Key)
                && !entries.Any(entry => entry.Watched || presentElsewhere.Contains(entry.Id)))
            .GroupBy(entries => (entries.Key.SeriesKey, entries.Key.Season))
            .ToDictionary(season => season.Key, season => season.Count());

        return new MissingEpisodeCounts(bySeason);
    }

    private static HashSet<Guid> FindPresentUnderAnotherNumber(
        IReadOnlyCollection<MissingEpisode> missing,
        IReadOnlyCollection<AvailableEpisode> available,
        IEnumerable<EpisodeProviderId> missingIds,
        IEnumerable<EpisodeProviderId> availableIds)
    {
        var availableById = available.ToDictionary(episode => episode.Id);
        var numbersByProviderId = new Dictionary<(string SeriesKey, string Provider, string Value), HashSet<(int Season, int Number)>>();
        foreach (var id in availableIds)
        {
            if (!string.IsNullOrWhiteSpace(id.Value) && availableById.TryGetValue(id.EpisodeId, out var episode))
            {
                var key = (episode.SeriesKey, id.Provider, id.Value);
                if (!numbersByProviderId.TryGetValue(key, out var numbers))
                {
                    numbersByProviderId[key] = numbers = [];
                }

                numbers.Add((episode.Season, episode.Number));
            }
        }

        var seriesByMissingId = missing.ToDictionary(episode => episode.Id, episode => episode.SeriesKey);
        return missingIds
            .Where(id => seriesByMissingId.TryGetValue(id.EpisodeId, out var seriesKey)
                && numbersByProviderId.TryGetValue((seriesKey, id.Provider, id.Value), out var numbers)
                && numbers.Count == 1)
            .Select(id => id.EpisodeId)
            .ToHashSet();
    }
}
