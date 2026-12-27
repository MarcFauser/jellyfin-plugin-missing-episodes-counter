using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.MissingEpisodesCounter.Counting;

/// <summary>
/// Decides how many files Jellyfin counts too many when a series has the same episode more than once,
/// for example in 4K and in 1080p.
/// </summary>
internal static class ExtraFileRules
{
    /// <summary>
    /// Counts the unwatched files that stand for no unwatched episode of their own.
    /// </summary>
    /// <remarks>
    /// An episode is watched as soon as one of its files is. Jellyfin sees the versions within one
    /// folder the same way (<c>DescendantQueryHelper.IsPlayedBy</c>, v12.4), but not those in
    /// different folders.
    /// </remarks>
    /// <param name="files">All files of the series, alternate versions included.</param>
    /// <returns>What has to be taken off Jellyfin's number of unwatched episodes.</returns>
    public static SeasonCounts Count(IReadOnlyCollection<EpisodeFile> files)
    {
        var watchedNumbers = files.Where(file => file.Watched).SelectMany(file => NumbersOf(file.Episode)).ToHashSet();
        var watchedThroughVersion = files.Where(file => file is { Watched: true, PrimaryVersion: not null }).Select(file => file.PrimaryVersion!.Value).ToHashSet();

        var bySeason = files
            .Where(file => file is { Counted: true, Watched: false } && !watchedThroughVersion.Contains(file.Episode.Id))
            .GroupBy(file => (file.Episode.SeriesKey, file.Episode.Season))
            .Select(season => (season.Key, Extra: season.Count() - CountEpisodes(season, watchedNumbers)))
            .Where(season => season.Extra > 0)
            .ToDictionary(season => season.Key, season => season.Extra);

        return new SeasonCounts(bySeason);
    }

    // A double episode counts once, as Jellyfin does it. It stands for its first number that has not
    // been watched in another file, so it does not count next to a single file of that number.
    private static int CountEpisodes(IEnumerable<EpisodeFile> unwatched, HashSet<(string SeriesKey, int Season, int Number)> watchedNumbers)
    {
        return unwatched
            .Select(file => NumbersOf(file.Episode).Where(number => !watchedNumbers.Contains(number)).Take(1))
            .SelectMany(number => number)
            .Distinct()
            .Count();
    }

    private static IEnumerable<(string SeriesKey, int Season, int Number)> NumbersOf(AvailableEpisode episode)
    {
        for (var number = episode.Number; number <= episode.LastNumber; number++)
        {
            yield return (episode.SeriesKey, episode.Season, number);
        }
    }
}
