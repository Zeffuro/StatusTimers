using FFXIVClientStructs.FFXIV.Component.GUI;
using StatusTimers.Config;
using StatusTimers.Enums;
using StatusTimers.Extensions;
using StatusTimers.Helpers;
using StatusTimers.Interfaces;
using StatusTimers.Logic;
using StatusTimers.Models;
using StatusTimers.Services;
using StatusTimers.StatusSources;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using GlobalServices = StatusTimers.Services.Services;

namespace StatusTimers.Windows;

public class OverlayManager : IAsyncDisposable {
    private static readonly TimeSpan FrameworkSetupTimeout = TimeSpan.FromSeconds(15);

    private readonly Dictionary<NodeKind, StatusTimerOverlayNode<StatusKey>> _overlays = [];
    private readonly StatusNodeActionService _statusActionService = new();
    private readonly ProfileSwitchService _profileSwitcher = new();
    private ProfileRepository? _profileRepository;
    private ProfileStore? _profiles;
    private DateTime? _profileSaveAt;
    private bool _isDisposed;
    private ConfigurationWindow? _configurationWindow;
    private SetupWizardAddon? _setupWizard;
    private OverlayPlacementAddon? _placement;
    private ColorPickerAddon? _colorPickerAddon;
    private AlignmentPickerAddon? _alignmentPickerAddon;

    internal bool SetupPending { get; private set; }
    public StatusTimerOverlayNode<StatusKey>? PlayerCombinedOverlayInstance => GetOverlay(NodeKind.Combined);
    public StatusTimerOverlayNode<StatusKey>? EnemyMultiDoTOverlayInstance => GetOverlay(NodeKind.MultiDoT);
    public StatusTimerOverlayNode<StatusKey>? PlayerBuffsOverlayInstance => GetOverlay(NodeKind.Buffs);
    public StatusTimerOverlayNode<StatusKey>? PlayerDebuffsOverlayInstance => GetOverlay(NodeKind.Debuffs);
    public ColorPickerAddon? ColorPickerInstance => _colorPickerAddon;
    internal AlignmentPickerAddon? AlignmentPickerInstance => _alignmentPickerAddon;

    public async ValueTask DisposeAsync() {
        if (_isDisposed) {
            return;
        }
        await GlobalServices.Framework.RunSafely(FlushProfileChanges);
        _isDisposed = true;

        await DetachAndDisposeAllAsync();
    }

    public async Task SetupAsync(CancellationToken cancellationToken) {
        await DetachAndDisposeAllAsync();

        await GlobalServices.Framework.RunSafelyWithTimeout(CreateAndAttachOverlays, cancellationToken, FrameworkSetupTimeout);

        _colorPickerAddon = new ColorPickerAddon {
            InternalName = "StatusTimerColorPicker",
            Title = "Pick a color",
            Size = new Vector2(400, 446)
        };
        _alignmentPickerAddon = new AlignmentPickerAddon {
            InternalName = "StatusTimerAlignment",
            Title = "Alignment",
            Size = new Vector2(280, 200),
            RememberClosePosition = false
        };

        _configurationWindow = new ConfigurationWindow(this) {
            InternalName = "StatusTimersConfiguration",
            Title = "StatusTimers Configuration",
            Size = new Vector2(800, 600)
        };
        _setupWizard = new SetupWizardAddon(this) {
            InternalName = "StatusTimersSetup",
            Title = "StatusTimers Setup",
            Size = new Vector2(560, 680),
            RememberClosePosition = false
        };
        _placement = new OverlayPlacementAddon(this) {
            InternalName = "StatusTimersPlacement",
            Title = "Move overlays",
            Size = new Vector2(448, 142),
            RememberClosePosition = false
        };
    }

