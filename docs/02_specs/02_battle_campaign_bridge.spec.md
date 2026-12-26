# Slice 2：戰鬥與養成雙向橋接 Spec

- **狀態**：Implemented
- **SchemaVersion**：`1`
- **所屬層級**：`Game.Core`（`Bridge` / `Battle`） / `Game.Client`
- **前置依賴**：[01_disciple_progression.spec.md](01_disciple_progression.spec.md)

---

## 1. 目標與範圍
- 將 `DiscipleState` 的真實數值（境界倍率、裝備詞條、先天特質、武學 1～5 層熟練度、傷勢折減）無損編譯為 `BattleSetup.CustomPlayerUnits`，讓 `BattleSimulation` 維持純淨解耦。
- 將 `BattleResult` 雙向寫回 `GameState`：發放實戰熟練度與境界修為、進行輕／重傷與生死戰陣亡檢定、結算戰利品與門派好感度變化。

## 2. 資料契約
- **`BattleSlotPick`**：`(DiscipleId, Row, Col)`。
- **`CustomBattleUnitSpec`**：封裝編譯後的屬性、主動技能副本（套用 3/5 層冷卻縮減）、`ActiveSkillPowerMult` 與 `ExtraPassiveRules`（特質與裝備詞條）。
- **`MissionRewardSpec`**：銀兩、礦材、藥材、殘卷、破境丹、聲望與可能掉落的秘籍清單。
- **`BattleCampaignOutcome`**：勝敗結果、摘要列表、實得資源、解鎖秘籍與受傷弟子清單。

## 3. 核心規則
- **進戰編譯**：驗證出戰人數 `1～5` 人、無重複站位、不得包含 `Dead` 弟子；保留 `Spike 01` 原有預設路徑完全相容。
- **實戰感悟**：依參與與勝敗發放裝備外功／內功／心法的熟練度經驗（勝場額外加成），以及境界修為（勝 `+40`／敗 `+18`）。
- **傷勢檢定**：退場且 `IsLethal == true` 時 35% 機率陣亡，否則重傷 `2 旬`；存活但餘血 `< 25%` 時輕傷 `1 旬`。
- **戰利品與好感**：勝利後寫入資源、聲望、解鎖 1 本未收錄秘籍（若有），並調整目標門派關係 `-15`。

## 4. 驗收測試
- `CultivatedDisciple_ShouldOutperformUncultivatedInRealBattle`
- `ApplyBattleOutcome_ShouldGrantMasteryXpLootAndApplyInjuries`
