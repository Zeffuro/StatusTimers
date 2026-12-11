using KamiToolKit.Controls.Builders;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Interfaces.Nodes;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using StatusTimers.Helpers;
using StatusTimers.Windows;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using ClassJob = Lumina.Excel.Sheets.ClassJob;
using GlobalServices = StatusTimers.Services.Services;

namespace StatusTimers.Nodes.LayoutNodes;

internal static class AssignmentSettings {
    public static VerticalListNode Create(OverlayManager manager, Action onLayoutChanged) {
        var builder = new NodeBuilder<VerticalListNode>();
        var layout = builder.Build();
        layout.Width = 600;
        layout.ItemSpacing = 8;
        layout.FitContents = true;
        layout.LayoutFill = LayoutFill.Disabled;
        if (!manager.ProfilesAvailable) {
            builder.ProfileError(manager.ProfileError);
            return layout;
        }

        List<string> profiles = [string.Empty, ..manager.ProfileNames];
        List<DropDownNode<string>> dropdowns = [];

        var hudLayouts = CreateSection("HUD Layouts", 4, Reflow);
        hudLayouts.Checkbox("Switch profiles when changing HUD layout", manager.AutoSwitchHudLayouts,
            value => ImportExportResetHelper.Run(() => manager.SetAutoSwitchHudLayouts(value)), ConfigureToggle)
            .ProfileText("Job assignments take priority when both are enabled.", out var priority);
        priority.X = 8;
        priority.Width = 580;
        hudLayouts.Build().AddNode(Enumerable.Range(0, 4).Select(index => {
            var layoutId = (uint)index;
            return AssignmentRow($"HUD Layout {index + 1}", () => manager.GetHudLayoutProfile(layoutId),
                profile => manager.AssignHudLayoutProfile(layoutId, profile));
        }));

        var jobProfiles = CreateSection("Job Profiles", 6, Reflow);
        jobProfiles.Checkbox("Switch profiles when changing job", manager.AutoSwitchJobs,
            value => ImportExportResetHelper.Run(() => manager.SetAutoSwitchJobs(value)), ConfigureToggle);
        string[] roles = ["Tank", "Healer", "Melee", "Ranged", "Caster", "Crafter", "Gatherer", "Other"];
        var jobs = GlobalServices.DataManager.GetExcelSheet<ClassJob>()
            .Where(job => job.RowId != 0 && !string.IsNullOrWhiteSpace(job.Name.ToString()))
            .GroupBy(GetRole)
            .OrderBy(group => group.Key);

        jobProfiles.Build().AddNode(jobs.Select(group => {
            var role = CreateSection(roles[group.Key], 4, () => {
                jobProfiles.Build().UpdateLayout();
                Reflow();
            }, width: 584, x: 8).Build();
            role.AddNode(group.OrderBy(job => job.RowId).Select(job => {
                var name = job.Name.ToString();
                var label = char.ToUpper(name[0], CultureInfo.CurrentCulture) + name[1..];
                return AssignmentRow(label, () => manager.GetJobProfile(job.RowId),
                    profile => manager.AssignJobProfile(job.RowId, profile), 62000u + job.RowId);
            }));
            return role;
        }));

        builder.ProfileText($"Active profile: {manager.ActiveProfile}")
            .AddNode(hudLayouts.Build())
            .AddNode(jobProfiles.Build());
        return layout;

        HorizontalListNode AssignmentRow(string label, Func<string?> get, Func<string?, string> assign, uint? icon = null) {
            var row = new NodeBuilder<HorizontalListNode>();
            var line = row.Build();
            line.X = 8;
            line.Width = icon.HasValue ? 568 : 580;
            line.Height = 24;
            line.ItemSpacing = 6;
            line.LayoutFill = LayoutFill.Disabled;
            if (icon is { } iconId) {
                row.AddNode(new IconImageNode { IconId = iconId, Size = new Vector2(24), FitTexture = true });
            }

            DropDownNode<string> dropdown = null!;
            row.ProfileText(label, out var caption);
            caption.Width = icon.HasValue ? 182 : 220;
            row.Combo(profiles, get() ?? string.Empty, value => {
                ImportExportResetHelper.Run(() => assign(string.IsNullOrEmpty(value) ? null : value));
                dropdown.SetValueSilent(get() ?? string.Empty);
            }, value => string.IsNullOrEmpty(value) ? "None" : value, out dropdown, combo => {
                combo.Width = 330;
                combo.MaxListOptions = 8;
                combo.LayoutFill = LayoutFill.Disabled;
            });
            dropdowns.Add(dropdown);
            return line;
        }

        void Reflow() {
            foreach (var dropdown in dropdowns) {
                dropdown.Collapse(false);
            }

            layout.UpdateLayout();
            onLayoutChanged();
        }
    }

    private static void ConfigureToggle(ICheckboxNode checkbox) {
        checkbox.X = 8;
        checkbox.Width = 580;
    }

    private static NodeBuilder<CollapsingHeaderNode> CreateSection(string title, float spacing, Action onToggled,
        float width = 600, float x = 0) {
        var builder = new NodeBuilder<CollapsingHeaderNode>();
        var section = builder.Build();
        section.String = title;
        section.Width = width;
        section.X = x;
        section.ItemSpacing = spacing;
        section.FirstItemSpacing = 4;
        section.OnCollapseToggled = _ => onToggled();
        return builder;
    }

    private static int GetRole(ClassJob job) => job.Role switch {
        1 => 0,
        4 => 1,
        2 => 2,
        3 => job.PrimaryStat == 4 ? 4 : 3,
        _ => job.ClassJobCategory.RowId switch { 33 => 5, 32 => 6, _ => 7 }
    };
}
