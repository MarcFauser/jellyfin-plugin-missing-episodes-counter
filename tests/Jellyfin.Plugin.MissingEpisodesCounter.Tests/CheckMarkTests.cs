using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Database.Implementations;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.MissingEpisodesCounter.Counting;
using Jellyfin.Plugin.MissingEpisodesCounter.Server;
using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Persistence;
using MediaBrowser.Model.Dto;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Jellyfin.Plugin.MissingEpisodesCounter.Tests;

/// <summary>
/// The server half: which check marks go away, and that nothing else changes.
/// </summary>
public sealed class CheckMarkTests : IDisposable
{
    private readonly TestLibrary _library = new();
    private readonly CollectingLogger<CheckMarkCorrector> _log = new();

    public void Dispose() => _library.Dispose();

    /// <summary>What Jellyfin says about a season without a single file.</summary>
    [Fact]
    public void ASeasonOfOnlyMissingEpisodesIsNotWatched()
    {
        _library.AddMissing("show", 1, 1);
        var data = new UserItemDataDto { Key = "k", Played = true, UnplayedItemCount = 0 };

        var dto = Assert.Single(List([(TestLibrary.Season("show", 1), data)]));

        Assert.False(dto.UserData.Played);
        Assert.Null(dto.UserData.PlayedPercentage);
        Assert.Equal(0, dto.UserData.UnplayedItemCount);
    }

    /// <summary>Clients show the check mark for 100 percent as well, so the percentage has to go too.</summary>
    [Fact]
    public void ASeriesWithEveryFileWatchedAndMoreAnnouncedIsNotWatched()
    {
        _library.AddFile("show", 1, 8);
        _library.AddMissing("show", 2, 1);
        var data = new UserItemDataDto { Key = "k", Played = true, PlayedPercentage = 100, UnplayedItemCount = 0 };

        var dto = Assert.Single(List([(TestLibrary.Series("show"), data)]));

        Assert.False(dto.UserData.Played);
        Assert.Null(dto.UserData.PlayedPercentage);
    }

    [Fact]
    public void TheCheckMarkStaysWhenEverythingIsWatched()
    {
        _library.AddFile("show", 1, 1);
        _library.AddMissing("show", 1, 2, watchedBy: _library.User);
        var data = new UserItemDataDto { Key = "k", Played = true, PlayedPercentage = 100 };

        var dto = Assert.Single(List([(TestLibrary.Season("show", 1), data)]));

        Assert.True(dto.UserData.Played);
        Assert.Equal(100, dto.UserData.PlayedPercentage);
    }

    [Fact]
    public void WithoutACheckMarkNothingIsCounted()
    {
        _library.AddMissing("show", 1, 2);
        var data = new UserItemDataDto { Key = "k", Played = false, PlayedPercentage = 50, UnplayedItemCount = 1 };

        var dto = Assert.Single(List([(TestLibrary.Season("show", 1), data)]));

        Assert.Equal(50, dto.UserData.PlayedPercentage);
        Assert.Equal(1, dto.UserData.UnplayedItemCount);
        Assert.Equal(0, _library.Opened);
    }

    [Fact]
    public void ForAUserWhoHidesMissingEpisodesNothingChanges()
    {
        _library.AddMissing("show", 1, 1);
        _library.User.DisplayMissingEpisodes = false;
        var season = TestLibrary.Season("show", 1);

        var dto = Assert.Single(List([(season, new UserItemDataDto { Key = "k", Played = true })]));

        Assert.True(dto.UserData.Played);
        Assert.True(UserData(season, new UserItemDataDto { Key = "k", Played = true })!.Played);
        Assert.Equal(0, _library.Opened);
    }

    [Fact]
    public void AListNeedsOneCountAndCorrectsOnlyWhatItConcerns()
    {
        _library.AddMissing("show", 1, 1);
        _library.AddFile("complete", 1, 1);
        var movie = new MediaBrowser.Controller.Entities.Movies.Movie { Id = Guid.NewGuid() };

        var dtos = List(
        [
            (TestLibrary.Series("show"), new UserItemDataDto { Key = "k", Played = true }),
            (TestLibrary.Series("complete"), new UserItemDataDto { Key = "k", Played = true }),
            (movie, new UserItemDataDto { Key = "k", Played = true }),
            (TestLibrary.Season("show", 1), new UserItemDataDto { Key = "k", Played = true }),
            (TestLibrary.Season("show", 2), null)
        ]);

        Assert.Equal([false, true, true, false, null], dtos.Select(dto => dto.UserData?.Played));
        Assert.Equal(1, _library.Opened);
    }

