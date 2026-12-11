using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Controls.Builders;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Layout;
using StatusTimers.Helpers;
using System;
using System.Numerics;

namespace StatusTimers.Nodes.LayoutNodes;

internal static class SettingsBuilderExtensions {
    internal const float LabelRatio = 0.26f;
    internal const float RowHeight = 24;

    public static NodeBuilder SectionHeading(this NodeBuilder builder, string label) =>
        builder.Text(label, text => {
            ((TextNode)text).Size = new Vector2(120, TextStyles.Header.Height);
            text.FontSize = TextStyles.Defaults.FontSize;
            text.TextColor = TextStyles.Header.TextColor;
            text.TextOutlineColor = TextStyles.Defaults.OutlineColor;
            text.TextFlags = TextStyles.Defaults.Flags;
        });

    public static NodeBuilder Indent(this NodeBuilder builder, Action<NodeBuilder> build) =>
        builder.Indent(build, out _);

    public static NodeBuilder Indent(this NodeBuilder builder, Action<NodeBuilder> build, out VerticalListNode group) {
        var column = new NodeBuilder<IndentedSettingsListNode>();
        group = column.Build();
        group.Width = builder.Build().Width;
        group.LayoutFill = LayoutFill.Disabled;
        group.StretchWidth = false;
        group.FitContents = true;
        group.ItemSpacing = 2;
        build(column);
        return builder.AddNode(group);
    }

    public static NodeBuilder SettingsRow(this NodeBuilder builder, float[] widths, params Action<NodeBuilder>[] columns) =>
        builder.SettingsRow(widths, RowHeight, columns);

    public static NodeBuilder ControlRow(this NodeBuilder builder, float height, Action<NodeBuilder> controls,
        float spacing = 0, float leadingSpace = 0) =>
        builder.HorizontalList(row => {
            var layout = row.Build();
            layout.ItemSpacing = spacing;
            layout.FirstItemSpacing = leadingSpace;
            controls(row);
        }, layout => {
            layout.FitHeight = false;
            layout.Height = height;
            layout.LayoutFill = LayoutFill.Disabled;
        });

    public static NodeBuilder SettingsRow(this NodeBuilder builder, float[] widths, float height, params Action<NodeBuilder>[] columns) =>
        builder.SettingsRow(widths, height, out _, columns);

    internal static NodeBuilder SettingsRow(this NodeBuilder builder, float[] widths, float height,
        out RatioSplitNode row, params Action<NodeBuilder>[] columns) {
        builder.RatioSplit(widths, out row, split => {
            split.Width = builder.Build().Width;
            split.Height = height;
            split.ShowSeparators = false;
            split.FitContents = false;
            split.LayoutFill = LayoutFill.Disabled;
        }, columns);
        row.ItemSpacing = 0;
        return builder;
    }

    public static NodeBuilder SettingRow(this NodeBuilder builder, string label, Action<NodeBuilder> control, float height = RowHeight) =>
        builder.SettingRow(label, control, out _, out _, height);

    public static NodeBuilder SettingRow(this NodeBuilder builder, string label, Action<NodeBuilder> control,
        out TextNode caption, float height = RowHeight) =>
        builder.SettingRow(label, control, out _, out caption, height);

    internal static NodeBuilder SettingRow(this NodeBuilder builder, string label, NodeBase control, out RatioSplitNode row, float height) =>
        builder.SettingRow(label, column => column.ControlRow(height, list => list.AddNode(control)),
            out row, out _, height);

    internal static NodeBuilder SettingRow(this NodeBuilder builder, string label, Action<NodeBuilder> control,
        out RatioSplitNode row, out TextNode caption, float height) {
        var text = CreateLabel(label, height);
        caption = text;
        return builder.SettingsRow([LabelRatio, 1 - LabelRatio], height, out row,
            column => column.AddNode(text), control);
    }

    public static NodeBuilder SettingLabel(this NodeBuilder builder, string label, float height = RowHeight) =>
        builder.SettingLabel(label, out _, height);

    public static NodeBuilder SettingLabel(this NodeBuilder builder, string label, out TextNode node, float height = RowHeight) {
        node = CreateLabel(label, height);
        return builder.AddNode(node);
    }

    private static TextNode CreateLabel(string label, float height) => new() {
        String = label,
        Height = height,
        FontSize = TextStyles.Defaults.FontSize,
        TextColor = TextStyles.OptionLabel.TextColor,
        TextOutlineColor = TextStyles.Defaults.OutlineColor,
        TextFlags = TextStyles.Defaults.Flags,
        AlignmentType = AlignmentType.Left,
    };

    private sealed class IndentedSettingsListNode : VerticalListNode {
        private const float Indentation = 18;

        protected override void OnUpdateSizes() {
            foreach (var node in Nodes) {
                node.Width = Math.Max(0, Width - Indentation);
            }
            base.OnUpdateSizes();
        }

        protected override void OnUpdateLayout() {
            base.OnUpdateLayout();
            foreach (var node in Nodes) {
                node.X = Indentation;
            }
        }
    }
}
