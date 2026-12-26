# Slice 3：門派堂口與旬／月經濟循環 Spec

- **狀態**：Implemented
- **SchemaVersion**：`1`
- **所屬層級**：`Game.Core`（`Campaign` / `Data`） / `data/` / `Game.Client`
- **前置依賴**：[02_battle_campaign_bridge.spec.md](02_battle_campaign_bridge.spec.md)

---

## 1. 目標與範圍
- 實作 `CampaignClock` 旬／月排程制（`3 旬 = 1 月`、`12 月 = 1 年`）。
- 收斂 **6 大核心堂口**（`MainHall`, `TrainingHall`, `LibraryHall`, `WorkshopHall`, `CommerceHall`, `InfirmaryHall`），每堂口上限 3 級並支援指派堂主帶來特質加成。
- 提供招募、鍛造裝備、煉製破境丹、殘卷解鎖秘籍、**滿層武學融會自創**、醫館藥材急診與本地存檔／讀檔。

## 2. 核心規則
- **旬末自動結算（`AdvanceDecade`）**：
  - 依每位存活弟子的 `ScheduledActivity` 執行 `TrainRealm`、`TrainSkill`、`HallDuty` 或 `Recuperate`。
  - 醫館與傷勢倒數遞減（醫館 ≥ 2 級或堂主具 `懸壺濟世` 額外 `-1` 旬）。
  - 商號與外門人力產出銀兩、礦材與藥材（受堂口等級與 `精打細算`／`巧手神匠` 堂主加成）。
- **月結（`Decade == 3`）**：扣除弟子俸祿（銀兩下限 `0`）、收取分舵進貢、檢定門派升階、刷新委託與招募候選池、產生 1 則江湖動態，並推進終局大劫倒數。
- **滿層融會自創（`FuseCustomSkill`）**：主外功須達第 5 層、輔武學至少第 3 層，消耗 `2 殘卷 + 250 銀兩`，生成強化後的新 `ActiveSkillDef` 並持久化於 `Sect.CustomActiveSkills`。

## 3. 驗收測試
- `FullCampaignLoop_ShouldAdvanceDecadesUpgradeHallsHireCraftFuseAndPersistSave`
