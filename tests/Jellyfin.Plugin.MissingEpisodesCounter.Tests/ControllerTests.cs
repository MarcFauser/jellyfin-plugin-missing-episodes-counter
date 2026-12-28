using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Text;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.MissingEpisodesCounter.Controllers;
using Jellyfin.Plugin.MissingEpisodesCounter.Web;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Jellyfin.Plugin.MissingEpisodesCounter.Tests;

/// <summary>
/// The answers for the script in the web interface.
/// </summary>
public sealed class ControllerTests : IDisposable
{
    private readonly TestLibrary _library = new();
    private readonly Dictionary<Guid, BaseItem> _items = [];
    private readonly Dictionary<Guid, (int Played, int Total)> _files = [];

    public void Dispose() => _library.Dispose();

    /// <summary>A series with 8 watched and 6 announced episodes.</summary>
    [Fact]
    public void AnnouncedEpisodesAreAllThatIsLeft()
    {
        for (var number = 1; number <= 6; number++)
        {
            _library.AddMissing("show", 2, number);
        }

        var series = Add(TestLibrary.Series("show"), played: 8, total: 8);

        Assert.Equal([new TileCount(series, 0, 6, 0)], Ask(series.ToString("N")).Value!.Tiles);
    }

    [Fact]
    public void FilesAndMissingEpisodesAreCountedSeparately()
    {
        _library.AddFile("show", 1, 1);
        _library.AddMissing("show", 1, 2);
        _library.AddMissing("show", 1, 3);
        var season = Add(TestLibrary.Season("show", 1), played: 4, total: 24);
        var emptySeason = Add(TestLibrary.Season("show", 2));

        var answer = Ask($"{season:N}, {emptySeason:D}").Value!;

        Assert.True(answer.Enabled);
        Assert.Equal([new TileCount(season, 20, 2, 0), new TileCount(emptySeason, 0, 0, 0)], answer.Tiles);
    }

    /// <summary>Season 1 is there in 4K and in 1080p, with one episode missing in both.</summary>
    [Fact]
    public void AnEpisodeInTwoVersionsCountsOnce()
    {
        for (var number = 1; number <= 9; number++)
        {
            _library.AddFile("show", 1, number);
            _library.AddFile("show", 1, number);
        }

        _library.AddMissing("show", 1, 10);
        _library.AddMissing("show", 1, 10);
        var series = Add(TestLibrary.Series("show"), played: 0, total: 18);

        Assert.Equal([new TileCount(series, 9, 1, 9)], Ask(series.ToString("N")).Value!.Tiles);
    }

    [Fact]
    public void NothingIsLeftWhenOneVersionIsWatched()
    {
        _library.AddFile("show", 1, 1, watchedBy: _library.User);
        _library.AddFile("show", 1, 1);
        var season = Add(TestLibrary.Season("show", 1), played: 1, total: 2);

        Assert.Equal([new TileCount(season, 0, 0, 1)], Ask(season.ToString("N")).Value!.Tiles);
    }

    /// <summary>Jellyfin counts at another moment, and something can have been watched in between.</summary>
    [Fact]
    public void TheNumberNeverDropsBelowZero()
    {
        _library.AddFile("show", 1, 1);
        _library.AddFile("show", 1, 1);
        var season = Add(TestLibrary.Season("show", 1), played: 2, total: 2);

        Assert.Equal([new TileCount(season, 0, 0, 0)], Ask(season.ToString("N")).Value!.Tiles);
    }

    [Fact]
    public void OtherItemsAndUnknownIdsAreLeftOut()
    {
        var movie = Add(new MediaBrowser.Controller.Entities.Movies.Movie { Id = Guid.NewGuid() });

        Assert.Empty(Ask($"{movie:N},{Guid.NewGuid():N}").Value!.Tiles);
    }

    [Fact]
    public void ForAUserWhoHidesMissingEpisodesNoneIsMissing()
    {
        _library.User.DisplayMissingEpisodes = false;
        _library.AddMissing("show", 1, 1);
        var series = Add(TestLibrary.Series("show"), played: 1, total: 5);

        var answer = Ask(series.ToString("N")).Value!;

        Assert.False(answer.Enabled);
        Assert.Equal([new TileCount(series, 4, 0, 0)], answer.Tiles);
    }

