using StatusTimers.Enums;
using System.Collections.Generic;
using System.Linq;

namespace StatusTimers.Models;

public record DummyStatusTemplate(
    uint Id,
    uint IconId,
    string Name,
    float MaxSeconds,
    StatusCategory StatusType,
    bool IsPermanent = false
) {
    internal static readonly DummyStatusTemplate Embolden = new(1239, 213409, "Embolden", 20, StatusCategory.Buff);
    internal static readonly DummyStatusTemplate VulnerabilityUp = new(2912, 217101, "Vulnerability Up", 30, StatusCategory.Debuff);
    internal static readonly DummyStatusTemplate CausticBite = new(1200, 212616, "Caustic Bite", 45, StatusCategory.Debuff);

    private static readonly DummyStatusTemplate[] Combined = [
        Embolden,
        VulnerabilityUp,
        new(786, 212578, "Battle Litany", 15, StatusCategory.Buff),
        new(62, 215520, "Damage Down", 20, StatusCategory.Debuff),
        new(1822, 213709, "Technical Finish", 20, StatusCategory.Buff),
        new(18, 215007, "Poison", 15, StatusCategory.Debuff),
        new(2174, 212532, "Brotherhood", 15, StatusCategory.Buff),
        new(9, 215009, "Slow", 10, StatusCategory.Debuff)
    ];

    private static readonly DummyStatusTemplate[] Buffs = Combined.Where(s => s.StatusType == StatusCategory.Buff).ToArray();
    private static readonly DummyStatusTemplate[] Debuffs = Combined.Where(s => s.StatusType == StatusCategory.Debuff).ToArray();
    private static readonly DummyStatusTemplate[] MultiDoT = [
        CausticBite,
        new(1201, 212617, "Stormbite", 45, StatusCategory.Debuff),
        new(1228, 213304, "Higanbana", 60, StatusCategory.Debuff),
        new(3871, 212661, "High Thunder", 30, StatusCategory.Debuff)
    ];

    internal static IReadOnlyList<DummyStatusTemplate> For(NodeKind kind) => kind switch {
        NodeKind.Buffs => Buffs,
        NodeKind.Debuffs => Debuffs,
        NodeKind.MultiDoT => MultiDoT,
        _ => Combined
    };

    internal StatusInfo Create(float seconds, bool selfInflicted = true, ulong actorId = 0, string? actorName = null, char? letter = null) =>
        new(Id, IconId, Name, string.Empty, seconds, MaxSeconds, actorId, actorId, selfInflicted, 0, 0,
            IsPermanent, actorName, letter, StatusType);
}
