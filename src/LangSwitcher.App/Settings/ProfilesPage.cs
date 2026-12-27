using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LangSwitcher.App.Localization;
using LangSwitcher.Core;

namespace LangSwitcher.App.Settings;

/// <summary>
/// The settings window's page of app profiles (ARCHITECTURE §6, §10; ADR-0008, ADR-0024; ticket 095): the user's overrides, a
/// row for each application with a list for each field, and the built-in profiles, which are read only but can be overridden.
/// An override holds only the fields the user changed; removed, the built-in profile holds again. Every change is saved at
/// once, and the engine applies it live (ticket 093).
/// </summary>
internal sealed class ProfilesPage : SettingsPage
{
    private const string Extension = ".exe";

    private Func<UiTexts, string>? _message;

    /// <summary>Creates the page.</summary>
    internal ProfilesPage(SettingsContext context)
        : base(context)
    {
        AddCommand = new RelayCommand(AddTyped);
        Rows = [.. Entries.Processes.Select(process => new ProfileRow(process, this))];
        BuiltIn = [.. AppProfileEntries.BuiltIn.Processes.Select(process => new BuiltInProfileRow(process, this))];
    }

    /// <summary>The user's overrides, in the order they were added.</summary>
    public ObservableCollection<ProfileRow> Rows { get; }

    /// <summary>Whether the user has no override.</summary>
    public bool IsEmpty => Rows.Count == 0;

    /// <summary>The built-in profiles, a row for each process.</summary>
    public IReadOnlyList<BuiltInProfileRow> BuiltIn { get; }

    /// <summary>The applications running with a window that have no override, as when the page was last shown.</summary>
    public IReadOnlyList<string> Running { get; private set; } = [];

    /// <summary>The running application chosen, whose name goes to <see cref="ProcessName"/>.</summary>
    public string? SelectedRunning
    {
        get;
        set
        {
            if (SetProperty(ref field, value) && value is not null)
            {
                ProcessName = value;
            }
        }
    }

    /// <summary>The name of the application to add, as typed or chosen.</summary>
    public string ProcessName
    {
        get;
        set
        {
            if (SetProperty(ref field, value ?? string.Empty))
            {
                Say(null);
            }
        }
    } = string.Empty;

    /// <summary>Why the name was refused; empty where it was not.</summary>
    public string Message => _message?.Invoke(Texts) ?? string.Empty;

    /// <summary>Adds an override for <see cref="ProcessName"/>, with nothing changed yet.</summary>
    public IRelayCommand AddCommand { get; }

    /// <summary>What the page is for.</summary>
    public string NoteText => Texts[TextKey.ProfilesNote];

    /// <summary>The header of adding an application.</summary>
    public string AddHeaderText => Texts[TextKey.ProfilesAddHeader];

    /// <summary>In place of <see cref="SelectedRunning"/> while none is chosen.</summary>
    public string RunningText => Texts[TextKey.ProfilesRunning];

    /// <summary>In place of <see cref="ProcessName"/> while it is empty.</summary>
    public string ProcessNameText => Texts[TextKey.ProfilesProcessName];

    /// <summary>The caption of <see cref="AddCommand"/>.</summary>
    public string AddText => Texts[TextKey.ProfilesAdd];

    /// <summary>The header of <see cref="Rows"/>.</summary>
    public string YoursText => Texts[TextKey.ProfilesYours];

    /// <summary>In place of <see cref="Rows"/> while there are none.</summary>
    public string EmptyText => Texts[TextKey.ProfilesYoursEmpty];

    /// <summary>The header of <see cref="BuiltIn"/>.</summary>
    public string BuiltInText => Texts[TextKey.ProfilesBuiltIn];

    /// <summary>How a built-in profile is changed.</summary>
    public string BuiltInNote => Texts[TextKey.ProfilesBuiltInNote];

    private protected override TextKey TitleKey => TextKey.SettingsPageProfiles;

