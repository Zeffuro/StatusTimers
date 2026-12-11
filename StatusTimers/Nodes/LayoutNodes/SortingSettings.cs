using KamiToolKit.Controls.Builders;
using StatusTimers.Config;
using StatusTimers.Enums;
using System;
using System.Collections.Generic;

namespace StatusTimers.Nodes.LayoutNodes;

internal static class SortingSettings {
    private static readonly Dictionary<SortOrder, string> SortOrders = new() {
        { SortOrder.Ascending, "Ascending" },
        { SortOrder.Descending, "Descending" }
    };

    public static NodeBuilder BuildSortingSettings(this NodeBuilder builder, StatusTimerOverlayConfig config, NodeKind kind) {
        Dictionary<SortCriterion, string> criteria = new() {
            { SortCriterion.None, "None" },
            { SortCriterion.StatusType, "Status Type" },
            { SortCriterion.TimeRemaining, "Time Remaining" },
            { SortCriterion.OwnStatusFirst, "Own Status First" },
            { SortCriterion.PartyPriority, "Party Priority" },
            { SortCriterion.PermaIcon, "Permanent Icons" }
        };
        if (kind == NodeKind.MultiDoT) {
            criteria.Add(SortCriterion.EnemyLetter, "Enemy Letter");
        }

        return builder
            .SectionHeading("Sorting Settings")
            .Indent(list => {
                SortRow(list, "Primary:", config.PrimarySort, value => config.PrimarySort = value,
                    config.PrimarySortOrder, value => config.PrimarySortOrder = value);
                SortRow(list, "Secondary:", config.SecondarySort, value => config.SecondarySort = value,
                    config.SecondarySortOrder, value => config.SecondarySortOrder = value);
                SortRow(list, "Tertiary:", config.TertiarySort, value => config.TertiarySort = value,
                    config.TertiarySortOrder, value => config.TertiarySortOrder = value);
            });

        void SortRow(NodeBuilder list, string label, SortCriterion criterion, Action<SortCriterion> setCriterion,
            SortOrder order, Action<SortOrder> setOrder) =>
            list.SettingsRow([SettingsBuilderExtensions.LabelRatio, 0.38f, 0.01f, 0.35f], 28,
                caption => caption.SettingLabel(label, 28),
                field => field.Choice(criteria, criterion, setCriterion),
                _ => { },
                field => field.Choice(SortOrders, order, setOrder));
    }
}
