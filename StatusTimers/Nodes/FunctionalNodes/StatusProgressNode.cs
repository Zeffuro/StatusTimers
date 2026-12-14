using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Simplified;
using StatusTimers.Enums;
using StatusTimers.Nodes.FunctionalNodes.Gauge;
using System;
using System.Numerics;

namespace StatusTimers.Nodes.FunctionalNodes;

public sealed class StatusProgressNode : ResNode
{
    private readonly NodeBase barNode;
    private readonly ComponentGaugeProgressNode? gaugeNode;
    private readonly NineGridNode? legacyFillNode;
    private readonly NineGridNode? legacyBackgroundNode;
    private readonly NodeBase? borderNode;
    private readonly bool ownsBorder;
    private readonly Vector3 legacyFillMultiply;
    private float progress;
    private bool fillRightToLeft;
    private Vector4 barColor;

    public ProgressBarType BarType { get; }
    public ProgressBarSizing Sizing { get; }

    public StatusProgressNode(ProgressBarType barType, ProgressBarSizing sizing = ProgressBarSizing.ScaleTexture)
    {
        BarType = barType;
        Sizing = ProgressBarTypeOptions.GetEffectiveSizing(barType, sizing);
        var preserveEnds = Sizing == ProgressBarSizing.PreserveEnds;
        switch (barType)
        {
            case ProgressBarType.Cast:
                gaugeNode = new ProgressBarCastGaugeNode(preserveEnds);
                barNode = gaugeNode;
                break;
            case ProgressBarType.EnemyCast:
                gaugeNode = new ProgressBarEnemyCastGaugeNode(preserveEnds);
                barNode = gaugeNode;
                break;
            case ProgressBarType.ToDo:
                gaugeNode = new ProgressBarToDoGaugeNode(preserveEnds);
                barNode = gaugeNode;
                break;
            case ProgressBarType.PartyListHp:
                gaugeNode = new ProgressBarPartyListHpNode(preserveEnds);
                barNode = gaugeNode;
                break;
            case ProgressBarType.LimitBreak:
                gaugeNode = new ProgressBarLimitBreakGaugeNode(preserveEnds);
                barNode = gaugeNode;
                break;
            case ProgressBarType.ContentGauge:
                gaugeNode = new ProgressBarContentGaugeNode(preserveEnds);
                barNode = gaugeNode;
                break;
            case ProgressBarType.AetherGauge:
            case ProgressBarType.CustomDeliveries:
            case ProgressBarType.ItemInspection:
            case ProgressBarType.CollectableNegotiation:
            case ProgressBarType.GoldSaucerGauge:
                gaugeNode = new StockStripGaugeNode(barType, preserveEnds);
                barNode = gaugeNode;
                break;
            case ProgressBarType.BardArrow:
                gaugeNode = new ProgressBarBardArrowNode(preserveEnds);
                barNode = gaugeNode;
                break;
            case ProgressBarType.ToDoLegacy:
                var toDo = new ProgressBarNode();
                barNode = toDo;
                legacyFillNode = toDo.ForegroundNode;
                legacyBackgroundNode = toDo.BackgroundNode;
                break;
            case ProgressBarType.EnemyCastLegacy:
                var enemyCast = new ProgressBarEnemyCastNode();
                barNode = enemyCast;
                legacyFillNode = enemyCast.ProgressNode;
                legacyBackgroundNode = enemyCast.BackgroundImageNode;
                break;
            default:
                var cast = new ProgressBarCastNode();
                barNode = cast;
                legacyFillNode = cast.ProgressNode;
                legacyBackgroundNode = cast.BackgroundImageNode;
                break;
        }

        barNode.IsVisible = true;
        barNode.AttachNode(this);
        legacyFillMultiply = legacyFillNode?.MultiplyColor ?? Vector3.One;
        var existingBorder = barNode is ProgressBarCastNode castBar
            ? castBar.BorderImageNode
            : gaugeNode?.BorderNode ?? (NodeBase?)gaugeNode?.BorderImageNode;
        if (existingBorder != null)
        {
            borderNode = existingBorder;
        }
        else if (ProgressBarTypeOptions.SupportsBorder(barType))
        {
            ownsBorder = true;
            borderNode = new SimpleNineGridNode
            {
                IsVisible = true,
                TexturePath = "ui/uld/Parameter_Gauge.tex",
                TextureSize = new Vector2(160, 20),
                TextureCoordinates = Vector2.Zero,
                LeftOffset = 20,
                RightOffset = 20,
            };
            borderNode.AttachNode(this);
        }
    }