    /// <summary>The user's overrides as the settings hold them now; the store keeps valid ones only (ticket 061).</summary>
    internal AppProfileEntries Entries => AppProfileEntries.Parse(Settings.ProfileOverrides);

    /// <inheritdoc/>
    internal override void Refresh()
    {
        string[] processes = [.. Entries.Processes];
        if (!processes.SequenceEqual(Rows.Select(row => row.Process), StringComparer.Ordinal))
        {
            // A row that stays keeps its question of the unknown password status.
            Dictionary<string, ProfileRow> kept = Rows.ToDictionary(row => row.Process, StringComparer.Ordinal);
            Rows.Clear();
            foreach (string process in processes)
            {
                Rows.Add(kept.GetValueOrDefault(process) ?? new ProfileRow(process, this));
            }

            ReadRunning();
        }

        foreach (ProfileRow row in Rows)
        {
            row.Refresh();
        }

        foreach (BuiltInProfileRow row in BuiltIn)
        {
            row.Refresh();
        }

        base.Refresh();
    }

    /// <summary>The applications running now are listed.</summary>
    internal override void Enter() => ReadRunning();

    /// <summary>A question of the unknown password status left without an answer is a no.</summary>
    internal override void Leave()
    {
        foreach (ProfileRow row in Rows)
        {
            row.Cancel();
        }
    }

    /// <summary>Adds an override with nothing changed.</summary>
    internal void Add(string process) => Change(entries => entries.With(process, default));

    /// <summary>Removes an override: the built-in profile holds again.</summary>
    internal void Remove(string process) => Change(entries => entries.Without(process));

    /// <summary>Changes the fields of an override.</summary>
    internal void Change(string process, Func<AppProfileFields, AppProfileFields> change) =>
        Change(entries => entries.With(process, change(entries.Of(process) ?? default)));

    /// <summary>A text in the UI language.</summary>
    internal string TextOf(TextKey key) => Texts[key];

    /// <summary>A text in the UI language with its placeholders filled.</summary>
    internal string TextOf(TextKey key, params ReadOnlySpan<object?> arguments) => Texts.Format(key, arguments);

    /// <summary>A text inside a sentence: its first letter small.</summary>
    internal string InSentence(TextKey key) => Texts[key] is { Length: > 0 } text ? Texts.Culture.TextInfo.ToLower(text[0]) + text[1..] : string.Empty;

    private void Change(Func<AppProfileEntries, AppProfileEntries> change)
    {
        Context.Save(settings => settings with { ProfileOverrides = change(AppProfileEntries.Parse(settings.ProfileOverrides)).ToJson() });
        Refresh();
    }

    private void AddTyped()
    {
        if (ProcessOf(ProcessName) is not { } process)
        {
            Say(texts => texts[TextKey.ProfilesNameInvalid]);
            return;
        }

        if (Rows.FirstOrDefault(row => string.Equals(row.Process, process, StringComparison.OrdinalIgnoreCase)) is { } listed)
        {
            Say(texts => texts.Format(TextKey.ProfilesNameListed, listed.Process));
            return;
        }

        Add(process);
        SelectedRunning = null;
        ProcessName = string.Empty;
    }

