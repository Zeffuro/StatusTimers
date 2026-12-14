using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Controls.Builders;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes.Layout;
using StatusTimers.Enums;
using StatusTimers.Models;
using StatusTimers.Nodes.LayoutNodes;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace StatusTimers.Windows;

internal sealed class OverlayPlacementAddon(OverlayManager manager) : NativeAddon {
    private readonly List<StatusTimerOverlayNode<StatusKey>> _overlays = [];
    private string? _profile;

    internal unsafe bool TryOpen() {
        if (InternalAddon != null) {
            return false;
        }
        _profile = manager.ActiveProfile;
        Open();
        if (InternalAddon != null) {
            return true;
        }
        _profile = null;
        return false;
    }

    protected override void OnSetup(AtkUnitBase* addon, Span<AtkValue> values) {
        NativeUiBuilder.Create(ContentSize - new Vector2(16, 0), ContentStartPosition + new Vector2(8, 0), builder => builder
            .SettingLabel("Drag the sample overlays into place.")
            .Spacer(8)
            .ControlRow(row => row
                .TextButton("Skip", Cancel, button => button.Width = 80)
                .AddNode(new HorizontalListNode())
                .TextButton("Keep movable", () => Finish(false), button => button.Width = 128)
                .TextButton("Lock all", () => Finish(true), button => button.Width = 110)))
            .AttachNode(this);
    }

    protected override void OnShow(AtkUnitBase* addon) {
        if (_profile != manager.ActiveProfile) {
            Cancel();
            return;
        }
        foreach (var kind in Enum.GetValues<NodeKind>()) {
            if (manager.GetOverlay(kind) is not { OverlayConfig.Enabled: true } overlay) {
                continue;
            }
            _overlays.Add(overlay);
            overlay.IsPlacing = true;
            overlay.Preview = PreviewMode.Static;
            overlay.IsLocked = false;
        }
    }

    protected override void OnUpdate(AtkUnitBase* addon) {
        if (_overlays.Count != 0 && _overlays.TrueForAll(overlay => overlay.IsLocked)) {
            Finish(true);
        }
    }

    private void Finish(bool lockAll) {
        if (_profile == null) {
            return;
        }
        EndPlacement(commit: _profile == manager.ActiveProfile, lockAll);
        Close();
    }

    internal void Cancel() {
        EndPlacement();
        Close();
    }

    private void EndPlacement(bool commit = false, bool lockAll = true) {
        _profile = null;
        foreach (var overlay in _overlays) {
            if (!overlay.IsPlacing) {
                continue;
            }
            overlay.IsPlacing = false;
            overlay.Preview = PreviewMode.Live;
            overlay.IsLocked |= lockAll || !commit;
            if (commit) {
                overlay.OverlayConfig.Position = overlay.Position;
            }
            else {
                overlay.Position = overlay.OverlayConfig.Position;
            }
        }
        _overlays.Clear();
    }

    protected override void OnHide(AtkUnitBase* addon) => EndPlacement();
    protected override void OnFinalize(AtkUnitBase* addon) => EndPlacement();
}
