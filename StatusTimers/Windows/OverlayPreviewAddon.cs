using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Controls.Builders;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using StatusTimers.Enums;
using StatusTimers.Models;
using StatusTimers.Nodes.LayoutNodes;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace StatusTimers.Windows;

internal sealed class OverlayPreviewAddon(ConfigurationWindow owner, OverlayManager manager) : NativeAddon {
    private readonly List<PreviewRow> _rows = [];
    private bool _requested;
    private bool _positioned;
    private PreviewMode _mode;

    internal unsafe void TogglePreview() {
        if (InternalAddon != null) {
            Stop();
        }
        else if (owner.IsOpen) {
            _requested = true;
            Open();
            _requested = InternalAddon != null;
        }
    }

    protected override unsafe void OnSetup(AtkUnitBase* addon, Span<AtkValue> values) {
        AtkUnitBase* parent = owner;
        if (!_requested || parent == null || !owner.IsOpen) {
            return;
        }

        _mode = PreviewMode.Static;
        var size = ContentSize - new Vector2(16, 8);
        NativeUiBuilder.Create(size, ContentStartPosition + new Vector2(8, 0), builder => {
            builder.Build().ItemSpacing = 4;
            builder.ControlRow(row => row
                .TextButton("Static", () => SetMode(PreviewMode.Static), button => button.Width = 108)
                .TextButton("Moving", () => SetMode(PreviewMode.Moving), button => button.Width = 108)
                .TextButton("Refresh", Refresh, button => button.Width = 108))
                .Separator();
            foreach (var kind in Enum.GetValues<NodeKind>()) {
                if (manager.GetOverlay(kind) is { } overlay) {
                    AddRow(builder, kind, overlay);
                }
            }
            builder.AddNode(new VerticalListNode())
                .SettingsRow([0.5f, 0.5f], 28,
                    left => left.TextButton("Move all", () => LockAll(false)),
                    right => right.TextButton("Lock all", () => LockAll(true)));
        }).AttachNode(this);

        if (!_positioned) {
            var screen = (Vector2)AtkStage.Instance()->ScreenSize;
            var limit = Vector2.Max(Vector2.Zero, screen - Size * addon->Scale);
            var x = parent->X + owner.Size.X * parent->Scale + 4;
            if (x > limit.X) {
                x = parent->X - Size.X * addon->Scale - 4;
            }
            SetWindowPosition(Vector2.Clamp(new Vector2(x, parent->Y), Vector2.Zero, limit));
            _positioned = true;
        }
        SetMode(_mode);
    }

    private void AddRow(NodeBuilder builder, NodeKind kind, StatusTimerOverlayNode<StatusKey> overlay) {
        DropDownNode<PreviewMode> mode = null!;
        TextButtonNode move = null!;
        builder.SettingsRow([0.29f, 0.46f, 0.25f],
            label => label.SettingLabel(kind.ToString()),
            choice => choice.Combo([PreviewMode.Live, PreviewMode.Static, PreviewMode.Moving], _mode,
                value => overlay.Preview = value, value => value.ToString(), out mode),
            button => button.TextButton("Move", () => overlay.IsLocked = !overlay.IsLocked, out move));
        _rows.Add(new PreviewRow(overlay, mode, move));
    }

    private void SetMode(PreviewMode mode) {
        _mode = mode;
        foreach (var row in _rows) {
            row.Overlay.Preview = row.Overlay.OverlayConfig.Enabled ? mode : PreviewMode.Live;
        }
    }

    private void Refresh() {
        SetMode(PreviewMode.Static);
        foreach (var row in _rows) {
            row.Overlay.RefreshSamples?.Invoke();
        }
    }

    private void LockAll(bool locked) {
        foreach (var row in _rows) {
            row.Overlay.IsLocked = locked || !row.Overlay.OverlayConfig.Enabled;
        }
    }

    protected override void OnUpdate(AtkUnitBase* addon) {
        if (_rows.Count == 0) {
            Stop();
            return;
        }
        foreach (var (overlay, mode, move) in _rows) {
            var enabled = overlay.OverlayConfig.Enabled;
            if (mode.IsEnabled != enabled) {
                mode.Collapse(false);
                mode.IsEnabled = move.IsEnabled = enabled;
                overlay.Preview = enabled ? _mode : PreviewMode.Live;
            }
            if (mode.SelectedOption != overlay.Preview) {
                mode.SetValueSilent(overlay.Preview);
            }
            var label = overlay.IsLocked ? "Move" : "Lock";
            if (move.String != label) {
                move.String = label;
            }
        }
    }

    internal void Stop() {
        if (!_requested) {
            return;
        }
        EndPreview();
        Close();
    }

    private void EndPreview() {
        _requested = false;
        foreach (var row in _rows) {
            row.Mode.Collapse(false);
            row.Overlay.Preview = PreviewMode.Live;
        }
        _rows.Clear();
    }

    protected override void OnHide(AtkUnitBase* addon) => EndPreview();
    protected override void OnFinalize(AtkUnitBase* addon) => EndPreview();

    private sealed record PreviewRow(StatusTimerOverlayNode<StatusKey> Overlay, DropDownNode<PreviewMode> Mode, TextButtonNode Move);
}
