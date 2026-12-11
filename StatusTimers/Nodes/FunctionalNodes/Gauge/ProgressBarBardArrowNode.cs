using KamiToolKit.UI.Nodes.Parts;
using System.Numerics;

namespace StatusTimers.Nodes.FunctionalNodes.Gauge;

internal sealed class ProgressBarBardArrowNode : ComponentGaugeProgressNode
{
    private const float FrameWidth = 188;
    private const float FrameHeight = 34;
    private const float FrameLeftCap = 62;
    private const float FrameRightCap = 45;
    private const float StripLeft = 19;
    private const float StripRight = 18;
    private const float StripWidth = FrameWidth - StripLeft - StripRight;
    private const float StripHeight = 6;

    public ProgressBarBardArrowNode(bool preserveEnds)
    {
        BackgroundColorMode = GaugeColorMode.Additive;
        DefaultColorMode = GaugeColorMode.BrightAdditive;
        FlatColorMode = GaugeColorMode.Solid;

        var stripPosition = new Vector2(StripLeft, 14);
        var stripSize = new Vector2(StripWidth, StripHeight);
        var track = GetPart(1, 419, 150, StripHeight);
        BackdropImageNode = CreateStockImage(12, track, stripPosition, stripSize, visible: false);
        StaticBackdropNode = CreateSlicedLayer(13, track, 2, StockDrawFlags, VisibleStockFlags, stripPosition);
        StaticBackdropNode.Size = stripSize;
        MainFillNode = CreateSlicedLayer(11, GetPart(59, 427, 92, StripHeight), 2,
            StockDrawFlags, VisibleStockFlags, stripPosition);
        MainFillNode.Size = stripSize;

        var frame = GetPart(1, 366, FrameWidth, FrameHeight);
        BorderNode = CreateSlicedLayer(14, frame, FrameLeftCap, StockDrawFlags, VisibleStockFlags);
        BorderNode.RightOffset = FrameRightCap;

        InitializeGauge(frame.Size, StripWidth, minimumLayoutWidth: preserveEnds ? FrameLeftCap + FrameRightCap + 1 : 0);
    }

    private static Part GetPart(float u, float v, float width, float height)
        => new()
        {
            TexturePath = "ui/uld/JobHudBRD0.tex",
            TextureCoordinates = new Vector2(u, v),
            Size = new Vector2(width, height),
        };
}
