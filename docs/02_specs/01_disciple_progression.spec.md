# Slice 1：弟子養成系統 Spec

- **狀態**：Implemented
- **SchemaVersion**：`1`
- **所屬層級**：`Game.Core` / `data/` / `Game.Client`
- **前置依賴**：[00_core_architecture.spec.md](00_core_architecture.spec.md)

---

## 1. 目標與範圍（Goals / Non-Goals）

### Goals
- 落地統一存檔根模型 `GameState`（Save Schema v1）與 `GameStateSerializer`。
- 建立純資料驅動的弟子養成目錄 `data/slice01_progression.json`（6 大境界、8 個質變先天特質、武學 1～5 層熟練度曲線、6 件裝備詞條）。
- 實作純 C# `DiscipleProgressionService`，提供完整的修習、裝備、演練、閉關、突破、裝備穿脫與傷勢計算，並能即時產出 `EffectiveDiscipleStats`。
- 在 Godot 客戶端新增 `[弟子養成 (Slice 1)]` 可玩介面，讓玩家立即體驗弟子養成與詞條變化。

### Non-Goals（留待後續切片）
- **Slice 2**：將 `DiscipleState` 編譯進 `BattleSimulation`，並把戰後感悟／掉落／傷勢寫回 `GameState`。
- **Slice 3**：旬／月推進時鐘、6 大堂口建造升級、招募與醫館療傷循環。
- **Slice 4**：NPC 門派外交、分舵自治與終局大劫。

---

## 2. 資料契約（Data Schema）

- **`RealmDef`**：`Id`, `Name`, `StatMultiplier`, `RequiredExpToNext`, `RequiredPillsToNext`, `NextRealmId`。
- **`TraitDef`**：`Id`, `Name`, `Description`, `Category`, `StatBonus`（基礎數值與百分比修正）, `ProgressionMod`（熟練／修為／裝備／堂口／傷期修正）, `CombatRule`（直接複用 `PassiveRuleDef`）。
- **`MasteryTierDef`**：`Level (1..5)`, `ExpToNext`, `PowerMultiplier`, `TierTitle`, `UnlocksTier3Bonus`, `UnlocksTier5Bonus`, `EnablesFusion`。
- **`SkillTierBonusDef`**：定義指定 `SkillId` 在 `3 層（小成）` 與 `5 層（登峰造極）` 解鎖的文字說明、威力加成與冷卻縮減。
- **`EquipmentDef`**：`Id`, `Name`, `Description`, `Slot (Weapon/Armor)`, `Rarity`, `HpBonus/AtkBonus/DefBonus/SpeedBonus/GuardBonus`, `CombatRule`（可選，複用 `PassiveRuleDef`）。
- **`GameState`（Save Schema v1）**：包含 `SchemaVersion`, `CampaignSeed`, `Clock`, `Sect`（含 `BreakthroughPills`、`UnlockedManualIds`、`InventoryItems`）, `Disciples`, `World`。

---

## 3. 核心規則與計算公式

### 3.1 境界突破
- 基礎屬性依境界倍率線性放大：`BaseAttr * Realm.StatMultiplier`。
- 突破條件：`InjuryStatus` 不得為 `Dead` 或 `SevereInjury`、`NextRealmId != null`、`RealmExp >= RequiredExpToNext` 且 `Sect.Resources.BreakthroughPills >= RequiredPillsToNext`。

### 3.2 先天特質（Transformative Traits）
- 每位核心弟子天生持有 `2～3` 個特質，橫跨戰鬥規則、修煉效率、裝備增幅、傷勢縮短與未來堂口加成（例：`過目不忘` +35% 武學熟練度、`巧手神匠` +25% 裝備屬性、`金剛不壞` 傷勢旬數 -1）。

### 3.3 武學熟練度（1～5 層）
- 單次演練獲得經驗：`round(baseExp * Potential * (1 + traitSkillBonus + activeBonusIfActiveSkill))`。
- 達門檻自動進階並保留溢出經驗，最高 **5 層（登峰造極）** 且 `Exp` 歸零不溢出。
- `3 層` 觸發小成解鎖；`5 層` 觸發圓滿解鎖並標記為可參與「融會自創」。

### 3.4 裝備與傷勢修正
- `EffectiveAttr = (Base * RealmMult + InternalArtBonus + TraitFlat + EquipFlat * (1 + ArtisanBonus)) * (1 + TraitPercent) * InjuryMult`
- `InjuryMult`：`Healthy = 1.00`、`LightInjury = 0.85`、`SevereInjury = 0.65`、`Dead = 0.00`。

---

## 4. 不變量與邊界條件（Invariants）

1. **藏經閣授權**：未收錄於 `Sect.UnlockedManualIds` 的武學不可修習。
2. **已習得與槽位匹配**：未習得武學不可裝備至 `Loadout`，且必須與槽位類型（`Active` / `Internal` / `Passive`）一致。
3. **裝備實例守恆**：穿脫與替換裝備時，倉庫與所有弟子身上合計的裝備實例數必須保持恆定，絕不複製或遺失。
4. **熟練度上限不溢出**：`Level` 永遠位於 `1..5`，滿級後 `Exp == 0`。
5. **重傷封鎖突破**：`SevereInjury` 或 `Dead` 狀態禁止突破。
6. **存檔往返等價**：`GameState` 經 `GameStateSerializer` 序列化與反序列化後完全等價，且拒絕不支援的 `SchemaVersion`。

---

## 5. 驗收測試案例（`tests/Game.Tests/DiscipleProgressionTests.cs`）

- `ProgressionCatalog_ShouldLoadAndCrossValidateWithBattleCatalog`
- `LearnAndEquipSkill_ShouldEnforceLibraryAndMasteryInvariants`
- `TrainSkill_ShouldApplyTraitAndPotentialMultipliersAndUnlockTier3AndTier5`
- `RealmBreakthrough_ShouldConsumePillsBoostStatsAndBlockWhenSeverelyInjured`
- `EquipmentSwap_ShouldConserveAllItemInstancesAndApplyArtisanTrait`
- `InjuryPenalty_ShouldReduceEffectiveStatsAndTraitShouldShortenDuration`
- `GameState_JsonRoundTrip_ShouldBeFullyEquivalent`