    [Fact]
    public void AnEpisodeCountsOnceForAUserWhoHidesMissingEpisodesToo()
    {
        _library.User.DisplayMissingEpisodes = false;
        _library.AddFile("show", 1, 1);
        _library.AddFile("show", 1, 1);
        _library.AddMissing("show", 1, 2);
        var season = Add(TestLibrary.Season("show", 1), played: 0, total: 2);

        Assert.Equal([new TileCount(season, 1, 0, 1)], Ask(season.ToString("N")).Value!.Tiles);
    }

    [Fact]
    public void InvalidRequestsAreRefused()
    {
        Assert.IsType<BadRequestObjectResult>(Ask("nonsense").Result);
        Assert.IsType<BadRequestObjectResult>(Ask(string.Join(',', Enumerable.Repeat(Guid.NewGuid(), MissingEpisodesCounterController.MaxIds + 1))).Result);
        Assert.IsType<BadRequestObjectResult>(Ask(Guid.NewGuid().ToString("N"), signedInAs: null).Result);
    }

    [Fact]
    public void OnlyAnAdministratorOrAnApiKeyMayAskForSomebodyElse()
    {
        var id = Guid.NewGuid().ToString("N");
        var other = _library.OtherUser.Id;

        Assert.IsType<ForbidResult>(Ask(id, forUser: other).Result);
        Assert.NotNull(Ask(id, forUser: _library.User.Id).Value);
        Assert.NotNull(Ask(id, forUser: other, claims: new Claim(ClaimTypes.Role, "Administrator")).Value);
        Assert.NotNull(Ask(id, signedInAs: null, forUser: other, claims: new Claim("Jellyfin-IsApiKey", "True")).Value);
    }

    [Fact]
    public void TheScriptComesAsItIsInTheAssembly()
    {
        var controller = Controller([]);

        var file = Assert.IsType<FileContentResult>(controller.GetClientScript());

        Assert.StartsWith("text/javascript", file.ContentType, StringComparison.Ordinal);
        Assert.Contains("MissingEpisodesCounter/Counts", Encoding.UTF8.GetString(file.FileContents), StringComparison.Ordinal);
        Assert.Contains("immutable", controller.Response.Headers.CacheControl.ToString(), StringComparison.Ordinal);
    }

    private Guid Add(BaseItem item, int played = 0, int total = 0)
    {
        _items.Add(item.Id, item);
        if (total > 0)
        {
            _files.Add(item.Id, (played, total));
        }

        return item.Id;
    }

    private ActionResult<TileCounts> Ask(string ids, Guid? forUser = null, params Claim[] claims)
        => Ask(ids, _library.User, forUser, claims);

    private ActionResult<TileCounts> Ask(string ids, User? signedInAs, Guid? forUser = null, params Claim[] claims)
        => Controller([new Claim("Jellyfin-UserId", signedInAs?.Id.ToString("N") ?? string.Empty), .. claims]).GetCounts(ids, forUser);

    private MissingEpisodesCounterController Controller(Claim[] claims)
    {
        var libraryManager = Fake.Of<ILibraryManager>(
            (nameof(ILibraryManager.GetItemById), args => _items.GetValueOrDefault((Guid)args[0]!)),
            (nameof(ILibraryManager.GetPlayedAndTotalCountBatch), args => ((IReadOnlyList<Guid>)args[0]!)
                .Where(_files.ContainsKey)
                .ToDictionary(id => id, id => _files[id])));
        var userManager = Fake.Of<IUserManager>(
            (nameof(IUserManager.GetUserById), args => new[] { _library.User, _library.OtherUser }.FirstOrDefault(user => user.Id == (Guid)args[0]!)));

        return new MissingEpisodesCounterController(libraryManager, userManager)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test")),
                    RequestServices = new ServiceCollection()
                        .AddSingleton(_library.Counter)
                        .AddSingleton<ClientScript>()
                        .BuildServiceProvider()
                }
            }
        };
    }
}