    private async ValueTask DetachAndDisposeAllAsync() {
        var colorPickerAddon = _colorPickerAddon;
        var alignmentPickerAddon = _alignmentPickerAddon;
        var configurationWindow = _configurationWindow;
        var setupWizard = _setupWizard;
        var placement = _placement;

        _colorPickerAddon = null;
        _alignmentPickerAddon = null;
        _configurationWindow = null;
        _setupWizard = null;
        _placement = null;

        await GlobalServices.Framework.RunSafely(() => {
            colorPickerAddon?.CloseSilently();
            alignmentPickerAddon?.Cancel();
            placement?.Cancel();
            configurationWindow?.StopPreview();

            foreach (var overlay in _overlays.Values) {
                GlobalServices.OverlayController.RemoveNode(overlay);
            }
            _overlays.Clear();
        });

        await Task.WhenAll(
            DisposeAddonAsync(placement),
            DisposeAddonAsync(setupWizard),
            DisposeAddonAsync(configurationWindow),
            DisposeAddonAsync(colorPickerAddon),
            DisposeAddonAsync(alignmentPickerAddon));
    }

    private static Task DisposeAddonAsync(IAsyncDisposable? addon) =>
        addon == null ? Task.CompletedTask : Task.Run(async () => await addon.DisposeAsync());

    private void CreateAndAttachOverlays() {
        foreach (var kind in Enum.GetValues<NodeKind>()) {
            _overlays.Add(kind, new StatusTimerOverlayNode<StatusKey>(kind));
        }

        foreach (var (kind, overlay) in _overlays) {
            overlay.Initialize();
            IStatusSource<StatusKey> source = kind switch {
                NodeKind.MultiDoT => new EnemyMultiDoTSource(),
                NodeKind.Buffs => new StatusCategoryFilteredSource<StatusKey>(new PlayerCombinedStatusesSource(), StatusCategory.Buff),
                NodeKind.Debuffs => new StatusCategoryFilteredSource<StatusKey>(new PlayerCombinedStatusesSource(), StatusCategory.Debuff),
                _ => new PlayerCombinedStatusesSource()
            };
            var dataSource = new StatusDataSourceManager<StatusKey>(source, kind);
            overlay.RefreshSamples = dataSource.RefreshSamples;
            overlay.SetStatusProvider(() => dataSource.FetchAndProcessStatuses(overlay.OverlayConfig, overlay.Preview));
            overlay.SetNodeActionHandler((id, actor, nodeKind, dismiss, target) => {
                if (overlay.Preview == PreviewMode.Live) {
                    _statusActionService.Handle(id, actor, nodeKind, dismiss, target);
                }
            });
            overlay.OverlayConfig.OnPropertyChanged += OnOverlayConfigChanged;
            GlobalServices.OverlayController.AddNode(overlay);
        }
        InitializeProfiles();
    }

    internal void OpenSetup() {
        GlobalServices.Framework.RunOnFrameworkThread(() => {
            if (_isDisposed || _setupWizard == null || _setupWizard.IsOpen) {
                return;
            }
            if (!ProfilesAvailable) {
                OpenConfig();
                return;
            }
            _placement?.Cancel();
            _configurationWindow?.CloseForSetup();
            _setupWizard.Open();
        });
    }

    internal void OnSetupShown() {
        if (SetupPending) {
            SetupPending = false;
            _profileSaveAt = DateTime.UtcNow;
        }
    }

    internal void CloseSetup() {
        _setupWizard?.Close();
        _placement?.Cancel();
        _configurationWindow?.StopPreview();
    }

    public void ToggleConfig() => ShowConfig(toggle: true);

    public void OpenConfig() => ShowConfig(toggle: false);

    private void ShowConfig(bool toggle) {
        GlobalServices.Framework.RunOnFrameworkThread(() => {
            if (_isDisposed) {
                return;
            }

            CloseSetup();
            CloseEditors();
            if (toggle) {
                _configurationWindow?.ToggleWindow();
            }
            else {
                _configurationWindow?.Open();
            }
        });
    }

