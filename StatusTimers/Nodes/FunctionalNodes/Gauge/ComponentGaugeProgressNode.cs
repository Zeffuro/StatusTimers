using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Parts;
using StatusTimers.Enums;
using System.Numerics;

namespace StatusTimers.Nodes.FunctionalNodes.Gauge;

public abstract class ComponentGaugeProgressNode : GaugeBarNode
{
    protected const DrawFlags StockDrawFlags = (DrawFlags)0x8;
    protected const NodeFlags HiddenStockFlags = NodeFlags.AnchorTop | NodeFlags.AnchorLeft | NodeFlags.Enabled;
    protected const NodeFlags VisibleStockFlags = HiddenStockFlags | NodeFlags.Visible;
    protected static readonly Vector3 LegacyAdditiveTextureWeight = new Vector3(90, 75, 75) / 255;
    protected GaugeColorMode DefaultColorMode { get; set; } = GaugeColorMode.Multiply;
    protected GaugeColorMode? NativeColorMode { get; set; }
    protected GaugeColorMode FlatColorMode { get; set; } = GaugeColorMode.Flat;

    public ProgressBarColorTreatment ColorTreatment
    {
        get;
        set
        {
            if (field == value) {
                return;
            }

            field = value;
            RefreshBarColor();
        }
    }

    protected override GaugeColorMode BarColorMode => ColorTreatment switch
    {
        ProgressBarColorTreatment.Flat => FlatColorMode,
        ProgressBarColorTreatment.NativeTint => NativeColorMode ?? DefaultColorMode,
        ProgressBarColorTreatment.LegacyAdditive => GaugeColorMode.Additive,
        _ => DefaultColorMode,
    };

    protected override Vector3? BarMultiplyColor => ColorTreatment == ProgressBarColorTreatment.LegacyAdditive
        ? LegacyAdditiveTextureWeight
        : null;

    protected static ImageNode CreateStockImage(uint nodeId, Part part, Vector2 position, Vector2 size, bool visible = true)
    {
        var image = new ImageNode
        {
            NodeId = nodeId,
            NodeFlags = visible ? VisibleStockFlags : HiddenStockFlags,
            DrawFlags = StockDrawFlags,
            Position = position,
            Size = size,
            WrapMode = WrapMode.Stretch,
        };
        image.AddPart([part]);
        return image;
    }
}
