using Storage.Core.Repositories;
using Storage.App.Resources.Strings;

namespace Storage.App.Services;

/// <summary>
/// Asks, then deletes a tag. Shared by the Tags tab's swipe and the tag's edit page, so
/// both say what the delete takes with it the same way.
/// </summary>
public sealed class TagDeletion
{
    private readonly ITagRepository _tagRepository;

    public TagDeletion(ITagRepository tagRepository)
    {
        _tagRepository = tagRepository;
    }

    /// <summary>Returns true once the tag is gone; false if the user said no or the delete failed.</summary>
    public async Task<bool> ConfirmAndDeleteAsync(int tagId, string name, int itemCount)
    {
        // The items keep existing, but the cascade is invisible from here, so the count
        // goes in the question.
        var usage = itemCount == 0
            ? AppResources.TagDelete_NotOnItems
            : Loc.Count(AppResources.TagDelete_OnItems, itemCount);

        if (!await Shell.Current.DisplayAlertAsync(
                AppResources.Tag_Delete, Loc.Format(AppResources.TagDelete_Confirm, name, usage),
                AppResources.Common_Delete, AppResources.Common_Cancel))
            return false;

        try
        {
            await _tagRepository.DeleteAsync(tagId);
            return true;
        }
        catch (Exception ex)
        {
            // From a command, where an escaping exception would end the app.
            await Shell.Current.DisplayAlertAsync(AppResources.TagDelete_CouldNotDelete, $"{AppResources.Error_TryAgain}\n\n{ex.Message}".TrimEnd(), AppResources.Common_OK);
            return false;
        }
    }
}
