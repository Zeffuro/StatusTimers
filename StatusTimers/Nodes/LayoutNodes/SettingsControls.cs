using KamiToolKit.Controls.Builders;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Interfaces.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using static StatusTimers.Nodes.LayoutNodes.SettingsBuilderExtensions;

namespace StatusTimers.Nodes.LayoutNodes;

internal static class SettingsControls {
    private const float NumberRatio = 0.22f;
    private const float ChoiceHeight = 28;
    private const float ArrowSize = 18;
    private const float ArrowGap = 4;

    public static NodeBuilder SettingCheckbox(this NodeBuilder builder, string label, bool value, Action<bool> set,
        string? tooltip = null) =>
        builder.SettingCheckbox(label, value, set, out _, tooltip);

    public static NodeBuilder SettingCheckbox(this NodeBuilder builder, string label, bool value, Action<bool> set,
        out CheckboxNode node, string? tooltip = null) =>
        builder.Checkbox(label, value, set, out node, checkbox => {
            checkbox.Width = 360;
            checkbox.Height = 20;
            if (tooltip != null) {
                checkbox.TextTooltip = tooltip;
            }
        });

    public static HorizontalListNode OverlayCheckbox(string label, bool value, Action<bool> set) {
        var builder = new NodeBuilder<HorizontalListNode>();
        var row = builder.Build();
        row.Size = new Vector2(300, RowHeight);
        row.X = 18;
        row.LayoutFill = LayoutFill.Disabled;
        builder.Checkbox(label, value, set, checkbox => {
            checkbox.Width = 300;
            checkbox.Height = 20;
        });
        return row;
    }

    public static NodeBuilder NumberField(this NodeBuilder builder, int value, Action<int> set, bool allowNegative = true) =>
        builder.NumberField(value, set, out _, allowNegative);

    public static NodeBuilder NumberField(this NodeBuilder builder, int value, Action<int> set, out NumericInputNode field,
        bool allowNegative = true) =>
        builder.InputInt(value, allowNegative ? -99999 : 0, 99999, set, out field, input => input.Height = RowHeight);

    public static NodeBuilder NumberRow(this NodeBuilder builder, string label, int value, Action<int> set) =>
        builder.SettingsRow([LabelRatio, NumberRatio, 1 - LabelRatio - NumberRatio],
            caption => caption.SettingLabel(label),
            control => control.NumberField(value, set),
            _ => { });

    public static NodeBuilder NumberPair(this NodeBuilder builder, string firstLabel, int firstValue, Action<int> setFirst,
        string secondLabel, int secondValue, Action<int> setSecond, bool allowNegative = true) =>
        builder.SettingsRow([LabelRatio, NumberRatio, 1 - 2 * (LabelRatio + NumberRatio), LabelRatio, NumberRatio],
            left => left.SettingLabel(firstLabel),
            left => left.NumberField(firstValue, setFirst, allowNegative),
            _ => { },
            right => right.SettingLabel(secondLabel),
            right => right.NumberField(secondValue, setSecond, allowNegative));

    public static NodeBuilder ChoiceRow<T>(this NodeBuilder builder, string label, IReadOnlyDictionary<T, string> labels,
        T value, Action<T> select) where T : struct =>
        builder.ChoiceRow(label, labels, value, select, out _);

    public static NodeBuilder ChoiceRow<T>(this NodeBuilder builder, string label, IReadOnlyDictionary<T, string> labels,
        T value, Action<T> select, out RatioSplitNode row) where T : struct =>
        builder.SettingRow(label, control => control.SteppedChoice(labels, value, select), out row, out _, ChoiceHeight);

    public static NodeBuilder Choice<T>(this NodeBuilder builder, IReadOnlyDictionary<T, string> labels,
        T value, Action<T> select) where T : struct =>
        builder.Combo(labels.Keys.ToList(), value, select,
            item => labels.TryGetValue(item, out var label) ? label : item.ToString(),
            dropdown => dropdown.Height = ChoiceHeight);

    private static NodeBuilder SteppedChoice<T>(this NodeBuilder builder, IReadOnlyDictionary<T, string> labels,
        T value, Action<T> select) where T : struct {
        DropDownNode<T> dropdown = null!;
        return builder.ControlRow(ChoiceHeight, content => content
            .CircleButton(CircleButtonIcon.LeftArrow, () => Step(-1), arrow => ConfigureArrow(arrow, "Previous option"))
            .Combo(labels.Keys.ToList(), value, select,
                item => labels.TryGetValue(item, out var label) ? label : item.ToString(), out dropdown, combo => {
                    combo.Height = ChoiceHeight;
                    combo.MaxListOptions = 8;
                })
            .CircleButton(CircleButtonIcon.RightArrow, () => Step(1), arrow => ConfigureArrow(arrow, "Next option")),
            spacing: ArrowGap, leadingSpace: -ArrowSize - ArrowGap);

        void Step(int direction) {
            var choices = dropdown.Options;
            if (!dropdown.IsEnabled || choices.Count < 2) {
                return;
            }

            var index = choices.IndexOf(dropdown.SelectedOption);
            if (index < 0) {
                index = direction > 0 ? choices.Count - 1 : 0;
            }

            var next = choices[(index + direction + choices.Count) % choices.Count];
            dropdown.Collapse(false);
            dropdown.SetValueSilent(next);
            dropdown.OnOptionSelected?.Invoke(next);
        }
    }

    private static void ConfigureArrow(ICircleButtonNode arrow, string tooltip) {
        arrow.Size = new Vector2(ArrowSize);
        arrow.Y = (ChoiceHeight - ArrowSize) / 2;
        arrow.TextTooltip = tooltip;
    }
}
