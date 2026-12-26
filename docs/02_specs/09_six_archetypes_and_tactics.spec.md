# Slice 9：六大武學流派、戰術條件與自由點將 Spec

- **狀態**：Implemented
- **所屬層級**：`Game.Core` / `data/` / `Game.Client`

## 1. 目標
- 在原有 `流血+引爆`、`破韌+連擊`、`援護+反擊` 基礎上，擴充 **4 項新戰鬥機制**：
  - `Poison`（毒煞：持續真傷，每 2 秒才衰減 1 層，可被 `DetonatePoison` 引爆）
  - `Stun`（點穴：暫停目標 `ActionGauge` 行動條累積）
  - `InternalInjury`（內傷：目標施放主動外功時觸發 `內傷反噬` 真傷）
  - `Shield`（護盾：優先於氣血吸收非真實傷害）
- 武學庫擴充至 **18 外功 / 10 內功 / 16 心法 / 6 陣法 / 6 預設流派隊**。
- 導入精簡版 **`TacticCondition`**（預設／優先後排／斬殺殘血／留氣破韌後發／留氣流毒後發／半血守禦）。
- 升級 **滿層融會自創**：自創外功真正繼承副武學的 `CombatTag` 與機制效果。
- **實戰自由點將**：戰役布陣可從全部存活核心弟子中自由替換上陣人選與調整戰術指令。

## 2. 驗收測試
- `ExpandedCatalog_ShouldHaveSixArchetypesAndPassValidation`
- `NewMechanics_PoisonStunInternalInjuryShield_ShouldAllOperateAndReport`
- `TacticCondition_AndTrueCustomFusion_ShouldChangeCombatBehavior`
- `SixPresetsSweep_180Battles_ShouldStayBalancedAndFast`
