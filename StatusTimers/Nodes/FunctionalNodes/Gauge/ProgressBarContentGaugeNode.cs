using KamiToolKit.UI.Nodes.Parts;
using System.Numerics;

namespace StatusTimers.Nodes.FunctionalNodes.Gauge;

internal sealed class ProgressBarContentGaugeNode : ComponentGaugeProgressNode
{
    private const float NativeWidth = 240;
    private const float NativeHeight = 22;
    private const float FrameCapWidth = 44;
    private const float TrackCapWidth = 38;
    private const float FillInset = 35;
    private static readonly Vector2 TrackPosition = new(0, 5);

    public ProgressBarContentGaugeNode(bool preserveEnds)
    {
        BackgroundColorMode = GaugeColorMode.Additive;
        DefaultColorMode = GaugeColorMode.Additive;
        FlatColorMode = GaugeColorMode.Solid;

        var track = GetPart(22, 12);
        var fill = GetPart(34, 12);
        var frame = GetPart(0, NativeHeight);
        BackdropImageNode = CreateStockImage(12, track, TrackPosition, track.Size, visible: !preserveEnds);
        MainFillNode = CreateSlicedLayer(11, fill, FillInset, StockDrawFlags, VisibleStockFlags, TrackPosition);
        MainFillNode.Origin = new Vector2(FillInset, 0);
        MainFillNode.MultiplyColor = LegacyAdditiveTextureWeight;

        if (preserveEnds)
        {
            StaticBackdropNode = CreateSlicedLayer(14, track, TrackCapWidth, StockDrawFlags, VisibleStockFlags, TrackPosition);
            BorderNode = CreateSlicedLayer(13, frame, FrameCapWidth, StockDrawFlags, VisibleStockFlags);
        }
        else
        {
            BorderImageNode = CreateStockImage(13, frame, Vector2.Zero, frame.Size);
        }

        InitializeGauge(frame.Size, minimumLayoutWidth: preserveEnds ? FrameCapWidth * 2 : 0);
    }

    private static Part GetPart(float textureY, float height)
        => new()
        {
            TexturePath = "ui/uld/ContentGauge.tex",
            TextureCoordinates = new Vector2(0, textureY),
            Size = new Vector2(NativeWidth, height),
        };
}
