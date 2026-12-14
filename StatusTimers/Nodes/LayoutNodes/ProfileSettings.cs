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
using System.Numerics;
using GlobalServices = StatusTimers.Services.Services;

namespace StatusTimers.Nodes.LayoutNodes;

internal static class ProfileSettings {
    internal static NodeBuilder<VerticalListNode> CreatePage(OverlayManager manager, float spacing) {
        var builder = new NodeBuilder<VerticalListNode>();
        var layout = builder.Build();
        layout.Width = 600;
        layout.FitContents = true;
        layout.ItemSpacing = spacing;
        layout.LayoutFill = LayoutFill.Disabled;
        builder.ProfileText($"Active profile: {manager.ActiveProfile}");
        if (!manager.ProfilesAvailable) {
            builder.ProfileText(manager.ProfileError, out var error);
            error.Height = 80;
            layout.UpdateLayout();
        }
        return builder;
    }

    public static VerticalListNode Create(OverlayManager manager) {
        var builder = CreatePage(manager, 6);
        if (!manager.ProfilesAvailable) {
            return builder.Build();
        }

        var selected = manager.ActiveProfile;
        var preset = BuiltInPresetCatalog.All[0];
        TextNode description = null!;

        builder
            .ProfileText("Changes are saved automatically.")
            .ControlRow(row => {
                row.Combo(manager.ProfileNames.ToList(), selected, static _ => { }, value => value, out var profiles, ProfileCombo)
                    .TextButton("Load", () => ImportExportResetHelper.Run(() => manager.SwitchProfile(selected)), out var load)
                    .TextButton("Delete", () => WithShift(() => manager.DeleteProfile(selected)), out var delete);

                load.Size = delete.Size = new Vector2(92, 28);
                load.IsEnabled = delete.IsEnabled = false;
                delete.TextTooltip = "Hold Shift to delete this profile.";
                profiles.OnOptionSelected = value => {
                    selected = value;
                    load.IsEnabled = delete.IsEnabled = !value.Equals(manager.ActiveProfile, StringComparison.OrdinalIgnoreCase);
                };
            })
            .ProfileText("Profile name")
            .ControlRow(row => row
                .ProfileNameInput(out var name, 260)
                .ProfileButton("Save As", 92, () => ImportExportResetHelper.Run(() => manager.SaveProfile(name.String.ToString())))
                .ProfileButton("Rename", 92, () => ImportExportResetHelper.Run(() => manager.RenameProfile(selected, name.String.ToString()))))
            .SectionHeading("Presets")
            .ControlRow(row => row
                .Combo(BuiltInPresetCatalog.All.ToList(), preset, value => {
                    preset = value;
                    description.String = preset.Description;
                }, item => item.Name, ProfileCombo)
                .ProfileButton("Create Profile", 140, () => ImportExportResetHelper.Run(() => manager.ApplyPreset(preset.Id)),
                    "Keeps your filters.")
                .ProfileButton("Setup", 100, manager.OpenSetup))
            .ProfileText(preset.Description, out description)
            .SectionHeading("Import / Export")
            .ControlRow(row => row
                .ProfileButton("Export Profile", 140, () => ImportExportResetHelper.Run(() => {
                    ImGui.SetClipboardText(manager.ExportProfile());
                    return "Profile exported to clipboard.";
                }))
                .ProfileButton("Import Profile", 140, () => WithShift(() => manager.ImportProfile(ImGui.GetClipboardText())),
                    "Import profile from clipboard\n(hold shift to confirm)"))
            .ProfileText("Older exports can be imported in the overlay tabs.");
        return builder.Build();
    }

    internal static NodeBuilder ProfileText(this NodeBuilder builder, string label, out TextNode node) =>
        builder.Text(label, out node, text => text.FontSize = TextStyles.Defaults.FontSize);

    internal static NodeBuilder ProfileText(this NodeBuilder builder, string label) =>
        builder.ProfileText(label, out _);

    private static NodeBuilder ProfileButton(this NodeBuilder builder, string label, float width, Action onClick, string? tooltip = null) =>
        builder.TextButton(label, onClick, button => {
            button.Width = width;
            button.Height = 28;
            if (tooltip != null) {
                button.TextTooltip = tooltip;
            }
        });

    internal static NodeBuilder ProfileNameInput(this NodeBuilder builder, out TextInputNode name, float? width = null) {
        builder.InputText(static _ => { }, out name);
        name.MaxCharacters = 64;
        name.TextLimitsNode.Scale = Vector2.Zero;
        if (width.HasValue) {
            name.Width = width.Value;
        }
        return builder;
    }

    private static void ProfileCombo<T>(IDropDownNode<T> combo) {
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
