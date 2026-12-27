using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.MissingEpisodesCounter.Counting;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Model.Dto;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.MissingEpisodesCounter.Server;

/// <summary>
/// Takes the check mark off seasons and series that still have an unwatched missing episode.
/// </summary>
/// <remarks>
/// <para>
/// Jellyfin counts only episodes with a file. When there are none it sets <c>Played = true</c>
/// (<c>Folder.cs</c>, v12.4, line 2079), and when all of those are watched it reports 100 percent.
/// Clients show the check mark for either of the two, so both have to go. The percentage is left
/// out rather than recalculated, which is what Jellyfin itself does where it has nothing to count.
/// </para>
/// <para>
/// Only answers that carry a check mark are looked at. The count of unwatched episodes stays
/// Jellyfin's own, for the apps that cannot tell missing ones apart.
/// </para>
/// <para>
/// Nothing here may throw: these answers make up every library page. The work sits in methods that
/// are not inlined, because a member that a later Jellyfin no longer has is reported when the
/// method using it is compiled, which is outside of any try block inside that same method.
/// </para>
/// </remarks>
/// <param name="counter">Counts the missing episodes.</param>
/// <param name="logger">Takes note of a failed count.</param>
internal sealed class CheckMarkCorrector(MissingEpisodeCounter counter, ILogger<CheckMarkCorrector> logger)
{
    /// <summary>
    /// Corrects the user data of one item.
    /// </summary>
    /// <param name="user">The user the data is for.</param>
    /// <param name="item">The item.</param>
    /// <param name="data">The item's user data, as Jellyfin made it.</param>
    public void Correct(User? user, BaseItem item, UserItemDataDto? data)
    {
        try
        {
            if (user is not null && HasCheckMark(data))
            {
                CorrectAll(user, [(item, data!)]);
            }
        }
        catch (Exception ex)
        {
            LogFailure(ex);
        }
    }

    /// <summary>
    /// Corrects the user data of a list, with one count for all of it.
    /// </summary>
    /// <param name="user">The user the list is for.</param>
    /// <param name="items">The items that were asked for.</param>
    /// <param name="dtos">What Jellyfin made of them. Items the user may not see are missing in it.</param>
    public void Correct(User? user, IReadOnlyList<BaseItem> items, IReadOnlyList<BaseItemDto> dtos)
    {
        try
        {
            if (user is not null)
            {
                CorrectList(user, items, dtos);
            }
        }
        catch (Exception ex)
        {
            LogFailure(ex);
        }
    }

    private static bool HasCheckMark(UserItemDataDto? data) => data is not null && (data.Played || data.PlayedPercentage >= 100);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void CorrectList(User user, IReadOnlyList<BaseItem> items, IReadOnlyList<BaseItemDto> dtos)
    {
        if (!user.DisplayMissingEpisodes)
        {
            return;
        }

        var checkedDtos = dtos.Where(dto => HasCheckMark(dto.UserData)).ToList();
        if (checkedDtos.Count == 0)
        {
            return;
        }

        var itemsById = items.Where(item => EpisodeTile.IsTile(item)).DistinctBy(item => item.Id).ToDictionary(item => item.Id);
        CorrectAll(user, checkedDtos
            .Where(dto => itemsById.ContainsKey(dto.Id))
            .Select(dto => (itemsById[dto.Id], dto.UserData!))
            .ToList());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void CorrectAll(User user, IReadOnlyList<(BaseItem Item, UserItemDataDto Data)> candidates)
    {
        if (!user.DisplayMissingEpisodes)
        {
            return;
        }

        var tiles = new List<(EpisodeTile Tile, UserItemDataDto Data)>();
        foreach (var (item, data) in candidates)
        {
            if (EpisodeTile.Of(item) is { } tile)
            {
                tiles.Add((tile, data));
            }
        }

        if (tiles.Count == 0)
        {
            return;
        }

        var missing = counter.CountUnwatchedMissing(tiles.Select(entry => entry.Tile.SeriesKey), user);
        foreach (var (tile, data) in tiles)
        {
            if (missing.For(tile) > 0)
            {
                data.Played = false;
                data.PlayedPercentage = null;
            }
        }
    }

    private void LogFailure(Exception ex)
        => logger.LogError(ex, "Could not count the missing episodes. Jellyfin's own check marks are shown instead.");
}
