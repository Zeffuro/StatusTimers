using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Interfaces;
using KamiToolKit.UI.Nodes.Layout;
using StatusTimers.Config;
using StatusTimers.Enums;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace StatusTimers.Nodes.LayoutNodes;

internal sealed class HybridDirectionalFlexNode : LayoutNode {
    private GrowDirection _growDirection;
    private int _itemsPerLine = 1;
    private bool _fillRowsFirst = true;
    private float _horizontalPadding;
    private float _verticalPadding;

    public void ApplySettings(StatusTimerOverlayConfig config, Vector2 size) {
        _growDirection = config.GrowDirection;
        _itemsPerLine = Math.Max(1, config.ItemsPerLine);
        _fillRowsFirst = config.FillRowsFirst;
        _horizontalPadding = config.StatusHorizontalPadding;
        _verticalPadding = config.StatusVerticalPadding;

        var sizeChanged = Size != size;
        if (sizeChanged) {
            Size = size;
        }
        if (!sizeChanged || size.X <= 0 || size.Y <= 0) {
            UpdateLayout();
        }
    }

    protected override void OnUpdateLayout() {
        var alignRight = _growDirection is GrowDirection.DownLeft or GrowDirection.UpLeft;
        var alignBottom = _growDirection is GrowDirection.UpRight or GrowDirection.UpLeft;
        var index = 0;
        foreach (var node in NodeList) {
            if (!node.IsVisible) {
                continue;
            }

            var line = index / _itemsPerLine;
            var slot = index % _itemsPerLine;
            var column = _fillRowsFirst ? slot : line;
            var row = _fillRowsFirst ? line : slot;
            var x = column * (node.Width + _horizontalPadding);
            var y = row * (node.Height + _verticalPadding);
            node.Position = new Vector2(
                alignRight ? Width - node.Width - x : x,
                alignBottom ? Height - node.Height - y : y);
            index++;
        }
    }

    protected override void OnNavigationUpdate() { }

    protected override IEnumerable<INavigationTarget> GetNavigationTargets(NavigationEdge edge) => [];
}
