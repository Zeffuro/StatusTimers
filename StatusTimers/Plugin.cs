using Dalamud.Game.Command;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using KamiToolKit;
using KamiToolKit.UI.Overlays.UiOverlay;
using StatusTimers.Config;
using StatusTimers.Enums;
using StatusTimers.Extensions;
using StatusTimers.Helpers;
using StatusTimers.Services;
using StatusTimers.Windows;
using System;
using System.Threading;
using System.Threading.Tasks;
using GlobalServices = StatusTimers.Services.Services;

namespace StatusTimers;

public class Plugin : IAsyncDalamudPlugin {
    private const string CommandName = "/statustimers";
    private static readonly TimeSpan FrameworkStartupTimeout = TimeSpan.FromSeconds(15);

    [PluginService]
    private static IDalamudPluginInterface PluginInterface { get; set; } = null!;

    private OverlayManager OverlayManager { get; set; } = null!;

    public async Task LoadAsync(CancellationToken cancellationToken) {
        PluginInterface.Create<GlobalServices>();

        BackupHelper.DoConfigBackup(PluginInterface);

        await KamiToolKitLibrary.InitializeAsync(PluginInterface);

        GlobalServices.OverlayController = new OverlayController();
        await GlobalServices.OverlayController.EnableAsync();

        OverlayManager = new OverlayManager();

        await OverlayManager.SetupAsync(cancellationToken);

        GlobalServices.PluginInterface.UiBuilder.OpenMainUi += OverlayManager.ToggleConfig;
        GlobalServices.PluginInterface.UiBuilder.OpenConfigUi += OverlayManager.ToggleConfig;

        GlobalServices.CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand) {
            HelpMessage = "Open settings. Use setup for a new profile or toggleall to show or hide overlays."
        });

        await GlobalServices.Framework.RunSafelyWithTimeout(() => {
            GlobalServices.Framework.Update += OnFrameworkUpdate;
            GlobalServices.ClientState.Login += OnLogin;
            GlobalServices.ClientState.Logout += OnLogout;
            if (GlobalServices.ClientState.IsLoggedIn) {
                OnLogin();
            }
        }, cancellationToken, FrameworkStartupTimeout);
    }

    public async ValueTask DisposeAsync() {
        try {
            GlobalServices.Framework.Update -= OnFrameworkUpdate;
            GlobalServices.ClientState.Login -= OnLogin;
            GlobalServices.ClientState.Logout -= OnLogout;
            GlobalServices.CommandManager.RemoveHandler(CommandName);

            if (OverlayManager is not null) {
                GlobalServices.PluginInterface.UiBuilder.OpenMainUi -= OverlayManager.ToggleConfig;
                GlobalServices.PluginInterface.UiBuilder.OpenConfigUi -= OverlayManager.ToggleConfig;

                await OverlayManager.DisposeAsync();
                OverlayManager = null!;
            }

            await GlobalServices.Framework.RunSafely(() => GlobalServices.OverlayController?.Dispose());
            await KamiToolKitLibrary.DisposeAsync();
        }
        finally {
            OverlayConfigRegistry.Clear();
            EnemyListHelper.Clear();
            StatusManager.ClearTransientState();
            GlobalServices.Clear();
            PluginInterface = null!;
        }
    }

    private void OnFrameworkUpdate(IFramework framework) {
        EnemyListHelper.UpdateEnemyListMapping();
        OverlayManager.UpdateProfiles();
    }

    private void OnCommand(string command, string args) {
        if (args.Trim().Equals("setup", StringComparison.OrdinalIgnoreCase)) {
            OverlayManager.OpenSetup();
        }
        else if (args is "toggleall") {
            GlobalServices.Framework.RunOnFrameworkThread(() => {
                foreach (var kind in Enum.GetValues<NodeKind>()) {
                    if (OverlayManager.GetOverlay(kind) is { } overlay) {
                        overlay.IsVisible = !overlay.IsVisible;
                    }
                }
            });
        }
        else {
            OverlayManager.ToggleConfig();
        }
    }

    private void OnLogin() {
        if (OverlayManager.SetupPending) {
            OverlayManager.OpenSetup();
            return;
        }
        #if DEBUG
            OverlayManager.OpenConfig();
        #endif
    }

    private void OnLogout(int type, int code) => OverlayManager.CloseSetup();
}
