using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Controls.Builders;
using KamiToolKit.Core.Enums;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using StatusTimers.Config;
using StatusTimers.Enums;
using StatusTimers.Nodes.FunctionalNodes;
using StatusTimers.Windows;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using GlobalServices = StatusTimers.Services.Services;

namespace StatusTimers.Nodes.LayoutNodes;

internal static class NodePartSettings {
    private static readonly Dictionary<AnchorTarget, string> Anchors =
        Enum.GetValues<AnchorTarget>().ToDictionary(target => target, target => target.ToString());

    private static readonly Dictionary<FontType, string> Fonts = new() {
        { FontType.Axis, "Axis" },
        { FontType.MiedingerMed, "Miedinger Med" },
        { FontType.Miedinger, "Miedinger" },
        { FontType.TrumpGothic, "Trump Gothic" },
        { FontType.Jupiter, "Jupiter" },
        { FontType.JupiterLarge, "Jupiter Large" }
    };

    private static readonly Dictionary<int, string> TextAlignments = new() {
        { -1, "Native Default" },
        { (int)AlignmentType.Left, "Left" },
        { (int)AlignmentType.Center, "Center" },
        { (int)AlignmentType.Right, "Right" },
        { (int)AlignmentType.TopLeft, "Top Left" },
        { (int)AlignmentType.Top, "Top" },
        { (int)AlignmentType.TopRight, "Top Right" },
        { (int)AlignmentType.BottomLeft, "Bottom Left" },
        { (int)AlignmentType.Bottom, "Bottom" },
        { (int)AlignmentType.BottomRight, "Bottom Right" }
    };

    private static readonly Dictionary<ProgressBarType, string> BarTypes = new() {
        { ProgressBarType.CastLegacy, "Cast (Legacy)" },
        { ProgressBarType.Cast, "Cast" },
        { ProgressBarType.EnemyCast, "Enemy Cast" },
        { ProgressBarType.ToDo, "To Do" },
        { ProgressBarType.PartyListHp, "Party List HP" },
        { ProgressBarType.LimitBreak, "Limit Break" },
        { ProgressBarType.ContentGauge, "Content Gauge" },
        { ProgressBarType.AetherGauge, "Aether Gauge" },
        { ProgressBarType.CustomDeliveries, "Custom Deliveries" },
        { ProgressBarType.ItemInspection, "Item Inspection" },
        { ProgressBarType.CollectableNegotiation, "Collectable Negotiation" },
        { ProgressBarType.GoldSaucerGauge, "Gold Saucer Gauge" },
        { ProgressBarType.BardArrow, "Bard Arrow" },
        { ProgressBarType.ToDoLegacy, "To Do (Legacy)" },
        { ProgressBarType.EnemyCastLegacy, "Enemy Cast (Legacy)" }
    };

    private static readonly Dictionary<ProgressBarColorTreatment, string> ColorTreatments = new() {
        { ProgressBarColorTreatment.LegacyAdditive, "Legacy Additive" },
        { ProgressBarColorTreatment.Auto, "Auto" },
        { ProgressBarColorTreatment.Flat, "Flat Color" },
        { ProgressBarColorTreatment.NativeTint, "Native Tint" }
    };

    private static readonly Dictionary<ProgressBarSizing, string> BarSizes = new() {
        { ProgressBarSizing.ScaleTexture, "Scale texture" },
        { ProgressBarSizing.PreserveEnds, "Preserve ends" }
    };

