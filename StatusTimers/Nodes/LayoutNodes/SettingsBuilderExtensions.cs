using KamiToolKit.Controls.Builders;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Interfaces.Nodes;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Layout;
using StatusTimers.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace StatusTimers.Nodes.LayoutNodes;

internal static class SettingsBuilderExtensions {
    internal const float LabelRatio = 0.26f;
    internal const float RowHeight = 24;

    public static NodeBuilder SectionHeading(this NodeBuilder builder, string label) =>
        builder.Spacer(10).Text(label, text => {
            StyleLabel(text);
            ((TextNode)text).Size = new Vector2(120, TextStyles.Header.Height);
            text.TextColor = TextStyles.Header.TextColor;
        });

    public static NodeBuilder Indent(this NodeBuilder builder, Action<NodeBuilder> build) =>
        builder.Indent(build, out _);

    public static NodeBuilder Indent(this NodeBuilder builder, Action<NodeBuilder> build, out VerticalListNode group) =>
        builder.SettingsGroup(builder.Build().Width, build, out group, indented: true);

    public static NodeBuilder SettingsGroup(this NodeBuilder builder, float width, Action<NodeBuilder> build,
        out VerticalListNode group, bool indented = false) {
        var column = new NodeBuilder<SettingsList>();
        var list = column.Build();
        list.Width = width;
        list.LayoutFill = LayoutFill.Disabled;
        list.StretchWidth = false;
        list.FitContents = true;
        list.ItemSpacing = indented ? 2 : 3;
        if (indented) {
            list.Alignment = VerticalListAlignment.Right;
        }
        group = list;
        build(column);
        return builder.AddNode(group);
    }

    public static NodeBuilder SettingsRow(this NodeBuilder builder, float[] widths, params Action<NodeBuilder>[] columns) =>
        builder.SettingsRow(widths, RowHeight, columns);

    public static NodeBuilder ControlRow(this NodeBuilder builder, Action<NodeBuilder> controls, float height = 28) =>
        builder.HorizontalList(row => {
            row.Build().ItemSpacing = 6;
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

    internal static NodeBuilder FixedSettingRow(this NodeBuilder builder, string label, Action<NodeBuilder> control,
        out RatioSplitNode row, float height = RowHeight) =>
        builder.SettingRow(label, column => {
            ((IVerticalListNode)column.Build()).StretchWidth = false;
            control(column);
        }, out row, out _, height);

    internal static NodeBuilder SettingRow(this NodeBuilder builder, string label, Action<NodeBuilder> control,
        out RatioSplitNode row, out TextNode caption, float height = RowHeight) {
        TextNode text = null!;
        builder.SettingsRow([LabelRatio, 1 - LabelRatio], height, out row,
            column => column.SettingLabel(label, out text, height), control);
        caption = text;
        return builder;
    }

    public static NodeBuilder SettingLabel(this NodeBuilder builder, string label, float height = RowHeight) =>
        builder.SettingLabel(label, out _, height);

    public static NodeBuilder SettingLabel(this NodeBuilder builder, string label, out TextNode node, float height = RowHeight) =>
        builder.Text(label, out node, text => {
            StyleLabel(text);
            ((TextNode)text).Height = height;
            text.TextColor = TextStyles.OptionLabel.TextColor;
        });

    private static void StyleLabel(ITextNode text) {
        text.FontSize = TextStyles.Defaults.FontSize;
        text.TextOutlineColor = TextStyles.Defaults.OutlineColor;
        text.TextFlags = TextStyles.Defaults.Flags;
    }

    private sealed class SettingsList : VerticalListNode {
        private const float Indentation = 18;

        public override IEnumerable<NodeBase> NavigationChildren =>
            IsVisible ? Nodes.Where(node => node.IsVisible) : [];

        protected override void OnUpdateSizes() {
            if (Alignment == VerticalListAlignment.Right) {
                foreach (var node in Nodes) {
                    node.Width = Math.Max(0, Width - Indentation);
                }
            }
            base.OnUpdateSizes();
        }
    }
}
