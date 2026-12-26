namespace JiaHu.Core.Progression;

public abstract record ProgressionEvent(string Message);

public sealed record SkillLearnedEvent(string DiscipleId, string SkillId, string SkillName, string Message)
    : ProgressionEvent(Message);

public sealed record SkillTrainedEvent(string DiscipleId, string SkillId, string SkillName, int ExpGained, int NewLevel, int NewExp, string Message)
    : ProgressionEvent(Message);

public sealed record SkillTierUnlockedEvent(string DiscipleId, string SkillId, string SkillName, int Level, string BonusSummary, string Message)
    : ProgressionEvent(Message);

public sealed record SkillEquippedEvent(string DiscipleId, SkillSlotType Slot, string SkillId, string SkillName, string Message)
    : ProgressionEvent(Message);

public sealed record RealmCultivatedEvent(string DiscipleId, int ExpGained, int NewTotalExp, string Message)
    : ProgressionEvent(Message);

public sealed record RealmBreakthroughEvent(string DiscipleId, string OldRealmName, string NewRealmName, string Message)
    : ProgressionEvent(Message);

public sealed record EquipmentChangedEvent(string DiscipleId, EquipmentSlot Slot, string? ItemDefId, string Message)
    : ProgressionEvent(Message);

public sealed record InjuryUpdatedEvent(string DiscipleId, InjuryStatus NewStatus, int DecadesLeft, string Message)
    : ProgressionEvent(Message);

public sealed record ProgressionActionResult(
    bool Success,
    string Message,
    IReadOnlyList<ProgressionEvent> Events)
{
    public static ProgressionActionResult Fail(string message) => new(false, message, []);
    public static ProgressionActionResult Ok(string message, params ProgressionEvent[] events) => new(true, message, events);
}
