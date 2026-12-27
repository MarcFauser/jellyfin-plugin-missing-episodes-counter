using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations;
using Jellyfin.Database.Implementations.DbConfiguration;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Database.Implementations.Locking;
using Jellyfin.Plugin.MissingEpisodesCounter.Counting;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Jellyfin.Plugin.MissingEpisodesCounter.Tests;

/// <summary>
/// A library in an SQLite database with Jellyfin's own tables.
/// </summary>
internal sealed class TestLibrary : IDbContextFactory<JellyfinDbContext>, IDisposable
{
    private const string EpisodeType = "MediaBrowser.Controller.Entities.TV.Episode";

    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public TestLibrary()
    {
        _connection.Open();
        using var context = CreateDbContext();
        context.Database.EnsureCreated();
        context.Users.AddRange(User, OtherUser);
        context.SaveChanges();
    }

    public User User { get; } = new("viewer", "auth", "reset") { DisplayMissingEpisodes = true };

    public User OtherUser { get; } = new("other", "auth", "reset") { DisplayMissingEpisodes = true };

    /// <summary>Gets or sets an episode that the access filter hides.</summary>
    public Guid Hidden { get; set; }

    /// <summary>Gets the number of times the database was opened for a count.</summary>
    public int Opened { get; private set; }

    public MissingEpisodeCounter Counter => new(new CountingFactory(this), TypeLookup, QueryHelpers);

    private static IItemTypeLookup TypeLookup => Fake.Of<IItemTypeLookup>(
        ("get_BaseItemKindNames", _ => new Dictionary<BaseItemKind, string> { [BaseItemKind.Episode] = EpisodeType }));

    private IItemQueryHelpers QueryHelpers => Fake.Of<IItemQueryHelpers>(
        (nameof(IItemQueryHelpers.ApplyAccessFiltering), args => ((IQueryable<BaseItemEntity>)args[1]!).Where(e => e.Id != Hidden && e.PrimaryVersionId == null)));

    public static Series Series(string key) => new() { Id = Guid.NewGuid(), Name = key, PresentationUniqueKey = key };

    public static Season Season(string key, int? number) => new() { Id = Guid.NewGuid(), IndexNumber = number, SeriesPresentationUniqueKey = key };

    public JellyfinDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<JellyfinDbContext>().UseSqlite(_connection).Options;
        return new JellyfinDbContext(options, NullLogger<JellyfinDbContext>.Instance, new Provider(), new NoLockBehavior(NullLogger<NoLockBehavior>.Instance));
    }

    public Guid AddMissing(string series, int? season, int? number, string? tvdb = null, params User[] watchedBy)
        => Add(series, season, number, null, tvdb, true, null, watchedBy);

    public Guid AddFile(string series, int? season, int? number, int? lastNumber = null, string? tvdb = null, Guid? primaryVersion = null, params User[] watchedBy)
        => Add(series, season, number, lastNumber, tvdb, false, primaryVersion, watchedBy);

    public int Count(string series, int? season = null)
        => Counter.CountUnwatchedMissing([series], User).For(new EpisodeTile(series, season));

    public int CountExtraFiles(string series, int? season = null)
        => Counter.CountUnwatchedExtraFiles([series], User).For(new EpisodeTile(series, season));

    public void Dispose() => _connection.Dispose();

    private Guid Add(string series, int? season, int? number, int? lastNumber, string? tvdb, bool isVirtual, Guid? primaryVersion, User[] watchedBy)
    {
        var id = Guid.NewGuid();
        using var context = CreateDbContext();
        context.BaseItems.Add(new BaseItemEntity
        {
            Id = id,
            Type = EpisodeType,
            SeriesPresentationUniqueKey = series,
            ParentIndexNumber = season,
            IndexNumber = number,
            IsVirtualItem = isVirtual,
            PrimaryVersionId = primaryVersion,

            // As Jellyfin writes it: values that are not set are left out.
            Data = lastNumber is null ? "{\"Name\":\"Pilot\"}" : $"{{\"Name\":\"Pilot\",\"IndexNumberEnd\":{lastNumber}}}"
        });

        if (tvdb is not null)
        {
            context.BaseItemProviders.Add(new BaseItemProvider { ItemId = id, Item = null!, ProviderId = "Tvdb", ProviderValue = tvdb });
        }

        foreach (var user in watchedBy)
        {
            context.UserData.Add(new UserData { ItemId = id, Item = null, UserId = user.Id, User = null, CustomDataKey = id.ToString(), Played = true });
        }

        context.SaveChanges();
        return id;
    }

    private sealed class CountingFactory(TestLibrary library) : IDbContextFactory<JellyfinDbContext>
    {
        public JellyfinDbContext CreateDbContext()
        {
            library.Opened++;
            return library.CreateDbContext();
        }
    }

    private sealed class Provider : IJellyfinDatabaseProvider
    {
        public IDbContextFactory<JellyfinDbContext>? DbContextFactory { get; set; }

        public void Initialise(DbContextOptionsBuilder options, DatabaseConfigurationOptions databaseConfiguration)
        {
        }

        public void OnModelCreating(ModelBuilder modelBuilder)
        {
        }

        public void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
        }

        public Task RunScheduledOptimisation(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task RunShutdownTask(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<string> MigrationBackupFast(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task RestoreBackupFast(string key, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task DeleteBackup(string key) => throw new NotSupportedException();

        public Task PurgeDatabase(JellyfinDbContext dbContext, IEnumerable<string>? tableNames) => throw new NotSupportedException();
    }
}
