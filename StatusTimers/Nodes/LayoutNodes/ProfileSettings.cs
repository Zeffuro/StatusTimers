using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Keys;
using KamiToolKit.Controls.Builders;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Interfaces.Nodes;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using StatusTimers.Config;
using StatusTimers.Helpers;
using StatusTimers.Windows;
using System;
using System.Linq;
using GlobalServices = StatusTimers.Services.Services;

namespace StatusTimers.Nodes.LayoutNodes;

internal static class ProfileSettings {
    public static VerticalListNode Create(OverlayManager manager) {
        var builder = new NodeBuilder<VerticalListNode>();
        var layout = builder.Build();
        layout.Width = 600;
        layout.FitContents = true;
        layout.ItemSpacing = 6;
        layout.LayoutFill = LayoutFill.Disabled;
        PopulateProfiles(builder, manager);
        return layout;
    }

    private static void PopulateProfiles(NodeBuilder builder, OverlayManager manager) {
        builder.ProfileText($"Active profile: {manager.ActiveProfile}");
        if (!manager.ProfilesAvailable) {
            builder.ProfileError(manager.ProfileError);
            return;
        }

        var selected = manager.ActiveProfile;
        var preset = BuiltInPresetCatalog.All[0];
        TextInputNode name = null!;
        TextNode description = null!;

        builder
            .ProfileText("Changes are saved automatically.")
            .ProfileRow(row => row
                .Combo(manager.ProfileNames.ToList(), selected, value => selected = value, value => value, ProfileCombo)
                .ProfileButton("Load", 92, () => ImportExportResetHelper.Run(() => manager.SwitchProfile(selected)))
                .ProfileButton("Delete", 92, () => WithShift(() => manager.DeleteProfile(selected)),
                    "Delete profile\n(hold shift to confirm)"))
            .ProfileText("Profile name")
            .ProfileRow(row => row
                .AddNode(name = new TextInputNode { String = string.Empty, Width = 260, Height = 28 })
                .ProfileButton("Save As", 92, () => ImportExportResetHelper.Run(() => manager.SaveProfile(name.String.ToString())))
                .ProfileButton("Rename", 92, () => ImportExportResetHelper.Run(() => manager.RenameProfile(selected, name.String.ToString()))))
            .SectionHeading("Presets")
            .ProfileRow(row => row
                .Combo(BuiltInPresetCatalog.All.Select(item => item.Name).ToList(), preset.Name, value => {
                    preset = BuiltInPresetCatalog.All.First(item => item.Name == value);
                    description.String = preset.Description;
                }, value => value, ProfileCombo)
                .ProfileButton("Create Profile", 140, () => ImportExportResetHelper.Run(() => manager.ApplyPreset(preset.Id)),
                    "Creates a new profile using this preset. Keeps filters."))
            .ProfileText(preset.Description, out description)
            .SectionHeading("Import / Export")
            .ProfileRow(row => row
                .ProfileButton("Export Profile", 140, () => ImportExportResetHelper.Run(() => {
                    ImGui.SetClipboardText(manager.ExportProfile());
                    return "Profile exported to clipboard.";
                }))
                .ProfileButton("Import Profile", 140, () => WithShift(() => manager.ImportProfile(ImGui.GetClipboardText())),
                    "Import profile from clipboard\n(hold shift to confirm)"))
            .ProfileText("Older exports can be imported in the overlay tabs.");
    }

    internal static NodeBuilder ProfileText(this NodeBuilder builder, string label, out TextNode node) =>
        builder.Text(label, out node, text => text.FontSize = 14);

    internal static NodeBuilder ProfileText(this NodeBuilder builder, string label) =>
        builder.ProfileText(label, out _);

    internal static void ProfileError(this NodeBuilder builder, string error) {
        builder.ProfileText(error, out var text);
        text.Height = 80;
        builder.Build().UpdateLayout();
    }

    private static NodeBuilder ProfileRow(this NodeBuilder builder, Action<NodeBuilder> build) =>
        builder.ControlRow(28, build, spacing: 6);

    private static NodeBuilder ProfileButton(this NodeBuilder builder, string label, float width, Action onClick, string? tooltip = null) =>
        builder.TextButton(label, onClick, button => {
            button.Width = width;
            button.Height = 28;
            if (tooltip != null) {
                button.TextTooltip = tooltip;
            }
        });

    private static void ProfileCombo(IDropDownNode<string> combo) {
        combo.Width = 260;
        combo.Y = 2;
        combo.MaxListOptions = 8;
        combo.LayoutFill = LayoutFill.Disabled;
    }

    private static void WithShift(Func<string> action) {
        if (GlobalServices.KeyState[VirtualKey.SHIFT]) {
            ImportExportResetHelper.Run(action);
        }
    }
}