    public static NodeBuilder BuildNodePart(this NodeBuilder builder, string label,
        StatusTimerOverlayConfig.NodePartConfig part, StatusTimerOverlayConfig.NodePartConfig defaults,
        OverlayManager manager, Action changed, Action<Action> reflow, Action? onVisibilityChanged = null) {
        VerticalListNode? settings = null;
        builder
            .SettingCheckbox($"Show {label}", part.IsVisible, visible => reflow(() => {
                part.IsVisible = visible;
                settings?.IsVisible = visible;
                changed();
                onVisibilityChanged?.Invoke();
            }))
            .Indent(list => {
                if (part.BackgroundEnabled is { } background) {
                    list.SettingCheckbox($"Show {label} background", background, value => {
                        part.BackgroundEnabled = value;
                        changed();
                    });
                }

                if (part.StyleBar is { } bar) {
                    BuildBarSettings(list, bar, defaults.StyleBar, manager, changed, reflow);
                }

                if (part.Style is { } text) {
                    BuildTextSettings(list, text, defaults.Style, manager, changed);
                }

                var anchor = part.Anchor;
                list
                    .NumberPair("Offset X", (int)anchor.OffsetX, value => { anchor.OffsetX = value; changed(); },
                        "Offset Y", (int)anchor.OffsetY, value => { anchor.OffsetY = value; changed(); })
                    .NumberPair("Width", (int)anchor.Width, value => { anchor.Width = value; changed(); },
                        "Height", (int)anchor.Height, value => { anchor.Height = value; changed(); }, allowNegative: false)
                    .ChoiceRow("Anchor", Anchors, anchor.AnchorTo, value => { anchor.AnchorTo = value; changed(); })
                    .BuildAlignment(anchor, manager, changed);
            }, out settings);
        settings.IsVisible = part.IsVisible;
        return builder;
    }

    public static NodeBuilder BuildTimerFormat(this NodeBuilder builder, StatusTimerOverlayConfig config, out VerticalListNode row) {
        var formats = TimerFormats.Formats;
        var selected = formats.FirstOrDefault(pair => pair.Value == config.TimerFormat).Key ?? formats.Keys.First();
        TextInputNode? input = null;
        builder.Indent(content => content.SettingRow("Timer Format", control => control
            .ControlRow(32, fields => fields
                .Combo(formats.Keys.ToList(), selected, key => {
                    config.TimerFormat = formats[key];
                    input?.String = config.TimerFormat;
                }, key => key, dropdown => {
                    dropdown.Width = 240;
                    dropdown.Height = 28;
                    dropdown.Y = 2;
                    dropdown.LayoutFill = LayoutFill.Disabled;
                })
                .Spacer(6)
                .InputText(value => config.TimerFormat = value.ToString(), out input, config.TimerFormat, field => {
                    field.Width = 180;
                    field.Height = 32;
                })), height: 32), out row);
        row.IsVisible = config.Timer.IsVisible;
        return builder;
    }

    private static void BuildTextSettings(NodeBuilder builder, TextStyle text, TextStyle? defaults,
        OverlayManager manager, Action changed) =>
        builder
            .ChoiceRow("Font", Fonts, text.FontType, value => { text.FontType = value; changed(); })
            .NumberRow("Font Size", text.FontSize, value => { text.FontSize = value; changed(); })
            .ChoiceRow("Text Alignment", TextAlignments, text.Alignment is { } alignment ? (int)alignment : -1,
                value => { text.Alignment = value == -1 ? null : (AlignmentType)value; changed(); })
            .ColorSetting("Text Color", text.TextColor, defaults?.TextColor ?? text.TextColor,
                value => { text.TextColor = value; changed(); }, manager)
            .ColorSetting("Text Outline Color", text.TextOutlineColor, defaults?.TextOutlineColor ?? text.TextOutlineColor,
                value => { text.TextOutlineColor = value; changed(); }, manager);

