using StatusTimers.Enums;
using StatusTimers.Models;
using StatusTimers.Windows;
using System;

namespace StatusTimers.Logic;

public static class StatusSorter {
    public static Comparison<StatusTimerNode<TKey>> GetNodeComparison<TKey>(
        SortCriterion primarySort,
        SortOrder primaryOrder,
        SortCriterion secondarySort,
        SortOrder secondaryOrder,
        SortCriterion tertiarySort,
        SortOrder tertiaryOrder)
        where TKey : notnull
    {
        return (a, b) =>
        {
            int result = CompareByCriterion(a.StatusInfo, b.StatusInfo, primarySort, primaryOrder);
            if (result != 0) {
                return result;
            }

            result = CompareByCriterion(a.StatusInfo, b.StatusInfo, secondarySort, secondaryOrder);
            if (result != 0) {
                return result;
            }

            result = CompareByCriterion(a.StatusInfo, b.StatusInfo, tertiarySort, tertiaryOrder);
            if (result != 0) {
                return result;
            }

            result = a.StatusInfo.GameObjectId.CompareTo(b.StatusInfo.GameObjectId);
            return result != 0
                ? result
                : a.StatusInfo.Id != b.StatusInfo.Id
                    ? a.StatusInfo.Id.CompareTo(b.StatusInfo.Id)
                    : a.StatusInfo.SourceObjectId.CompareTo(b.StatusInfo.SourceObjectId);
        };
    }

    private static int CompareByCriterion(StatusInfo a, StatusInfo b, SortCriterion criterion, SortOrder order)
    {
        if (order != SortOrder.Ascending) {
            (a, b) = (b, a);
        }

        return criterion switch {
            SortCriterion.StatusType => ((int)a.StatusType).CompareTo((int)b.StatusType),
            SortCriterion.TimeRemaining => a.RemainingSeconds.CompareTo(b.RemainingSeconds),
            SortCriterion.OwnStatusFirst => a.SelfInflicted.CompareTo(b.SelfInflicted),
            SortCriterion.PartyPriority => a.PartyPriority.CompareTo(b.PartyPriority),
            SortCriterion.EnemyLetter => Nullable.Compare(a.EnemyLetter, b.EnemyLetter),
            SortCriterion.PermaIcon => a.IsPermanent.CompareTo(b.IsPermanent),
            _ => 0
        };
    }
}
