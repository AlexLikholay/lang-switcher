using LangSwitcher.App.Localization;

namespace LangSwitcher.App.Settings;

/// <summary>
/// The settings window's feedback page (ticket 093): the icon's flash, on by default, and the correction sound, off by default
/// and easy to turn off (decision of the user, 2026-12-19), at the volume of Windows' system sounds: no volume of its own
/// (decision of the user, 2026-12-21).
/// </summary>
internal sealed class FeedbackPage(SettingsContext context) : SettingsPage(context)
{
    /// <summary>Whether the tray icon flashes on a correction.</summary>
    public bool Flash
    {
        get => Settings.Feedback.Flash;
        set => Save(settings => settings with { Feedback = settings.Feedback with { Flash = value } }, nameof(Flash));
    }

    /// <summary>Whether the correction sound plays.</summary>
    public bool Sound
    {
        get => Settings.Feedback.Sound;
        set => Save(settings => settings with { Feedback = settings.Feedback with { Sound = value } }, nameof(Sound));
    }

    /// <summary>The label of <see cref="Flash"/>.</summary>
    public string FlashText => Texts[TextKey.SettingsFlash];

    /// <summary>The label of <see cref="Sound"/>.</summary>
    public string SoundText => Texts[TextKey.SettingsSound];

    /// <summary>What <see cref="Sound"/> plays, and how loud.</summary>
    public string SoundNote => Texts[TextKey.SettingsSoundNote];

    private protected override TextKey TitleKey => TextKey.SettingsPageFeedback;
}
