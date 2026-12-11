using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Controls.Builders;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using StatusTimers.Enums;
using System;
using System.Linq;
using System.Numerics;

namespace StatusTimers.Windows;

public class ColorPickerAddon : NativeAddon {
    private Action<Vector4>? _onPicked;
    private Vector4 _initialColor;
    private Vector4 _defaultColor;
    private Vector4 _workingColor;
    private bool _closing;

    private ColorPickerNode? _picker;
    private ColorSquareTextButtonNode? _defaultButton;
    private DropDownNode<string>? _palette;

    public void Show(Vector4 initialColor, Vector4 defaultColor, Action<Vector4> onPicked) {
        if (_closing) {
            return;
        }

        _initialColor = initialColor;
        _workingColor = initialColor;
        _defaultColor = defaultColor;
        _onPicked = onPicked;
        if (_picker == null) {
            Open();
        }
        else {
            _picker.SetColor(initialColor);
            _defaultButton?.DefaultColor = defaultColor;
            _palette?.SetValueSilent(null!);
        }
    }

    public void CloseSilently() {
        _onPicked = null;
        ClosePicker();
    }

    protected override void OnSetup(AtkUnitBase* addon, Span<AtkValue> atkValueSpan) {
        var picker = new ColorPickerNode {
            Size = new Vector2(ContentSize.X, ContentSize.X * 0.75f + 36)
        };
        picker.SetColor(_workingColor);
        picker.OnRgbaColorPreviewed = PreviewColor;
        _picker = picker;

        var defaultButton = new ColorSquareTextButtonNode {
            Height = 24,
            String = "Default",
            DefaultColor = _defaultColor,
            OnClick = () => picker.SetColor(_defaultColor)
        };
        _defaultButton = defaultButton;

        NativeUiBuilder.Create(ContentSize, ContentStartPosition, builder => builder
            .AddNode(picker)
            .Combo(CommonUIColor.CommonColors.Keys.ToList(),
                name => picker.SetColor(CommonUIColor.CommonColors[name]),
                name => name, out _palette, dropdown => {
                    dropdown.Height = 26;
                    dropdown.MaxListOptions = 8;
                })
            .Spacer(6)
            .Separator()
            .Spacer(6)
            .RatioSplit([0.3f, 0.05f, 0.3f, 0.05f, 0.3f], split => split.ShowSeparators = false,
                confirm => confirm.TextButton("Confirm", CloseSilently),
                _ => { },
                defaults => defaults.AddNode(defaultButton),
                _ => { },
                cancel => cancel.TextButton("Cancel", ClosePicker)))
            .AttachNode(this);
    }

    private void PreviewColor(Vector4 color) {
        if (!_closing && Vector4.DistanceSquared(color, _workingColor) >= 1e-8f) {
            _workingColor = color;
            _onPicked?.Invoke(color);
        }
    }

    private unsafe void ClosePicker() {
        if (!_closing && InternalAddon != null) {
            _closing = true;
            _palette?.Collapse(false);
            Close();
        }
    }

    protected override void OnHide(AtkUnitBase* addon) {
        _closing = true;
        _palette?.Collapse(false);
        _onPicked?.Invoke(_initialColor);
        _onPicked = null;
    }

    protected override void OnFinalize(AtkUnitBase* addon) {
        _onPicked = null;
        _picker = null;
        _defaultButton = null;
        _palette = null;
        _closing = false;
    }
}
