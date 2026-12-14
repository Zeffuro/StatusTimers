using Dalamud.Game.Text;
using KamiToolKit.Controls.Builders;
using KamiToolKit.UI.Nodes.Components;
using StatusTimers.Config;
using StatusTimers.Enums;
using System;
using System.Collections.Generic;

namespace StatusTimers.Nodes.LayoutNodes;

internal static class FunctionalSettings {
    private static readonly Dictionary<StatusSourceScope, string> StatusSources = new() {
        { StatusSourceScope.Self, "Self" },
        { StatusSourceScope.Party, "Party/Alliance" },
        { StatusSourceScope.Anyone, "Anyone" }
    };

    public static NodeBuilder BuildFunctionalSettings(this NodeBuilder builder, StatusTimerOverlayConfig config, NodeKind kind) =>
        builder
            .SectionHeading("Functional Settings")
            .Indent(list => {
                DurationFilter(list, "Hide statuses above a certain max duration",
                    config.HideStatusAboveSecondsEnabled, value => config.HideStatusAboveSecondsEnabled = value,
                    config.HideStatusAboveSeconds, value => config.HideStatusAboveSeconds = value);
                DurationFilter(list, "Hide statuses under a certain max duration",
                    config.HideStatusUnderSecondsEnabled, value => config.HideStatusUnderSecondsEnabled = value,
                    config.HideStatusUnderSeconds, value => config.HideStatusUnderSeconds = value);

                if (kind is NodeKind.Combined or NodeKind.Buffs or NodeKind.Debuffs) {
                    list
                        .SettingCheckbox("Show self applied statuses only", config.SelfAppliedStatusesOnly,
                            value => config.SelfAppliedStatusesOnly = value)
                        .SettingCheckbox("Hide permanent statuses", !config.ShowPermaIcons, value => config.ShowPermaIcons = !value)
                        .SettingCheckbox("Show food or potion name instead of Well Fed/Medicated", config.StatusAsItemName,
                            value => config.StatusAsItemName = value)
                        .SettingCheckbox($"Show the HQ ({SeIconChar.HighQuality.ToIconChar()}) indicator", config.ShowHqIndicator,
                            value => config.ShowHqIndicator = value)
                        .SettingCheckbox("Allow dismissing status by right-clicking the status icon.", config.AllowDismissStatus,
                            value => config.AllowDismissStatus = value);
                }

                if (kind == NodeKind.MultiDoT) {
                    list
                        .ChoiceRow("Applied by", StatusSources, config.EnemyStatusSourceScope,
                            value => config.EnemyStatusSourceScope = value)
                        .SettingCheckbox("Allow targeting the enemy by clicking the status icon.", config.AllowTargetActor,
                            value => config.AllowTargetActor = value);
                }

                list.SettingCheckbox("Only show when in combat", config.InCombatOnly, value => config.InCombatOnly = value);
            });

    private static void DurationFilter(NodeBuilder builder, string label, bool enabled, Action<bool> setEnabled,
        int seconds, Action<int> setSeconds) {
        NumericInputNode? field = null;
        builder.SettingsRow([0.78f, 0.22f],
            toggle => toggle.SettingCheckbox(label, enabled, value => {
                setEnabled(value);
                if (field != null) {
                    field.IsEnabled = value;
                }
            }),
            input => input.NumberField(seconds, setSeconds, out field));
        if (field != null) {
            field.IsEnabled = enabled;
        }
    }
}
