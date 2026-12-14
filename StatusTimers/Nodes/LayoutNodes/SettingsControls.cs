using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Controls.Builders;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Interfaces;
using KamiToolKit.Core.Interfaces.Nodes;
using KamiToolKit.Core.Primitives;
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

    public static NodeBuilder OverlayCheckbox(this NodeBuilder builder, string label, bool value, Action<bool> set) =>
        builder.HorizontalList(row => row.Checkbox(label, value, set, checkbox => checkbox.Size = new Vector2(300, 20)), layout => {
            layout.FitHeight = false;
            layout.Size = new Vector2(300, RowHeight);
            layout.LayoutFill = LayoutFill.Disabled;
        });

    public static NodeBuilder NumberField(this NodeBuilder builder, int value, Action<int> set, bool allowNegative = true) =>
        builder.NumberField(value, set, out _, allowNegative);

    public static NodeBuilder NumberField(this NodeBuilder builder, int value, Action<int> set, out NumericInputNode field,
        bool allowNegative = true) =>
        builder.InputInt(value, allowNegative ? -99999 : 0, 99999, set, out field);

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
        T value, Action<T> select) where T : notnull =>
        builder.ChoiceRow(label, labels, value, select, out _);

    public static NodeBuilder ChoiceRow<T>(this NodeBuilder builder, string label, IReadOnlyDictionary<T, string> labels,
        T value, Action<T> select, out HorizontalListNode row) where T : notnull {
        var content = new NodeBuilder<ChoiceLayout<T>>();
        var layout = content.Build();
        layout.Size = new Vector2(builder.Build().Width, RowHeight);
        layout.LayoutFill = LayoutFill.Disabled;
        layout.ItemSpacing = ArrowGap;

        DropDownNode<T> dropdown = null!;
        content
            .SettingLabel(label, out var caption)
            .CircleButton(CircleButtonIcon.LeftArrow, () => Step(-1), arrow => ConfigureArrow(arrow, "Previous option"))
            .Choice(labels, value, select, out dropdown)
            .CircleButton(CircleButtonIcon.RightArrow, () => Step(1), arrow => ConfigureArrow(arrow, "Next option"));
        caption.TextFlags |= TextFlags.Ellipsis;
        dropdown.LayoutFill = LayoutFill.Disabled;
        dropdown.MaxListOptions = 8;
        row = layout;
        return builder.AddNode(row);

        void Step(int direction) {
            var choices = dropdown.Options;
            if (!layout.IsVisible || !layout.ShowArrows || !dropdown.IsEnabled || choices.Count < 2) {
                return;
            }

            var index = dropdown.SelectedOption is { } selected ? choices.IndexOf(selected) : -1;
            if (index < 0) {
                index = direction > 0 ? choices.Count - 1 : 0;
            }

            var next = choices[(index + direction + choices.Count) % choices.Count];
            dropdown.Collapse(false);
            dropdown.SetValueSilent(next);
            dropdown.OnOptionSelected?.Invoke(next);
        }
    }

    public static NodeBuilder Choice<T>(this NodeBuilder builder, IReadOnlyDictionary<T, string> labels,
        T value, Action<T> select) where T : notnull =>
        builder.Choice(labels, value, select, out _);

    private static NodeBuilder Choice<T>(this NodeBuilder builder, IReadOnlyDictionary<T, string> labels,
        T value, Action<T> select, out DropDownNode<T> dropdown) where T : notnull =>
        builder.Combo(labels.Keys.ToList(), value, select,
            item => labels.TryGetValue(item, out var label) ? label : item.ToString(), out dropdown);

    private static void ConfigureArrow(ICircleButtonNode arrow, string tooltip) {
        arrow.Size = new Vector2(ArrowSize);
        arrow.Y = (RowHeight - ArrowSize) / 2;
        arrow.TextTooltip = tooltip;
    }

    private sealed class ChoiceLayout<T> : HorizontalListNode where T : notnull {
        private const float MaxWidth = 360;
        private const float MinLabelWidth = 92;
        private const float MinDropdownWidth = 96;

        public bool ShowArrows { get; private set; }

        public override IEnumerable<NodeBase> NavigationChildren => IsVisible ? Nodes.Where(node => node.IsVisible) : [];

        protected override void OnUpdateSizes() {
            if (Nodes is not [var label, var previous, DropDownNode<T> dropdown, var next]) {
                return;
            }

            var controlX = MathF.Floor(Width * LabelRatio);
            var available = Math.Min(MaxWidth, Width - controlX);
            ShowArrows = dropdown.Options.Count > 1 && controlX >= MinLabelWidth + ArrowSize + 2 * ArrowGap
                && available >= MinDropdownWidth + ArrowSize + ArrowGap;
            previous.IsVisible = next.IsVisible = ShowArrows;

            var arrowSpace = ShowArrows ? ArrowSize + ArrowGap : 0;
            var labelWidth = Math.Max(0, controlX - ArrowGap - arrowSpace);
            var dropdownWidth = available - arrowSpace;
            if (label.Width != labelWidth) {
                label.Width = labelWidth;
            }
            if (dropdown.Width != dropdownWidth) {
                dropdown.Width = dropdownWidth;
            }
        }

        protected override IEnumerable<INavigationTarget> GetNavigationTargets(NavigationEdge edge) =>
            IsVisible && ShowArrows && edge is NavigationEdge.Top or NavigationEdge.Bottom &&
            Nodes is [_, CircleButtonNode previous, INavigationTarget dropdown, CircleButtonNode next]
                ? [dropdown, previous, next]
                : base.GetNavigationTargets(edge);
    }
}
