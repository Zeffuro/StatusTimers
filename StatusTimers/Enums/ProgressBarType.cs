namespace StatusTimers.Enums;

public enum ProgressBarType
{
    CastLegacy = 0,
    Cast = 1,
    EnemyCast = 2,
    ToDo = 3,
    PartyListHp = 4,
    LimitBreak = 5,
    ToDoLegacy = 6,
    EnemyCastLegacy = 7,
    ContentGauge = 8,
    AetherGauge = 9,
    CustomDeliveries = 10,
    ItemInspection = 11,
    CollectableNegotiation = 12,
    GoldSaucerGauge = 13,
    BardArrow = 14,
}

public enum ProgressBarColorTreatment
{
    LegacyAdditive = 0,
    Auto = 1,
    Flat = 2,
    NativeTint = 3,
}

public enum ProgressBarSizing
{
    ScaleTexture = 0,
    PreserveEnds = 1,
}

internal static class ProgressBarTypeOptions
{
    public static bool SupportsBorder(ProgressBarType type)
        => type is not (ProgressBarType.CustomDeliveries or ProgressBarType.ItemInspection
            or ProgressBarType.CollectableNegotiation);

    public static bool SupportsPreservingEnds(ProgressBarType type)
        => type is ProgressBarType.Cast or ProgressBarType.EnemyCast or ProgressBarType.ToDo
            or ProgressBarType.PartyListHp or ProgressBarType.LimitBreak or ProgressBarType.ContentGauge
            or ProgressBarType.AetherGauge or ProgressBarType.CustomDeliveries or ProgressBarType.ItemInspection
            or ProgressBarType.CollectableNegotiation or ProgressBarType.GoldSaucerGauge or ProgressBarType.BardArrow;

    public static ProgressBarSizing GetEffectiveSizing(ProgressBarType type, ProgressBarSizing sizing)
        => sizing == ProgressBarSizing.PreserveEnds && SupportsPreservingEnds(type)
            ? ProgressBarSizing.PreserveEnds
            : ProgressBarSizing.ScaleTexture;
}