    public float Progress
    {
        get => progress;
        set
        {
            progress = float.IsFinite(value) ? Math.Clamp(value, 0, 1) : 0;
            ApplyProgress();
        }
    }

    public bool FillRightToLeft
    {
        get => fillRightToLeft;
        set
        {
            if (fillRightToLeft == value) {
                return;
            }

            fillRightToLeft = value;
            if (gaugeNode != null) {
                gaugeNode.FillRightToLeft = value;
            }
            else if (legacyFillNode != null) {
                legacyFillNode.X = value ? Width - legacyFillNode.Width : 0;
            }
        }
    }

    public ProgressBarColorTreatment ColorTreatment
    {
        get;
        set
        {
            field = value;
            if (gaugeNode != null) {
                gaugeNode.ColorTreatment = value;
            }

            ApplyBarColor();
        }
    }

    public Vector4 BarColor
    {
        get => barColor;
        set
        {
            barColor = value;
            ApplyBarColor();
        }
    }

    public Vector4 BackgroundColor
    {
        set
        {
            if (gaugeNode != null) {
                gaugeNode.BackgroundColor = value;
            }
            else if (legacyBackgroundNode != null) {
                GaugeColors.Apply(legacyBackgroundNode, value,
                    BarType == ProgressBarType.ToDoLegacy ? GaugeColorMode.Flat : GaugeColorMode.Additive);
            }
        }
    }

    public Vector4 BorderColor
    {
        set
        {
            if (borderNode != null) {
                GaugeColors.Apply(borderNode, value, GaugeColorMode.Additive);
            }
        }
    }

    public bool BorderVisible
    {
        get => borderNode?.IsVisible ?? false;
        set
        {
            if (borderNode != null) {
                borderNode.IsVisible = value;
            }
        }
    }

    protected override void OnSizeChanged()
    {
        base.OnSizeChanged();
        if (barNode == null) {
            return;
        }

        barNode.Size = Size;
        if (ownsBorder && borderNode != null) {
            borderNode.Size = Size;
        }

        ApplyProgress();
    }

    private void ApplyProgress()
    {
        if (gaugeNode != null) {
            gaugeNode.Progress = progress;
        }
        else if (legacyFillNode != null) {
            legacyFillNode.Width = Width * progress;
            if (fillRightToLeft) {
                legacyFillNode.X = Width - legacyFillNode.Width;
            }
        }
    }

    private void ApplyBarColor()
    {
        if (gaugeNode != null)
        {
            gaugeNode.BarColor = barColor;
            return;
        }

        if (legacyFillNode == null) {
            return;
        }

        var mode = ColorTreatment switch
        {
            ProgressBarColorTreatment.Flat => GaugeColorMode.Flat,
            ProgressBarColorTreatment.LegacyAdditive => GaugeColorMode.Additive,
            ProgressBarColorTreatment.NativeTint => BarType == ProgressBarType.EnemyCastLegacy
                ? GaugeColorMode.Multiply : GaugeColorMode.Additive,
            _ => BarType == ProgressBarType.ToDoLegacy ? GaugeColorMode.Flat : GaugeColorMode.Additive,
        };
        var multiplyColor = ColorTreatment switch
        {
            ProgressBarColorTreatment.LegacyAdditive => new Vector3(90, 75, 75) / 255,
            ProgressBarColorTreatment.NativeTint when BarType == ProgressBarType.CastLegacy => new Vector3(0.9f, 0.75f, 0.75f),
            _ => legacyFillMultiply,
        };
        GaugeColors.Apply(legacyFillNode, barColor, mode, multiplyColor);
    }
}
