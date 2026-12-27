using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.MissingEpisodesCounter.Counting;
using Jellyfin.Plugin.MissingEpisodesCounter.Web;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.MissingEpisodesCounter.Controllers;

/// <summary>
/// What the script in the web interface needs: itself, and the counts.
/// </summary>
[ApiController]
[Route(ClientScript.Route)]
public sealed class MissingEpisodesCounterController : ControllerBase
{
    /// <summary>
    /// More ids than this are refused. The script sends fewer, because the server does not accept
    /// request lines over 8 KB.
    /// </summary>
    internal const int MaxIds = 200;

    private readonly ILibraryManager _libraryManager;
    private readonly IUserManager _userManager;

    /// <summary>
    /// Initializes a new instance of the <see cref="MissingEpisodesCounterController"/> class.
    /// </summary>
    /// <param name="libraryManager">Instance of the <see cref="ILibraryManager"/> interface.</param>
    /// <param name="userManager">Instance of the <see cref="IUserManager"/> interface.</param>
    public MissingEpisodesCounterController(ILibraryManager libraryManager, IUserManager userManager)
    {
        _libraryManager = libraryManager;
        _userManager = userManager;
    }

    /// <summary>
    /// Counts the unwatched episodes of seasons and series.
    /// </summary>
    /// <param name="ids">The ids of the seasons and series, separated by commas. Other items are left out of the answer.</param>
    /// <param name="userId">The user to count for. Only an administrator or an API key may name another one than itself.</param>
    /// <response code="200">The counts.</response>
    /// <response code="400">An id is not valid, there are too many, or there is no user to count for.</response>
    /// <response code="403">The user may not ask for another one.</response>
    /// <returns>A <see cref="TileCounts"/>.</returns>
    [HttpGet("Counts")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public ActionResult<TileCounts> GetCounts([FromQuery, Required] string ids, [FromQuery] Guid? userId)
    {
        var parts = ids.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length > MaxIds)
        {
            return BadRequest($"More than {MaxIds} ids.");
        }

        var itemIds = new HashSet<Guid>();
        foreach (var part in parts)
        {
            if (!Guid.TryParse(part, out var id))
            {
                return BadRequest("An id is not valid.");
            }

            itemIds.Add(id);
        }

        // The names of the claims are Jellyfin's (InternalClaimTypes.cs, v12.4), which it does not publish as a package.
        _ = Guid.TryParse(User.FindFirst("Jellyfin-UserId")?.Value, out var ownId);
        if (userId is { } other && other != ownId && !User.IsInRole("Administrator") && User.FindFirst("Jellyfin-IsApiKey")?.Value != bool.TrueString)
        {
            return Forbid();
        }

        var user = _userManager.GetUserById(userId ?? ownId);
        if (user is null)
        {
            return BadRequest("There is no user to count for.");
        }

        return user.DisplayMissingEpisodes
            ? new TileCounts(true, Count(itemIds, user))
            : new TileCounts(false, []);
    }

    /// <summary>
    /// Gets the script. The page asks for it before anybody has signed in.
    /// </summary>
    /// <response code="200">The script.</response>
    /// <returns>A JavaScript file.</returns>
    [HttpGet(ClientScript.FileName)]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult GetClientScript()
    {
        // For good: the address contains a hash of the content (ClientScript.Tag).
        Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        return File(HttpContext.RequestServices.GetRequiredService<ClientScript>().Content, "text/javascript; charset=utf-8");
    }

    private List<TileCount> Count(IEnumerable<Guid> ids, User user)
    {
        var tiles = new List<(Guid Id, EpisodeTile Tile)>();
        foreach (var id in ids)
        {
            // Null for an item this user may not see.
            if (_libraryManager.GetItemById<BaseItem>(id, user) is { } item && EpisodeTile.Of(item) is { } tile)
            {
                tiles.Add((id, tile));
            }
        }

        if (tiles.Count == 0)
        {
            return [];
        }

        var counter = HttpContext.RequestServices.GetRequiredService<MissingEpisodeCounter>();
        var seriesKeys = tiles.ConvertAll(entry => entry.Tile.SeriesKey);
        var missing = counter.CountUnwatchedMissing(seriesKeys, user);
        var extraFiles = counter.CountUnwatchedExtraFiles(seriesKeys, user);

        // Jellyfin's own number, so a tile without extra files keeps exactly that one. Folders
        // without any episode file are left out of this answer.
        var files = _libraryManager.GetPlayedAndTotalCountBatch(tiles.ConvertAll(entry => entry.Id), user);
        return tiles.ConvertAll(entry =>
        {
            var (played, total) = files.GetValueOrDefault(entry.Id);
            var unwatched = total - played;
            var extra = Math.Min(extraFiles.For(entry.Tile), unwatched);
            return new TileCount(entry.Id, unwatched - extra, missing.For(entry.Tile), extra);
        });
    }
}
