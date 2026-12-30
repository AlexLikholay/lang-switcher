namespace LangSwitcher.App.Settings;

/// <summary>The files the user picks for export and import, and the ones the app opens for the user (ticket 096).</summary>
internal interface IUserFiles
{
    /// <summary>Asks where to save a text file, and creates it.</summary>
    /// <param name="title">The dialog's title.</param>
    /// <param name="fileName">The name proposed.</param>
    /// <param name="fileType">What the dialog calls a text file.</param>
    /// <returns>The file, empty, to write and dispose; null where the user cancelled.</returns>
    Task<Stream?> CreateAsync(string title, string fileName, string fileType);

    /// <summary>Asks which text file to open.</summary>
    /// <param name="title">The dialog's title.</param>
    /// <param name="fileType">What the dialog calls a text file.</param>
    /// <returns>The file, to read and dispose; null where the user cancelled.</returns>
    Task<Stream?> OpenAsync(string title, string fileType);

    /// <summary>Opens a file in the user's application for it.</summary>
    /// <returns>Whether it was opened.</returns>
    Task<bool> ShowAsync(string path);
}
