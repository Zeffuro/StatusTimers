using Dalamud.Interface;
using KamiToolKit.Core.Enums;
using KamiToolKit.UI.Nodes;
using System.Drawing;
using System.IO;
using System.Numerics;
using GlobalServices = StatusTimers.Services.Services;

namespace StatusTimers.Nodes.FunctionalNodes;

public class ColorPreviewNode : ResNode
{
    private readonly ColorImageNode _colorBackground;
    private readonly ImGuiImageNode _alphaLayer;
    private readonly ColorImageNode _colorForeground;

    public ColorPreviewNode()
    {
        base.Size = new Vector2(64, 64);

        _colorBackground = new ColorImageNode
        {
            IsVisible = true,
            Color = KnownColor.Black.Vector(),
            FitTexture = true,
        };
        _colorBackground.AttachNode(this);

        _alphaLayer = new ImGuiImageNode
        {
            IsVisible = true,
            TexturePath = GetAlphaTexturePath(),
            WrapMode = WrapMode.Stretch,
        };
        _alphaLayer.AttachNode(this);

        _colorForeground = new ColorImageNode
        {
            IsVisible = true,
            Color = KnownColor.White.Vector(),
            FitTexture = true,
        };
        _colorForeground.AttachNode(this);

        UpdateLayout();
    }

    public override Vector4 Color
    {
        get => _colorForeground.Color;
        set => _colorForeground.Color = value;
    }

    public override Vector2 Size
    {
        get => base.Size;
        set
        {
            base.Size = value;
            UpdateLayout();
        }
    }

    public ColorImageNode BackgroundNode => _colorBackground;
    public ColorImageNode ForegroundNode => _colorForeground;

    private void UpdateLayout()
    {
        const float backgroundPadding = 6f;
        const float outline = 2f;

        var bgSize = base.Size - new Vector2(backgroundPadding * 2f);
        var fillSize = bgSize - new Vector2(outline * 2f);
        var fillPosition = new Vector2(outline, backgroundPadding + outline);

        _colorBackground.Size = bgSize;
        _colorBackground.Position = new Vector2(0, backgroundPadding);

        _alphaLayer.Size = fillSize;
        _alphaLayer.Position = fillPosition;

        _colorForeground.Size = fillSize;
        _colorForeground.Position = fillPosition;
    }

    private static string GetAlphaTexturePath()
    {
        var baseDir = GlobalServices.PluginInterface.AssemblyLocation.Directory!.FullName;
        return Path.Combine(baseDir, "Media", "Textures", "alpha_background.png");
    }
}
