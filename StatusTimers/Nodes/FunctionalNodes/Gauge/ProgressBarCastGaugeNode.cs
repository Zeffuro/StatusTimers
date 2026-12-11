using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Parts;
using System.Numerics;

namespace StatusTimers.Nodes.FunctionalNodes.Gauge;

public unsafe class ProgressBarCastGaugeNode : ComponentGaugeProgressNode
{
    private const string TexturePath = "ui/uld/Parameter_Gauge.tex";
    private const float NativeWidth = 160.0f;
    private const float NativeHeight = 20.0f;
    private const float TrackCapWidth = 16.0f;
    private static readonly Vector3 NativeCastFillMultiplyColor = new(0.9f, 0.75f, 0.75f);
    private const DrawFlags GaugeDrawFlags = (DrawFlags)0x8;
    private const NodeFlags VisibleGaugeNodeFlags =
        NodeFlags.AnchorTop | NodeFlags.AnchorLeft | NodeFlags.Visible | NodeFlags.Enabled | NodeFlags.EmitsEvents;

    public ProgressBarCastGaugeNode(bool preserveEnds = false)
    {
        BackgroundColorMode = GaugeColorMode.Additive;
        DefaultColorMode = GaugeColorMode.Additive;
        var parts = CreateParts();

        BackdropImageNode = new ImageNode
        {
            NodeId = 12,
            NodeFlags = preserveEnds ? VisibleGaugeNodeFlags & ~NodeFlags.Visible : VisibleGaugeNodeFlags,
            DrawFlags = GaugeDrawFlags,
            PartId = 5,
            Position = Vector2.Zero,
            Size = new Vector2(NativeWidth, NativeHeight),
            Origin = Vector2.Zero,
            WrapMode = WrapMode.Stretch,
            ImageNodeFlags = 0,
        };
        BackdropImageNode.AddPart(parts);
        BackdropImageNode.Node->PartsList->Id = 1;

        MainFillNode = new NineGridNode
        {
            NodeId = 11,
            NodeFlags = VisibleGaugeNodeFlags,
            DrawFlags = GaugeDrawFlags,
            PartId = 2,
            Position = Vector2.Zero,
            Size = new Vector2(NativeWidth, NativeHeight),
            Origin = new Vector2(6.0f, 0.0f),
            LeftOffset = 7.0f,
            RightOffset = 7.0f,
            MultiplyColor = NativeCastFillMultiplyColor,
            PartsRenderType = 36,
            Parts = parts,
        };
        MainFillNode.Node->PartsList->Id = 1;

        if (preserveEnds) {
            StaticBackdropNode = CreateSlicedLayer(14, parts[5], TrackCapWidth, GaugeDrawFlags, VisibleGaugeNodeFlags);
            BorderNode = CreateSlicedLayer(13, parts[0], TrackCapWidth, GaugeDrawFlags, VisibleGaugeNodeFlags);
        }
        else {
            BorderImageNode = new ImageNode
            {
                NodeId = 13,
                NodeFlags = VisibleGaugeNodeFlags,
                DrawFlags = GaugeDrawFlags,
                PartId = 0,
                Position = Vector2.Zero,
                Size = new Vector2(NativeWidth, NativeHeight),
                Origin = Vector2.Zero,
                WrapMode = WrapMode.Stretch,
                ImageNodeFlags = 0,
            };
            BorderImageNode.AddPart(parts);
            BorderImageNode.Node->PartsList->Id = 1;
        }

        InitializeGauge(new Vector2(NativeWidth, NativeHeight), minimumLayoutWidth: preserveEnds ? TrackCapWidth * 2 : 0);
    }

    private static Part[] CreateParts()
        => [
            new()
            {
                Id = 0,
                TexturePath = TexturePath,
                TextureCoordinates = Vector2.Zero,
                Size = new Vector2(NativeWidth, NativeHeight),
            },
            new()
            {
                Id = 1,
                TexturePath = TexturePath,
                TextureCoordinates = new Vector2(0.0f, 20.0f),
                Size = new Vector2(NativeWidth, NativeHeight),
            },
            new()
            {
                Id = 2,
                TexturePath = TexturePath,
                TextureCoordinates = new Vector2(0.0f, 40.0f),
                Size = new Vector2(NativeWidth, NativeHeight),
            },
            new()
            {
                Id = 3,
                TexturePath = TexturePath,
                TextureCoordinates = new Vector2(0.0f, 60.0f),
                Size = new Vector2(NativeWidth, NativeHeight),
            },
            new()
            {
                Id = 4,
                TexturePath = TexturePath,
                TextureCoordinates = new Vector2(0.0f, 80.0f),
                Size = new Vector2(NativeWidth, NativeHeight),
            },
            new()
            {
                Id = 5,
                TexturePath = TexturePath,
                TextureCoordinates = new Vector2(0.0f, 100.0f),
                Size = new Vector2(NativeWidth, NativeHeight),
            },
        ];
}
