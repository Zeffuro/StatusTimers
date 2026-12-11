using KamiToolKit.Controls.Builders;
using KamiToolKit.UI.Nodes;
using StatusTimers.Enums;
using StatusTimers.Models;
using StatusTimers.Windows;
using System.Collections.Generic;

namespace StatusTimers.Nodes.LayoutNodes;

internal static class VisualSettings {
    private static readonly Dictionary<GrowDirection, string> Directions = new() {
        { GrowDirection.DownRight, "Down and Right" },
        { GrowDirection.DownLeft, "Down and Left" },
        { GrowDirection.UpRight, "Up and Right" },
        { GrowDirection.UpLeft, "Up and Left" }
    };

    public static NodeBuilder BuildVisualSettings(this NodeBuilder builder, StatusTimerOverlayNode<StatusKey> overlay) {
        var config = overlay.OverlayConfig;
        TextNode? perLineLabel = null;
        return builder
            .SectionHeading("Visual Settings")
            .Spacer(4)
            .Indent(list => list
                .SettingsRow([0.52f, 0.48f],
                    left => left.SettingCheckbox("Locked", overlay.IsLocked, value => overlay.IsLocked = value,
                        "When locked, the overlay cannot be moved."),
                    right => right.SettingCheckbox("Preview Mode", overlay.IsPreviewEnabled, value => overlay.IsPreviewEnabled = value,
                        "When enabled, will show random statuses to test with."))
                .NumberPair("Container Width", config.RowWidth, value => config.RowWidth = value,
                    "Container Height", config.RowHeight, value => config.RowHeight = value, allowNegative: false)
                .NumberPair("Horizontal Padding", config.StatusHorizontalPadding, value => config.StatusHorizontalPadding = value,
                    "Vertical Padding", config.StatusVerticalPadding, value => config.StatusVerticalPadding = value, allowNegative: false)
                .SettingRow("Scale",
                    control => control.IntSlider(config.ScaleInt, 5, 200, value => config.ScaleInt = value, slider => slider.Step = 5))
                .SettingRow($"Statuses per {(config.FillRowsFirst ? "row" : "column")}",
                    control => control.IntSlider(config.ItemsPerLine, 1, 30, value => config.ItemsPerLine = value),
                    out perLineLabel)
                .SettingRow("Max statuses displayed",
                    control => control.IntSlider(config.MaxStatuses, 1, 30, value => config.MaxStatuses = value))
                .SettingCheckbox("Fill columns first", !config.FillRowsFirst, value => {
                    config.FillRowsFirst = !value;
                    perLineLabel?.String = $"Statuses per {(value ? "column" : "row")}";
                })
                .ChoiceRow("Grow direction", Directions, config.GrowDirection, value => config.GrowDirection = value)
                .SettingCheckbox("Animations enabled", config.AnimationsEnabled, value => config.AnimationsEnabled = value));
    }
}