    internal void CloseEditors() {
        _colorPickerAddon?.CloseSilently();
        _alignmentPickerAddon?.Cancel();
    }

    public StatusTimerOverlayNode<StatusKey>? GetOverlay(NodeKind kind) =>
        Enum.IsDefined(kind) ? _overlays.GetValueOrDefault(kind) : throw new ArgumentOutOfRangeException(nameof(kind));

    public OverlaySetup CaptureSetup() => ConfigTransfer.CloneSetup(CurrentSetup());

    private string CaptureProfileSnapshot() => ConfigTransfer.ExportSetup(CurrentSetup());

    internal OverlaySetup CurrentSetup() => new() {
        Overlays = _overlays.ToDictionary(pair => pair.Key, pair => pair.Value.OverlayConfig)
    };

    private void ReplaceSetup(OverlaySetup setup) {
        _placement?.Cancel();
        var current = _overlays.ToDictionary(pair => pair.Key, pair => {
            var overlay = pair.Value;
            return (Overlay: overlay, Config: overlay.OverlayConfig, overlay.Preview, Locked: overlay.IsLocked);
        });
        _configurationWindow?.ClosePopups();
        try {
            foreach (var (kind, previous) in current) {
                previous.Config.OnPropertyChanged -= OnOverlayConfigChanged;
                previous.Overlay.ReplaceConfiguration(setup.Overlays[kind]);
                previous.Overlay.OverlayConfig.OnPropertyChanged += OnOverlayConfigChanged;
            }
        }
        catch {
            foreach (var previous in current.Values) {
                previous.Overlay.OverlayConfig.OnPropertyChanged -= OnOverlayConfigChanged;
                previous.Overlay.ReplaceConfiguration(previous.Config);
                previous.Config.OnPropertyChanged += OnOverlayConfigChanged;
                previous.Overlay.Preview = previous.Preview;
                previous.Overlay.IsLocked = previous.Locked;
            }
            throw;
        }
        _configurationWindow?.StopPreview();
        foreach (var previous in current.Values) {
            previous.Overlay.SaveConfiguration();
        }
    }

    private static void FitSetupToScreen(OverlaySetup setup) {
        foreach (var config in setup.Overlays.Values) {
            FitOverlayToScreen(config);
        }
    }

    private static unsafe void FitOverlayToScreen(StatusTimerOverlayConfig config) {
        var stage = AtkStage.Instance();
        if (stage == null) {
            return;
        }

        var screen = (Vector2)stage->ScreenSize;
        var size = OverlayLayoutHelper.CalculateOverlaySize(config) * (config.ScaleInt * 0.01f);
        config.Position = Vector2.Clamp(config.Position, Vector2.Zero, Vector2.Max(Vector2.Zero, screen - size));
    }

    public string ImportOverlay(NodeKind kind, string input) {
        if (!ConfigTransfer.TryImportOverlay(input, kind, out var config, out var error)) {
            throw new ArgumentException(error);
        }
        var setup = CaptureSetup();
        FitOverlayToScreen(config!);
        setup.Overlays[kind] = config!;
        ApplySetup(setup);
        return "Configuration imported from clipboard.";
    }

    public string ResetOverlay(NodeKind kind) {
        var setup = CaptureSetup();
        setup.Overlays[kind] = new StatusTimerOverlayConfig(kind);
        ApplySetup(setup);
        return "Configuration reset to default.";
    }

    public string ExportOverlay(NodeKind kind) => ConfigTransfer.ExportOverlay(kind, GetOverlay(kind)!.OverlayConfig);

