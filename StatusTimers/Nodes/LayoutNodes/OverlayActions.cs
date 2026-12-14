using KamiToolKit.Controls.Builders;
using KamiToolKit.Core.Enums;
using KamiToolKit.UI;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using StatusTimers.Enums;
using StatusTimers.Helpers;
using StatusTimers.Windows;
using System;
using System.IO;
using System.Numerics;
using GlobalServices = StatusTimers.Services.Services;

namespace StatusTimers.Nodes.LayoutNodes;

internal static class OverlayActions {
    public static HorizontalListNode Create(OverlayManager manager, NodeKind kind, float width) {
        var builder = new NodeBuilder<HorizontalListNode>();
        var row = builder.Build();
        row.Width = width;
        row.Height = 0;
        row.Alignment = HorizontalListAnchor.Right;
        row.FirstItemSpacing = 3;
        row.ItemSpacing = 2;
        row.LayoutFill = LayoutFill.Disabled;

        builder
            .ClipboardButton("download.png", " Import Configuration\n(hold shift to confirm)",
                () => ImportExportResetHelper.TryImportConfigFromClipboard(manager, kind), y: 3)
            .ClipboardButton("upload.png", "Export Configuration",
                () => ImportExportResetHelper.TryExportConfigToClipboard(manager, kind), y: 3)
            .AddNode(new HoldButtonNode {
                Size = new Vector2(100, 32),
                String = "Reset",
                TextColor = ColorHelper.GetColor(50),
                TextTooltip = "   Reset configuration\n(hold button to confirm)",
                OnClick = () => ImportExportResetHelper.TryResetConfig(manager, kind)
            });
        return row;
    }

    internal static NodeBuilder ClipboardButton(this NodeBuilder builder, string file, string tooltip, Action click, float y = 0) =>
        builder.ImGuiButton(Path.Combine(GlobalServices.PluginInterface.AssemblyLocation.Directory!.FullName, "Media", "Icons", file),
            click, button => {
                button.Y = y;
                button.Size = new Vector2(30);
                button.TextTooltip = tooltip;
            });
}