    /// <summary>
    /// The process name of what the user typed: a path's file name, as a running application or a built-in profile writes it,
    /// else with <c>.exe</c> where it was left out; null for no file name.
    /// </summary>
    private static string? ProcessOf(string typed, IEnumerable<string> known)
    {
        string name = Path.GetFileName(typed.Trim().Trim('"')).Trim();
        if (name.Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.Equals(Extension, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string process = name.EndsWith(Extension, StringComparison.OrdinalIgnoreCase) ? name : name + Extension;
        return known.FirstOrDefault(other => other.Equals(name, StringComparison.OrdinalIgnoreCase) || other.Equals(process, StringComparison.OrdinalIgnoreCase)) ?? process;
    }

    private string? ProcessOf(string typed) => ProcessOf(typed, Context.Host.RunningApplications().Concat(AppProfileEntries.BuiltIn.Processes));

    private void ReadRunning()
    {
        string[] running = [.. Context.Host.RunningApplications().Where(name => Entries.Of(name) is null)];
        if (!running.SequenceEqual(Running, StringComparer.Ordinal))
        {
            Running = running;
            OnPropertyChanged(nameof(Running));
        }
    }

    private void Say(Func<UiTexts, string>? message)
    {
        _message = message;
        OnPropertyChanged(nameof(Message));
    }
}

/// <summary>The user's override for an application, as a row of the page (ticket 095).</summary>
internal sealed class ProfileRow : ObservableObject
{
    private readonly ProfilesPage _page;
    private readonly ProfileField _passwordUnknown;

    /// <summary>Shows an override.</summary>
    internal ProfileRow(string process, ProfilesPage page)
    {
        (Process, _page) = (process, page);
        Fields = [.. ProfileFieldKind.All.Select(kind => new ProfileField(kind, this, page))];
        _passwordUnknown = Fields.Single(field => field.Kind == ProfileFieldKind.PasswordUnknown);
        AllowCommand = new RelayCommand(Allow);
        CancelCommand = new RelayCommand(Cancel);
        RemoveCommand = new RelayCommand(() => page.Remove(process));
    }

    /// <summary>The application's process name.</summary>
    public string Process { get; }

    /// <summary>The mode, the verification, the unknown password status and the typo limit.</summary>
    public IReadOnlyList<ProfileField> Fields { get; }

    /// <summary>Whether the row asks to confirm that an unknown password status is allowed (ADR-0024); nothing is saved until then.</summary>
    public bool IsConfirming { get; private set; }

    /// <summary>Whether the risk is shown: while the row asks, and as long as the status is allowed.</summary>
    public bool IsRiskShown => IsConfirming || _passwordUnknown.Value == ProfileFieldKind.Allow;

    /// <summary>What may happen where an unknown password status is allowed.</summary>
    public string RiskText => _page.TextOf(TextKey.ProfileRisk);

    /// <summary>The caption of <see cref="AllowCommand"/>.</summary>
    public string AllowText => _page.TextOf(TextKey.ProfileRiskAllow);

    /// <summary>The caption of <see cref="CancelCommand"/>.</summary>
    public string CancelText => _page.TextOf(TextKey.ProfileRiskCancel);

    /// <summary>The caption of <see cref="RemoveCommand"/>.</summary>
    public string RemoveText => _page.TextOf(TextKey.ProfilesRemove);

    /// <summary>Confirms the question.</summary>
    public IRelayCommand AllowCommand { get; }

    /// <summary>Drops the question.</summary>
    public IRelayCommand CancelCommand { get; }

    /// <summary>Removes the override.</summary>
    public IRelayCommand RemoveCommand { get; }

    /// <summary>The value a field shows: the one asked about while the row asks.</summary>
    internal string? ShownOf(ProfileField field) => IsConfirming && field == _passwordUnknown ? ProfileFieldKind.Allow : field.Value;

    /// <summary>The user chose a value of a field: saved, or asked about first.</summary>
    internal void Choose(ProfileField field, string? value)
    {
        if (field == _passwordUnknown)
        {
            IsConfirming = value == ProfileFieldKind.Allow && field.Value != ProfileFieldKind.Allow;
            if (IsConfirming)
            {
                Refresh();
                return;
            }
        }

        field.Save(value);
    }

    /// <summary>Drops the question, if the row asks.</summary>
    internal void Cancel()
    {
        if (IsConfirming)
        {
            IsConfirming = false;
            Refresh();
        }
    }

    /// <summary>Reads the row anew.</summary>
    internal void Refresh()
    {
        foreach (ProfileField field in Fields)
        {
            field.Refresh();
        }

        OnPropertyChanged(string.Empty);
    }

    private void Allow()
    {
        if (IsConfirming)
        {
            IsConfirming = false;
            _passwordUnknown.Save(ProfileFieldKind.Allow);
        }
    }
}

/// <summary>
/// A field of a profile as the page shows it (ticket 095): its label, the values a profiles document has for it
/// (<c>data/profiles/README.md</c>) with their names, and where an entry holds it.
/// </summary>
/// <param name="Label">The label.</param>
/// <param name="Default">The value of an application no profile names.</param>
/// <param name="Values">Every value with its name; null for a <c>typo</c> left out.</param>
/// <param name="Read">The value an entry gives; null where it gives none.</param>
/// <param name="Write">The entry with the value given, or left out.</param>
internal sealed record ProfileFieldKind(
    TextKey Label,
    string? Default,
    IReadOnlyList<(string? Value, TextKey Name)> Values,
    Func<AppProfileFields, string?> Read,
    Func<AppProfileFields, string?, AppProfileFields> Write)
{
    /// <summary>The value of <see cref="PasswordUnknown"/> that asks for a confirmation.</summary>
    internal const string Allow = "allow";

    /// <summary><c>mode</c>.</summary>
    internal static ProfileFieldKind Mode { get; } = new(
        TextKey.ProfileFieldMode,
        "normal",
        [("normal", TextKey.ProfileModeNormal), ("strict", TextKey.ProfileModeStrict), ("disabled", TextKey.ProfileModeDisabled)],
        fields => fields.Mode,
        (fields, value) => fields with { Mode = value });

    /// <summary><c>verification</c>.</summary>
    internal static ProfileFieldKind Verification { get; } = new(
        TextKey.ProfileFieldVerification,
        "preferred",
        [("preferred", TextKey.ProfileVerificationPreferred), ("required", TextKey.ProfileVerificationRequired)],
        fields => fields.Verification,
        (fields, value) => fields with { Verification = value });

    /// <summary><c>passwordUnknown</c>.</summary>
    internal static ProfileFieldKind PasswordUnknown { get; } = new(
        TextKey.ProfileFieldPasswordUnknown,
        "block",
        [("block", TextKey.ProfilePasswordUnknownBlock), (Allow, TextKey.ProfilePasswordUnknownAllow)],
        fields => fields.PasswordUnknown,
        (fields, value) => fields with { PasswordUnknown = value });

    /// <summary><c>typo</c>.</summary>
    internal static ProfileFieldKind Typo { get; } = new(
        TextKey.ProfileFieldTypo,
        null,
        [(null, TextKey.ProfileTypoAsSet), ("hint", TextKey.ProfileTypoHint), ("off", TextKey.ProfileTypoOff)],
        fields => fields.Typo,
        (fields, value) => fields with { Typo = value });

    /// <summary>The fields, in the page's order.</summary>
    internal static IReadOnlyList<ProfileFieldKind> All { get; } = [Mode, Verification, PasswordUnknown, Typo];

    /// <summary>The value that holds in an application without the user: the built-in profile's, or the default.</summary>
    internal string? WithoutTheUser(string process) => Read(AppProfileEntries.BuiltIn.Of(process) ?? default) ?? Default;
}

/// <summary>A field of an override, with the values to choose from (ticket 095).</summary>
internal sealed class ProfileField : ObservableObject
{
    private readonly ProfileRow _row;
    private readonly ProfilesPage _page;
    private readonly string? _withoutTheUser;

    /// <summary>Shows a field of a row.</summary>
    internal ProfileField(ProfileFieldKind kind, ProfileRow row, ProfilesPage page)
    {
        (Kind, _row, _page) = (kind, row, page);
        _withoutTheUser = kind.WithoutTheUser(row.Process);

        // A typo limit the built-in profile gives cannot be left out by an override, so "as set" is no choice there.
        Choices =
        [
            .. kind.Values.Where(value => value.Value is not null || _withoutTheUser is null)
                .Select(value => new ProfileChoice(value.Value, value.Name, isDefault: value.Value == _withoutTheUser, page)),
        ];
    }

    /// <summary>The label.</summary>
    public string Label => _page.TextOf(Kind.Label);

    /// <summary>The values, the one that holds without the user marked.</summary>
    public IReadOnlyList<ProfileChoice> Choices { get; }

    /// <summary>The value chosen; a combo box taken off the window clears its selection, which chooses nothing.</summary>
    public ProfileChoice? Selected
    {
        get => Choices.First(choice => choice.Value == _row.ShownOf(this));
        set
        {
            if (value is not null && value != Selected)
            {
                _row.Choose(this, value.Value);
            }
        }
    }

    /// <summary>Which field it is.</summary>
    internal ProfileFieldKind Kind { get; }

    /// <summary>The value that holds: the override's, else the one without the user.</summary>
    internal string? Value => Kind.Read(_page.Entries.Of(_row.Process) ?? default) ?? _withoutTheUser;

    /// <summary>Saves a value; the one that holds without the user is left out of the override.</summary>
    internal void Save(string? value) => _page.Change(_row.Process, fields => Kind.Write(fields, value == _withoutTheUser ? null : value));

    /// <summary>Reads the field anew.</summary>
    internal void Refresh()
    {
        foreach (ProfileChoice choice in Choices)
        {
            choice.Refresh();
        }

        OnPropertyChanged(string.Empty);
    }
}

/// <summary>A value of a field as the list shows it (ticket 095).</summary>
internal sealed class ProfileChoice(string? value, TextKey name, bool isDefault, ProfilesPage page) : ObservableObject
{
    /// <summary>The value in a profiles document; null for a <c>typo</c> left out.</summary>
    public string? Value => value;

    /// <summary>Its name, marked where it holds without the user.</summary>
    public string Text => isDefault ? page.TextOf(TextKey.ProfileDefaultChoice, page.TextOf(name)) : page.TextOf(name);

    /// <summary>Reads the name anew.</summary>
    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>A process of the built-in profiles (ticket 095): read only; overriding it adds a row to the user's.</summary>
internal sealed class BuiltInProfileRow : ObservableObject
{
    private readonly ProfilesPage _page;

    /// <summary>Shows a built-in profile.</summary>
    internal BuiltInProfileRow(string process, ProfilesPage page)
    {
        (Process, _page) = (process, page);
        ChangeCommand = new RelayCommand(() => page.Add(process), () => page.Entries.Of(process) is null);
    }

    /// <summary>The process name.</summary>
    public string Process { get; }

    /// <summary>What the profile changes.</summary>
    public string Text
    {
        get
        {
            AppProfileFields fields = AppProfileEntries.BuiltIn.Of(Process) ?? default;
            IEnumerable<string> changes = ProfileFieldKind.All
                .Where(kind => kind.Read(fields) is { } value && value != kind.Default)
                .Select(kind => TextOf(kind, kind.Values.First(value => value.Value == kind.Read(fields)).Name));
            return string.Join("; ", fields.Quirks is AppQuirks.WordAutoCorrect ? changes.Append(_page.TextOf(TextKey.ProfileQuirkAutoCorrect)) : changes);
        }
    }

    /// <summary>The caption of <see cref="ChangeCommand"/>.</summary>
    public string ChangeText => _page.TextOf(TextKey.ProfilesChange);

    /// <summary>Overrides the profile, where the user has not yet.</summary>
    public IRelayCommand ChangeCommand { get; }

    /// <summary>Reads the row anew.</summary>
    internal void Refresh()
    {
        OnPropertyChanged(string.Empty);
        ChangeCommand.NotifyCanExecuteChanged();
    }

    /// <summary>A mode tells itself; another field's value needs its label.</summary>
    private string TextOf(ProfileFieldKind kind, TextKey value) =>
        kind == ProfileFieldKind.Mode ? _page.TextOf(value) : _page.TextOf(TextKey.ProfileFieldValue, _page.TextOf(kind.Label), _page.InSentence(value));
}
