using System.Collections.Generic;
using Jellyfin.Database.Implementations.Entities;
using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Model.Dto;

namespace Jellyfin.Plugin.MissingEpisodesCounter.Server;

/// <summary>
/// Jellyfin's <see cref="IDtoService"/>, with the check marks of seasons and series corrected.
/// </summary>
/// <remarks>
/// Lists come through here. A single item takes its user data from <see cref="UserDataManagerDecorator"/>,
/// so for that one there is usually nothing left to correct.
/// </remarks>
/// <param name="original">Jellyfin's service.</param>
/// <param name="corrector">Corrects the check marks.</param>
internal sealed class DtoServiceDecorator(IDtoService original, CheckMarkCorrector corrector) : IDtoService
{
    /// <inheritdoc />
    public double? GetPrimaryImageAspectRatio(BaseItem item) => original.GetPrimaryImageAspectRatio(item);

    /// <inheritdoc />
    public BaseItemDto GetBaseItemDto(BaseItem item, DtoOptions options, User? user = null, BaseItem? owner = null)
    {
        var dto = original.GetBaseItemDto(item, options, user, owner);
        corrector.Correct(user, item, dto.UserData);
        return dto;
    }

    /// <inheritdoc />
    public IReadOnlyList<BaseItemDto> GetBaseItemDtos(
        IReadOnlyList<BaseItem> items,
        DtoOptions options,
        User? user = null,
        BaseItem? owner = null,
        bool skipVisibilityCheck = false)
    {
        var dtos = original.GetBaseItemDtos(items, options, user, owner, skipVisibilityCheck);
        corrector.Correct(user, items, dtos);
        return dtos;
    }

    /// <inheritdoc />
    public BaseItemDto GetItemByNameDto(BaseItem item, DtoOptions options, List<BaseItem>? taggedItems, User? user = null)
        => original.GetItemByNameDto(item, options, taggedItems, user);
}
