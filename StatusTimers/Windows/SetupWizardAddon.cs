using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Controls.Builders;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using StatusTimers.Config;
using StatusTimers.Enums;
using StatusTimers.Helpers;
using StatusTimers.Nodes.LayoutNodes;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace StatusTimers.Windows;

internal sealed class SetupWizardAddon(OverlayManager manager) : NativeAddon {
    private static readonly Dictionary<BuiltInPreset, string> Presets =
        BuiltInPresetCatalog.All.ToDictionary(preset => preset, preset => preset.Name);

    private static readonly Dictionary<SetupLayout, string> Layouts = new() {
        [SetupLayout.Off] = "Off",
        [SetupLayout.Classic] = "Classic",
        [SetupLayout.Icons] = "Compact Icons",
        [SetupLayout.Bars] = "Bars"
    };

    private readonly Dictionary<NodeKind, SetupLayout> _layouts = [];
    private VerticalListNode _root = null!;
    private VerticalListNode _presets = null!;
    private VerticalListNode _custom = null!;
    private HorizontalListNode _barStyle = null!;
    private TextInputNode _name = null!;
    private TextNode _previewTitle = null!;
    private TextButtonNode _finish = null!;
    private SetupPreviewNode _preview = null!;
    private BuiltInPreset _preset = BuiltInPresetCatalog.All[0];
    private ProgressBarType _barType;
    private bool _multiDoT;
    private int _scale;
    private long _refreshAt;
    private bool _closing = true;

    protected override void OnSetup(AtkUnitBase* addon, Span<AtkValue> values) {
        _preset = BuiltInPresetCatalog.All[0];
        _multiDoT = true;
        _scale = 100;
        _barType = ProgressBarType.Cast;
        _layouts[NodeKind.Combined] = SetupLayout.Off;
        _layouts[NodeKind.Buffs] = SetupLayout.Icons;
        _layouts[NodeKind.Debuffs] = SetupLayout.Bars;
        _layouts[NodeKind.MultiDoT] = SetupLayout.Bars;
        _preview = new SetupPreviewNode();

        var size = ContentSize - new Vector2(16, 8);
        _root = (VerticalListNode)NativeUiBuilder.Create(size, ContentStartPosition + new Vector2(8, 0), builder => builder
            .TabBar((TabBarBuilder tabs) => tabs
                .AddTab("Presets", () => ShowCustom(false))
                .AddTab("Custom", () => ShowCustom(true)))
            .Spacer(4)
            .SettingRow("Profile name", row => row.ProfileNameInput(out _name), 28)
            .SettingsGroup(size.X, BuildPresets, out _presets)
            .SettingsGroup(size.X, BuildCustom, out _custom)
            .SettingRow("Scale (%)", control => control.IntSlider(_scale, 50, 150,
                value => {
                    _scale = value;
                    _preview.FitSamples(value);
                }, slider => slider.Step = 5))
            .Separator()
            .SettingLabel("Enabled overlays", out _previewTitle)
            .AddNode(_preview)
            .Separator()
            .ControlRow(row => row
                .TextButton(manager.SetupPending ? "Skip" : "Cancel", Close, button => button.Width = 110)
                .AddNode(new HorizontalListNode())
                .TextButton("Finish", Finish, out _finish, button => button.Width = 128)));
        _root.ItemSpacing = 4;
        _name.PlaceholderString = "Optional";
        _name.ShowPlaceholderString = true;
        _root.AttachNode(this);
        _closing = false;
        ShowCustom(false);
    }

    private void BuildPresets(NodeBuilder builder) => builder
        .ChoiceRow("Layout", Presets, _preset, preset => {
            _preset = preset;
            QueuePreview();
        })
        .SettingCheckbox("Include MultiDoT", _multiDoT, value => {
            _multiDoT = value;
            QueuePreview();
        }, "Track your damage over time effects on enemies.");

    private void BuildCustom(NodeBuilder builder) {
        foreach (var (kind, layout) in _layouts) {
            builder.ChoiceRow(kind.ToString(), Layouts, layout, value => {
                _layouts[kind] = value;
                UpdateLayout();
            });
        }
        builder.ChoiceRow("Bar style", NodePartSettings.BarTypes, _barType, value => {
            _barType = value;
            QueuePreview();
        }, out _barStyle);
    }

    private void ShowCustom(bool custom) {
        ConfigurationWindow.CollapseDropdowns(_root);
        _presets.IsVisible = !custom;
        _custom.IsVisible = custom;
        UpdateLayout();
    }

    private void UpdateLayout() {
        var bars = _layouts.Values.Any(layout => layout is SetupLayout.Bars or SetupLayout.Classic);
        if (_barStyle.IsVisible != bars) {
            ConfigurationWindow.CollapseDropdowns(_barStyle);
            _barStyle.IsVisible = bars;
            _custom.UpdateLayout();
        }
        _root.UpdateLayout();
        _finish.IsEnabled = !_custom.IsVisible || _layouts.Values.Any(layout => layout != SetupLayout.Off);
        if (!_finish.IsEnabled) {
            _previewTitle.String = "Choose a layout for at least one overlay.";
            _preview.Clear();
            return;
        }
        QueuePreview();
    }

    private void QueuePreview() {
        _previewTitle.String = _custom.IsVisible ? CustomPreviewTitle() : _preset.Description;
        _refreshAt = Environment.TickCount64 + 125;
    }

    private string CustomPreviewTitle() {
        var combined = _layouts[NodeKind.Combined] != SetupLayout.Off;
        var separate = _layouts[NodeKind.Buffs] != SetupLayout.Off || _layouts[NodeKind.Debuffs] != SetupLayout.Off;
        return combined && separate ? "Combined also shows buffs and debuffs." : "Enabled overlays";
    }

    private OverlaySetup CreateSetup() => _custom.IsVisible
        ? BuiltInPresetCatalog.CreateCustom(manager.CurrentSetup(), _scale, _layouts, _barType)
        : BuiltInPresetCatalog.Create(_preset.Id, manager.CurrentSetup(), _multiDoT, _scale);

    protected override void OnShow(AtkUnitBase* addon) {
        if (!_closing) {
            manager.OnSetupShown();
        }
    }

    protected override void OnUpdate(AtkUnitBase* addon) {
        if (_closing || !_finish.IsEnabled) {
            return;
        }
        if (_refreshAt != 0 && Environment.TickCount64 >= _refreshAt) {
            _refreshAt = 0;
            _preview.Show(CreateSetup());
        }
        _preview.Tick();
    }

    private void Finish() {
        if (_closing || !_finish.IsEnabled) {
            return;
        }
        ImportExportResetHelper.Run(() => {
            var message = manager.CreateProfile(CreateSetup(), _custom.IsVisible ? "Custom" : _preset.Name, _name.String.ToString());
            _closing = true;
            Close();
            return message;
        });
    }

    protected override void OnHide(AtkUnitBase* addon) {
        _closing = true;
        ConfigurationWindow.CollapseDropdowns(_root);
    }

    protected override void OnFinalize(AtkUnitBase* addon) {
        _closing = true;
        _root = _presets = _custom = null!;
        _barStyle = null!;
        _name = null!;
        _previewTitle = null!;
        _finish = null!;
        _preview = null!;
    }
}