    public string ActiveProfile => _profiles?.ActiveProfile ?? "Unavailable";
    public string ProfileError { get; private set; } = string.Empty;
    public bool ProfilesAvailable => _profiles != null;
    public bool AutoSwitchJobs => _profiles?.AutoSwitchJobs ?? false;
    public bool AutoSwitchHudLayouts => _profiles?.AutoSwitchHudLayouts ?? false;
    public IReadOnlyList<string> ProfileNames => _profiles?.Profiles.Keys.Order(StringComparer.OrdinalIgnoreCase).ToArray() ?? [];
    public string? GetJobProfile(uint jobId) => _profiles?.JobProfiles.GetValueOrDefault(jobId);
    public string? GetHudLayoutProfile(uint layout) => _profiles?.HudLayoutProfiles.GetValueOrDefault(layout);

    private void InitializeProfiles() {
        var directory = GlobalServices.PluginInterface.GetPluginConfigDirectory();
        _profileRepository = new ProfileRepository(directory);
        SetupPending = false;
        try {
            if (_profileRepository.Exists) {
                var store = _profileRepository.Load();
                var setup = ReadProfile(store, store.ActiveProfile);
                ReplaceSetup(setup);
                _profiles = store;
            }
            else {
                var store = new ProfileStore();
                store.Profiles.Add(store.ActiveProfile, CaptureProfileSnapshot());
                SetupPending = !Enum.GetValues<NodeKind>().Any(kind => File.Exists(Path.Combine(directory, $"{kind}.json")));
                if (!SetupPending) {
                    _profileRepository.Save(store);
                }
                _profiles = store;
            }
        }
        catch (Exception ex) {
            ProfileError = $"Failed to load profiles: {ex.Message}";
            GlobalServices.Logger.Error(ex, "Failed to load profiles.");
        }
        _profileSaveAt = null;
    }

    private void OnOverlayConfigChanged(string propertyName, bool updateNodes) {
        if (!_isDisposed && _profiles != null) {
            _profileSaveAt = DateTime.UtcNow.AddMilliseconds(500);
        }
    }

    public void UpdateProfiles() {
        if (_isDisposed || _profiles == null) {
            return;
        }

        if (_profileSaveAt <= DateTime.UtcNow) {
            FlushProfileChanges();
        }
        try {
            _profileSwitcher.Update(this);
        }
        catch (Exception ex) {
            RecordProfileError(ex);
        }
    }

    private void FlushProfileChanges() {
        if (_profileSaveAt == null || _profiles == null) {
            return;
        }

        try {
            var next = CaptureCurrentProfile();
            _profileRepository!.Save(next);
            _profiles = next;
            _profileSaveAt = null;
            ProfileError = string.Empty;
        }
        catch (Exception ex) {
            _profileSaveAt = DateTime.UtcNow.AddSeconds(5);
            RecordProfileError(ex);
        }
    }

    private void RecordProfileError(Exception ex) {
        var error = $"Failed to update profile: {ex.Message}";
        if (ProfileError != error) {
            GlobalServices.Logger.Error(ex, error);
        }

        ProfileError = error;
    }

    private ProfileStore CaptureCurrentProfile() {
        EnsureProfilesAvailable();
        var next = ProfileRepository.Clone(_profiles!);
        next.Profiles[next.ActiveProfile] = CaptureProfileSnapshot();
        return next;
    }

    private void EnsureProfilesAvailable() {
        if (_profiles == null) {
            throw new InvalidOperationException(string.IsNullOrEmpty(ProfileError) ? "Profiles are unavailable." : ProfileError);
        }
    }

    private static OverlaySetup ReadProfile(ProfileStore store, string name) {
        if (!store.Profiles.TryGetValue(name, out var snapshot)) {
            throw new ArgumentException($"Profile '{name}' does not exist.");
        }
        if (!ConfigTransfer.TryImportSetup(snapshot, out var setup, out var error)) {
            throw new ArgumentException(error);
        }
        return setup!;
    }

