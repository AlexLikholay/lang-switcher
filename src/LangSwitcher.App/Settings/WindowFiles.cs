using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace LangSwitcher.App.Settings;

/// <summary>The user's files through the dialogs of Windows, over a window (ticket 096).</summary>
internal sealed class WindowFiles(Window window) : IUserFiles
{
    private const string Extension = "txt";

    /// <inheritdoc/>
    public async Task<Stream?> CreateAsync(string title, string fileName, string fileType)
    {
        using IStorageFile? file = await window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = fileName,
            DefaultExtension = Extension,
            FileTypeChoices = [TypeOf(fileType)],
        });
        return file is null ? null : await file.OpenWriteAsync();
    }

    /// <inheritdoc/>
    public async Task<Stream?> OpenAsync(string title, string fileType)
    {
        IReadOnlyList<IStorageFile> files = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            FileTypeFilter = [TypeOf(fileType), FilePickerFileTypes.All],
        });
        if (files.Count == 0)
        {
            return null;
        }

        using IStorageFile file = files[0];
        return await file.OpenReadAsync();
    }

    /// <inheritdoc/>
    public Task<bool> ShowAsync(string path) => window.Launcher.LaunchFileInfoAsync(new FileInfo(path));

    private static FilePickerFileType TypeOf(string name) => new(name) { Patterns = ["*." + Extension] };
}
