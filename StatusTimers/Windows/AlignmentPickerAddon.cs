using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Controls.Builders;
using KamiToolKit.Core.Primitives;
using StatusTimers.Enums;
using StatusTimers.Nodes.LayoutNodes;
using System;
using System.Linq;

namespace StatusTimers.Windows;

internal sealed class AlignmentPickerAddon : NativeAddon {
    private static readonly (AnchorAlignment Flag, string Label)[] Horizontal = [
        (AnchorAlignment.Left, "Left"),
        (AnchorAlignment.Right, "Right"),
        (AnchorAlignment.HorizontalCenter, "HCenter"),
        (AnchorAlignment.Center, "Center")
    ];

    private static readonly (AnchorAlignment Flag, string Label)[] Vertical = [
        (AnchorAlignment.Top, "Top"),
        (AnchorAlignment.Bottom, "Bottom"),
        (AnchorAlignment.VerticalCenter, "VCenter")
    ];

    private AnchorAlignment _alignment;
    private Action<AnchorAlignment>? _onConfirmed;

    public static string Describe(AnchorAlignment alignment) {
        var active = Horizontal.Concat(Vertical)
            .Where(item => alignment.HasFlag(item.Flag))
            .Select(item => item.Label)
            .ToArray();
        return active.Length switch {
            0 => "None",
            > 4 => $"{active.Length} selected",
            _ => string.Join(", ", active)
        };
    }

    public unsafe void Show(AnchorAlignment alignment, Action<AnchorAlignment> onConfirmed) {
        if (InternalAddon != null) {
            return;
        }

        _alignment = alignment;
        _onConfirmed = onConfirmed;
        Open();
    }

    public unsafe void Cancel() {
        _onConfirmed = null;
        if (InternalAddon != null) {
            Close();
        }
    }

    protected override void OnSetup(AtkUnitBase* addon, Span<AtkValue> atkValueSpan) {
        NativeUiBuilder.Create(ContentSize, ContentStartPosition, builder => builder
            .RatioSplit([0.5f, 0.5f], split => {
                split.ShowSeparators = false;
                split.FitContents = false;
                split.Height = 108;
            }, left => BuildFlags(left, "Horizontal", Horizontal),
                right => BuildFlags(right, "Vertical", Vertical))
            .Spacer(6)
            .RatioSplit([0.48f, 0.04f, 0.48f], split => split.ShowSeparators = false,
                confirm => confirm.TextButton("Confirm", Confirm),
                _ => { },
                cancel => cancel.TextButton("Cancel", Cancel)))
            .AttachNode(this);
    }

    protected override void OnHide(AtkUnitBase* addon) => _onConfirmed = null;

    private void BuildFlags(NodeBuilder column, string title, (AnchorAlignment Flag, string Label)[] flags) {
        column.Build().ItemSpacing = 2;
        column.SettingLabel(title);
        foreach (var (flag, label) in flags) {
            column.SettingCheckbox(label, _alignment.HasFlag(flag), enabled =>
                _alignment = enabled ? _alignment | flag : _alignment & ~flag);
        }
    }

    private void Confirm() {
        _onConfirmed?.Invoke(_alignment);
        Cancel();
    }
}