    private static void BuildBarSettings(NodeBuilder builder, BarStyle bar, BarStyle? defaults,
        OverlayManager manager, Action changed, Action<Action> reflow) {
        RatioSplitNode? sizing = null;
        CheckboxNode? showBorder = null;
        RatioSplitNode? borderColor = null;
        RatioSplitNode? backgroundColor = null;
        builder
            .ChoiceRow("Bar Style", BarTypes, bar.BarType, value => reflow(() => {
                bar.BarType = value;
                UpdateVisibleRows();
                changed();
                builder.Build().UpdateLayout();
            }))
            .ChoiceRow("Color Treatment", ColorTreatments, bar.ColorTreatment,
                value => { bar.ColorTreatment = value; changed(); })
            .ChoiceRow("Bar Sizing", BarSizes, bar.Sizing, value => { bar.Sizing = value; changed(); }, out sizing)
            .SettingCheckbox("Fill Right To Left", bar.FillRightToLeft, value => { bar.FillRightToLeft = value; changed(); })
            .SettingCheckbox("Show Border", bar.BorderVisible ?? BarStyleDefaults.BorderVisible,
                value => { bar.BorderVisible = value; changed(); }, out showBorder)
            .ColorSetting("Border Color", bar.BorderColor ?? BarStyleDefaults.BorderColor,
                defaults?.BorderColor ?? bar.BorderColor ?? BarStyleDefaults.BorderColor,
                value => { bar.BorderColor = value; changed(); }, manager, out borderColor)
            .ColorSetting("Progress Color", bar.ProgressColor ?? BarStyleDefaults.ProgressColor,
                defaults?.ProgressColor ?? bar.ProgressColor ?? BarStyleDefaults.ProgressColor,
                value => { bar.ProgressColor = value; changed(); }, manager)
            .ColorSetting("Background Color", bar.BackgroundColor ?? BarStyleDefaults.BackgroundColor,
                defaults?.BackgroundColor ?? bar.BackgroundColor ?? BarStyleDefaults.BackgroundColor,
                value => { bar.BackgroundColor = value; changed(); }, manager, out backgroundColor);
        UpdateVisibleRows();

        void UpdateVisibleRows() {
            var supportsBorder = ProgressBarTypeOptions.SupportsBorder(bar.BarType);
            sizing?.IsVisible = ProgressBarTypeOptions.SupportsPreservingEnds(bar.BarType);
            showBorder?.IsVisible = supportsBorder;
            borderColor?.IsVisible = supportsBorder;
            backgroundColor?.IsVisible = bar.BarType != ProgressBarType.AetherGauge;
        }
    }

    private static NodeBuilder BuildAlignment(this NodeBuilder builder, StatusTimerOverlayConfig.StatusNodeAnchorConfig anchor,
        OverlayManager manager, Action changed) {
        TextButtonNode button = null!;
        return builder.SettingRow("Alignment", control => control.ControlRow(SettingsBuilderExtensions.RowHeight, row => row
            .TextButton(AlignmentPickerAddon.Describe(anchor.Alignment), () =>
                manager.AlignmentPickerInstance?.Show(anchor.Alignment, value => {
                    anchor.Alignment = value;
                    button.String = AlignmentPickerAddon.Describe(value);
                    changed();
                }), out button, node => node.Width = 240)));
    }

    private static NodeBuilder ColorSetting(this NodeBuilder builder, string label, Vector4 value, Vector4 defaultColor,
        Action<Vector4> set, OverlayManager manager) =>
        builder.ColorSetting(label, value, defaultColor, set, manager, out _);

    private static NodeBuilder ColorSetting(this NodeBuilder builder, string label, Vector4 value, Vector4 defaultColor,
        Action<Vector4> set, OverlayManager manager, out RatioSplitNode row) {
        var preview = new ColorPreviewButtonNode {
            Size = new Vector2(28),
            Color = value,
        };
        preview.OnClick = () => _ = GlobalServices.Framework.RunOnTick(() => {
            if (!preview.IsNodeDisposed) {
                manager.ColorPickerInstance?.Show(preview.Color, defaultColor, color => {
                    if (!preview.IsNodeDisposed) {
                        preview.Color = color;
                        set(color);
                    }
                });
            }
        }, delayTicks: 3);

        return builder.SettingRow(label, preview, out row, height: 28);
    }
}