    private void CommitProfileChange(ProfileStore next, OverlaySetup? setup = null, bool rebuild = true) {
        EnsureProfilesAvailable();
        var previous = _profiles!;
        _profileRepository!.Save(next);
        try {
            if (setup != null) {
                ReplaceSetup(setup);
            }
        }
        catch {
            try { _profileRepository.Save(previous); }
            catch (Exception rollbackError) { RecordProfileError(rollbackError); }
            throw;
        }
        _profiles = next;
        _profileSaveAt = null;
        ProfileError = string.Empty;
        if (rebuild) {
            _configurationWindow?.RequestRebuild();
        }
    }

    public string SaveProfile(string name) {
        name = ProfileRepository.ValidateName(name);
        var next = CaptureCurrentProfile();
        if (next.Profiles.ContainsKey(name)) {
            throw new ArgumentException("A profile with this name already exists.");
        }
        next.Profiles.Add(name, next.Profiles[next.ActiveProfile]);
        next.ActiveProfile = name;
        CommitProfileChange(next);
        return $"Profile '{name}' saved.";
    }

    public string SwitchProfile(string name) {
        name = ProfileRepository.ValidateName(name);
        EnsureProfilesAvailable();
        name = _profiles!.Profiles.Keys.FirstOrDefault(key => key.Equals(name, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"Profile '{name}' does not exist.");
        if (name.Equals(ActiveProfile, StringComparison.OrdinalIgnoreCase)) {
            return $"Profile '{name}' is already loaded.";
        }
        var next = CaptureCurrentProfile();
        var setup = ReadProfile(next, name);
        next.ActiveProfile = name;
        CommitProfileChange(next, setup);
        return $"Profile '{name}' loaded.";
    }

    public string RenameProfile(string name, string newName) {
        newName = ProfileRepository.ValidateName(newName);
        var next = CaptureCurrentProfile();
        name = next.Profiles.Keys.FirstOrDefault(key => key.Equals(name, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException("Select an existing profile.");
        if (!name.Equals(newName, StringComparison.OrdinalIgnoreCase) && next.Profiles.ContainsKey(newName)) {
            throw new ArgumentException("That profile name is already in use.");
        }
        var snapshot = next.Profiles[name];
        next.Profiles.Remove(name);
        next.Profiles.Add(newName, snapshot);
        if (next.ActiveProfile.Equals(name, StringComparison.OrdinalIgnoreCase)) {
            next.ActiveProfile = newName;
        }

        foreach (var assignments in new[] { next.JobProfiles, next.HudLayoutProfiles }) {
            foreach (var key in assignments.Keys.ToArray()) {
                if (assignments[key].Equals(name, StringComparison.OrdinalIgnoreCase)) {
                    assignments[key] = newName;
                }
            }
        }
        CommitProfileChange(next);
        return $"Profile renamed to '{newName}'.";
    }

    public string DeleteProfile(string name) {
        var next = CaptureCurrentProfile();
        if (next.ActiveProfile.Equals(name, StringComparison.OrdinalIgnoreCase)) {
            throw new ArgumentException("Load another profile before deleting the active one.");
        }
        if (!next.Profiles.Remove(name)) {
            throw new ArgumentException("Select an existing profile.");
        }

        foreach (var assignments in new[] { next.JobProfiles, next.HudLayoutProfiles }) {
            foreach (var key in assignments.Keys.ToArray()) {
                if (assignments[key].Equals(name, StringComparison.OrdinalIgnoreCase)) {
                    assignments.Remove(key);
                }
            }
        }
        CommitProfileChange(next);
        return $"Profile '{name}' deleted.";
    }

    public string ApplyPreset(string id) {
        var preset = BuiltInPresetCatalog.All.FirstOrDefault(item => item.Id == id)
            ?? throw new ArgumentException("Unknown preset.");
        return CreateProfile(BuiltInPresetCatalog.Create(id, CurrentSetup()), preset.Name);
    }

    internal string CreateProfile(OverlaySetup setup, string defaultName, string? profileName = null) {
        PlaceNewPresetOverlays(setup);
        var next = CaptureCurrentProfile();
        var name = string.IsNullOrWhiteSpace(profileName)
            ? UniqueProfileName(next, defaultName)
            : ProfileRepository.ValidateName(profileName);
        if (next.Profiles.ContainsKey(name)) {
            throw new ArgumentException("A profile with this name already exists.");
        }
        next.Profiles.Add(name, ConfigTransfer.ExportSetup(setup));
        next.ActiveProfile = name;
        CommitProfileChange(next, setup);
        _configurationWindow?.CloseForSetup();
        return _placement?.TryOpen() == true
            ? $"Profile '{name}' created."
            : $"Profile '{name}' created. Open /statustimers to adjust placement.";
    }

    private static unsafe void PlaceNewPresetOverlays(OverlaySetup setup) {
        var stage = AtkStage.Instance();
        OverlayLayoutHelper.PlaceOverlays(setup, stage == null ? new Vector2(float.MaxValue) : (Vector2)stage->ScreenSize);
    }

    private static string UniqueProfileName(ProfileStore store, string prefix) {
        for (int suffix = 1; ; suffix++) {
            var name = suffix == 1 ? prefix : $"{prefix} {suffix}";
            if (!store.Profiles.ContainsKey(name)) {
                return name;
            }
        }
    }

    private void ApplySetup(OverlaySetup setup) {
        var next = CaptureCurrentProfile();
        next.Profiles[next.ActiveProfile] = ConfigTransfer.ExportSetup(setup);
        CommitProfileChange(next, setup);
    }

    public string ImportProfile(string input) {
        if (!ConfigTransfer.TryImportSetup(input, out var setup, out var error)) {
            throw new ArgumentException(error);
        }

        FitSetupToScreen(setup!);
        var next = CaptureCurrentProfile();
        var name = UniqueProfileName(next, "Imported");
        next.Profiles.Add(name, ConfigTransfer.ExportSetup(setup!));
        next.ActiveProfile = name;
        CommitProfileChange(next, setup);
        return $"Profile '{name}' imported from clipboard.";
    }

    public string ExportProfile() => CaptureProfileSnapshot();

    public string SetAutoSwitchJobs(bool enabled) {
        var next = CaptureCurrentProfile();
        next.AutoSwitchJobs = enabled;
        SaveAssignments(next);
        return enabled ? "Automatic job profile switching enabled." : "Automatic job profile switching disabled.";
    }

    public string AssignJobProfile(uint jobId, string? name) {
        var next = CaptureCurrentProfile();
        AssignProfile(next, next.JobProfiles, jobId, name);
        return name == null ? "Job profile assignment cleared." : $"Job assigned to '{name}'.";
    }

    public string SetAutoSwitchHudLayouts(bool enabled) {
        var next = CaptureCurrentProfile();
        next.AutoSwitchHudLayouts = enabled;
        SaveAssignments(next);
        return enabled ? "HUD layout profile switching enabled." : "HUD layout profile switching disabled.";
    }

    public string AssignHudLayoutProfile(uint layout, string? name) {
        ArgumentOutOfRangeException.ThrowIfGreaterThan<uint>(layout, 3);

        var next = CaptureCurrentProfile();
        AssignProfile(next, next.HudLayoutProfiles, layout, name);
        return name == null ? "HUD layout assignment cleared." : $"HUD Layout {layout + 1} assigned to '{name}'.";
    }

    private void AssignProfile(ProfileStore next, Dictionary<uint, string> assignments, uint id, string? name) {
        if (name == null) {
            assignments.Remove(id);
        }
        else if (next.Profiles.ContainsKey(name)) {
            assignments[id] = name;
        }
        else {
            throw new ArgumentException("Select an existing profile.");
        }
        SaveAssignments(next);
    }

    private void SaveAssignments(ProfileStore next) {
        CommitProfileChange(next, rebuild: false);
        _profileSwitcher.RequestRefresh();
    }
}
