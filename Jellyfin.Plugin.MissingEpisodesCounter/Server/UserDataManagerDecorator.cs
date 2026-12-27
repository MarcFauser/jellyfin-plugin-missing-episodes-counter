using System;
using System.Collections.Generic;
using System.Threading;
using Jellyfin.Database.Implementations.Entities;
using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Entities;

namespace Jellyfin.Plugin.MissingEpisodesCounter.Server;

/// <summary>
/// Jellyfin's <see cref="IUserDataManager"/>, with the check marks of seasons and series corrected.
/// Everything else is passed on.
/// </summary>
/// <remarks>
/// Without it the false check mark would come back whenever something is marked as watched: the
/// answer to that request and the live message to the user's other sessions, which includes the
/// season, are made here and not by <see cref="IDtoService"/> (v12.4, <c>PlaystateController.cs</c>
/// line 524, <c>UserDataChangeNotifier.cs</c> line 166).
/// </remarks>
/// <param name="original">Jellyfin's service.</param>
/// <param name="corrector">Corrects the check marks.</param>
internal sealed class UserDataManagerDecorator(IUserDataManager original, CheckMarkCorrector corrector) : IUserDataManager
{
    /// <inheritdoc />
    public event EventHandler<UserDataSaveEventArgs>? UserDataSaved
    {
        add => original.UserDataSaved += value;
        remove => original.UserDataSaved -= value;
    }

    /// <inheritdoc />
    public UserItemDataDto? GetUserDataDto(BaseItem item, User user)
    {
        var data = original.GetUserDataDto(item, user);
        corrector.Correct(user, item, data);
        return data;
    }

    /// <inheritdoc />
    public UserItemDataDto? GetUserDataDto(BaseItem item, BaseItemDto? itemDto, User user, DtoOptions options)
    {
        var data = original.GetUserDataDto(item, itemDto, user, options);
        corrector.Correct(user, item, data);
        return data;
    }

    /// <inheritdoc />
    public void SaveUserData(User user, BaseItem item, UserItemData userData, UserDataSaveReason reason, CancellationToken cancellationToken)
        => original.SaveUserData(user, item, userData, reason, cancellationToken);

    /// <inheritdoc />
    public void SaveUserData(User user, BaseItem item, UpdateUserItemDataDto userDataDto, UserDataSaveReason reason)
        => original.SaveUserData(user, item, userDataDto, reason);

    /// <inheritdoc />
    public UserItemData? GetUserData(User user, BaseItem item) => original.GetUserData(user, item);

    /// <inheritdoc />
    public Dictionary<Guid, UserItemData> GetUserDataBatch(IReadOnlyList<BaseItem> items, User user)
        => original.GetUserDataBatch(items, user);

    /// <inheritdoc />
    public VersionResumeData? GetResumeUserData(User user, BaseItem item) => original.GetResumeUserData(user, item);

    /// <inheritdoc />
    public IReadOnlyDictionary<Guid, VersionResumeData> GetResumeUserDataBatch(IReadOnlyList<BaseItem> items, User user)
        => original.GetResumeUserDataBatch(items, user);

    /// <inheritdoc />
    public bool UpdatePlayState(BaseItem item, UserItemData data, long? reportedPositionTicks)
        => original.UpdatePlayState(item, data, reportedPositionTicks);

    /// <inheritdoc />
    public void ResetPlaybackStreamSelections(User user, BaseItem item)
        => original.ResetPlaybackStreamSelections(user, item);
}