    [Fact]
    public void AnItemTheUserMayNotSeeIsNoProblem()
    {
        _library.AddMissing("show", 1, 1);
        var hidden = TestLibrary.Season("hidden", 1);
        var season = TestLibrary.Season("show", 1);
        var dto = new BaseItemDto { Id = season.Id, UserData = new UserItemDataDto { Key = "k", Played = true } };
        var service = Service(_ => new[] { dto });

        service.GetBaseItemDtos([hidden, season], new DtoOptions(), _library.User);

        Assert.False(dto.UserData.Played);
        Assert.Empty(_log.Entries);
    }

    /// <summary>The answer to "mark as watched" and the live message after it.</summary>
    [Fact]
    public void TheCheckMarkDoesNotComeBackWithALiveMessage()
    {
        _library.AddMissing("show", 1, 2);

        var data = UserData(TestLibrary.Season("show", 1), new UserItemDataDto { Key = "k", Played = true, PlayedPercentage = 100 });

        Assert.False(data!.Played);
        Assert.Null(data.PlayedPercentage);
    }

    [Fact]
    public void ASingleItemIsCorrectedToo()
    {
        _library.AddMissing("show", 1, 1);
        var season = TestLibrary.Season("show", 1);
        var service = Service(_ => new BaseItemDto { Id = season.Id, UserData = new UserItemDataDto { Key = "k", Played = true } });

        Assert.False(service.GetBaseItemDto(season, new DtoOptions(), _library.User).UserData.Played);
        Assert.True(service.GetBaseItemDto(season, new DtoOptions()).UserData.Played);
    }

    [Fact]
    public void AFailedCountLeavesJellyfinsAnswerAndIsLogged()
    {
        var failing = new MissingEpisodeCounter(
            Fake.Of<IDbContextFactory<JellyfinDbContext>>(("CreateDbContext", _ => throw new InvalidOperationException("no such column"))),
            Fake.Of<IItemTypeLookup>(("get_BaseItemKindNames", _ => new Dictionary<Jellyfin.Data.Enums.BaseItemKind, string> { [Jellyfin.Data.Enums.BaseItemKind.Episode] = "x" })),
            Fake.Of<IItemQueryHelpers>());
        var corrector = new CheckMarkCorrector(failing, _log);
        var season = TestLibrary.Season("show", 1);
        var dto = new BaseItemDto { Id = season.Id, UserData = new UserItemDataDto { Key = "k", Played = true } };

        corrector.Correct(_library.User, season, dto.UserData);
        corrector.Correct(_library.User, [season], [dto]);

        Assert.True(dto.UserData.Played);
        Assert.Equal(2, _log.Entries.Count);
        Assert.All(_log.Entries, entry => Assert.Equal((LogLevel.Error, "no such column"), (entry.Level, entry.Exception?.Message)));
    }

    [Fact]
    public void EventsReachJellyfinsOwnService()
    {
        EventHandler<UserDataSaveEventArgs>? subscribed = null;
        var original = Fake.Of<IUserDataManager>(
            ("add_UserDataSaved", args => subscribed += (EventHandler<UserDataSaveEventArgs>)args[0]!),
            ("remove_UserDataSaved", args => subscribed -= (EventHandler<UserDataSaveEventArgs>)args[0]!));
        var manager = new UserDataManagerDecorator(original, Corrector());
        var calls = 0;
        EventHandler<UserDataSaveEventArgs> handler = (_, _) => calls++;

        manager.UserDataSaved += handler;
        subscribed!(this, new UserDataSaveEventArgs());
        manager.UserDataSaved -= handler;

        Assert.Equal(1, calls);
        Assert.Null(subscribed);
    }

    private CheckMarkCorrector Corrector() => new(_library.Counter, _log);

    private DtoServiceDecorator Service(Func<object?[], object?> answer)
        => new(Fake.Of<IDtoService>((nameof(IDtoService.GetBaseItemDtos), answer), (nameof(IDtoService.GetBaseItemDto), answer)), Corrector());

    private IReadOnlyList<BaseItemDto> List((BaseItem Item, UserItemDataDto? Data)[] entries)
    {
        var dtos = entries.Select(entry => new BaseItemDto { Id = entry.Item.Id, UserData = entry.Data }).ToArray();
        return Service(_ => dtos).GetBaseItemDtos(entries.Select(entry => entry.Item).ToList(), new DtoOptions(), _library.User);
    }

    private UserItemDataDto? UserData(BaseItem item, UserItemDataDto data)
    {
        var original = Fake.Of<IUserDataManager>((nameof(IUserDataManager.GetUserDataDto), _ => data));
        return new UserDataManagerDecorator(original, Corrector()).GetUserDataDto(item, _library.User);
    }
}
