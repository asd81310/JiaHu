# OPTIMIZATION_LOG.md — JiaHu（江湖錄）優化紀錄

每輪優化前先讀取本檔，改完必須通過 `dotnet test` 與 Godot C# 建置才可宣告完成。

---

## 紀錄總表

| 輪次 | 基準 / 日期 | 套用 Skill | 主要改善 | 驗證結果 |
| --- | --- | --- | --- | --- |
| Baseline | `8a6c7e1` (2026-12-27) | — | 階段一重構完成：`DeterministicSeed` 子流隔離、移除核心 Hardcode、`CampaignEngine` 拆為 Facade + 5 Service、`Main.cs` 抽離 `BattleArenaController` / `CampaignSaveManager` / `BattleVfxHelper` / `VisualQaRunner` | `dotnet test` 152/152 通過；Godot C# 建置 0 警告 / 0 錯誤；Visual QA 通過 |
| S1 | 2026-12-27 | `sakurai`、`game-feel`、`game-ui-ux`、`godot-ui-control`、`godot-csharp`、`rpg`、`save-systems`、`fluentassertions` | 原子存檔與 `.bak` 還原／獨立自動存檔／Schema 遷移骨架；`AutoEquip` 改用強化＋詞條實戰評分；戰鬥 Hit-Stop、Trauma 震動、暗墨描邊 VFX、預備→出招→收招與減震護眼切換；`expand` 延伸與彈窗焦點管理（含無警告延遲聚焦）；新增 6 項 FluentAssertions 單元測試 | `dotnet test` 158/158 通過；Godot C# 建置 0 警告 / 0 錯誤；Headless smoke 0 錯誤；Visual QA 15 張截圖 0 警告 / 0 錯誤 |
| S2 | 2026-12-27 | `rpg`、`sakurai`、`fluentassertions` | 戰鬥數值成長性：新增 `CombatScalingDef` 與 `BattleCombatFormulas`，讓流血／毒煞／內傷／引爆／護盾／治療／掌門絕學動態掛鉤境界倍率；修正 SuddenDeath 雙重乘算；修正護盾吸收傷害統計口徑並新增 `ShieldAbsorbed`；移除 `BattleInsightAnalyzer` 與開局抽角硬編碼技能／陣法 ID；調校六大流派同境界平衡（五毒／內傷護盾過強、破韌偏弱） | `dotnet test` 164/164 通過；Godot C# 建置 0 警告 / 0 錯誤 |
| S3 | 2026-12-27 | `rpg`、`sakurai`、`fluentassertions` | 裝備與流派構築正回饋：新增 `EnhanceLevelConfig`（+1～+5 階梯強化成本與基礎／詞條雙重倍率）、詞條 `tags` 與品質升階加成；抽出 `EquipmentScoringHelper` 統一 `ComputeEffectiveStats`／`ComputeItemStatValues` 單一真相來源；`AutoEquipAvailableItems` 升級為兩階段（補空位＋遞迴換裝升級）並導入職業權重與流派標籤共鳴加分；修正裝備詞條導致的點穴隊 100% 永控問題 | `dotnet test` 168/168 通過；Godot C# 建置 0 警告 / 0 錯誤 |
| S4 | 2026-12-27 | `sakurai`、`rpg`、`fluentassertions` | 經濟與風險回報：新增 `EconomyRulesDef` 與 `EconomyBalanceHelper`；修正月底花光銀兩免付俸祿漏洞（導入 `SalaryArrears` 欠薪累計、月結聲望 -6 與修煉效率 -25%，可主動補發清償）；修正分舵過快回本與無條件設舵（階梯建造成本 480+120n、月維持費 15、回本約 8.7 月、品級上限、關係門檻 ≥10、交惡減半／盟友 +25% 進貢） | `dotnet test` 172/172 通過；Godot C# 建置 0 警告 / 0 錯誤 |
| S5 | 2026-12-27 | `game-feel`、`sakurai`、`godot-csharp` | 戰鬥表現層與即時介入回饋：新增 `BattleAudioSynth` 程序化優先序音效池與 `BattleEventPresenter` 分層事件演出；強化破韌碎盾、重創、引爆（閃光→爆炎→墨煙）、前排援護護盾與掌門絕學演出；新增 5 階傷害跳字、WCAG 限流畫面閃光、真實時間微縮放與團隊姿態光框／橫幅／快捷鍵（Q/W/E/R/F）；全面修復 VFX/浮字/Tween 擁有權與每幀 StyleBox 分配，並通過連戰零殘留檢查 | `dotnet test` 172/172 通過；Godot C# 建置 0 警告 / 0 錯誤；Headless smoke 0 錯誤；Visual QA + 連戰衛生檢查通過 |
| S6 | 2026-12-27 | `game-ui-ux`、`godot-ui-control`、`sakurai`、`fluentassertions` | UI/UX 資訊層級、減點擊與 Godot Control 體檢：支援已穿戴裝備直接強化／洗詞條（免先卸下）；新增頂部雙列 `TopCampaignBar`（全域快捷推進旬結算、資源膠囊與欠薪補發）；升級 `DecadeSummaryModal` 一鍵全體破境／補發／前往療傷；重構 `SectMountainView` KPI 與精簡建造卡、抽出 `SectWorkshopPanel` 與 `DiscipleEquipmentPanel`、升級 `DiscipleCultivationView` 優先度名冊卡；新增 `BattlePrepBriefBar` 戰前摘要條、置頂 `PrepInspectorPanel` 破綻警告、強化 `ResultBreakdownPanel` 敗因診斷主卡與戰敗直達養成；統一 `ThemeHelper` Focus/Disabled/Tooltip/OptionButton 主題與 `ApplyFullRect` | `dotnet test` 175/175 通過；Godot C# 建置 0 警告 / 0 錯誤；Headless smoke 0 錯誤；Visual QA 16 張 1920x1080 截圖 + 連戰衛生檢查通過 |
| S7 | 2026-12-27 | `save-systems`、`fluentassertions` | 存檔系統健壯性升級：`CoreInfo.SchemaVersion` 升至 `2`，實作 `GameStateMigrationPipeline`（`v1→v2` 逐步遷移管線與 `UnsupportedSchemaVersionException` 未來版本拒絕）；強化 `GameStateModels.Normalize` 與 `GameStateReconciler`（缺欄位預設、雙向堂主關聯修復、舊檔無 `MountainGrid` 重建與未知建築／武學／詞綴／裝備優雅降級）；升級 `SaveFileStore`（唯一同目錄 `.tmp` + `Flush(true)` 原子取代、3 層 `.bak/.bak.1/.bak.2` 輪替備份且絕不以毀檔覆寫健康備份、`SaveLoadResult` 與 `TryLoadOrDegrade`）；客戶端 `CampaignSaveManager`／`Main.cs` 串接結構化載入提示 | `dotnet test` 194/194 通過；Godot C# 建置 0 警告 / 0 錯誤 |
| S8 | 2026-12-27 | — | 核心瘦身與架構對齊：拆解 `EconomyCraftingService`（1,023 行→4 個專責 Service）、`BattleSimulation`（1,279 行→567 行＋`BattleCommandService`/`BattleEffectExecutor`/`RuleEvaluator`）與 `BattleArenaController`（1,507 行→573 行＋`BattleCommanderHud`/`BattlePrepCoordinator`/`BattlePlaybackDriver`）；徹底移除 `CrimsonAllianceFactionId` 硬編碼改讀 `worldCatalog.EndgameCrisis.FactionId`；同步更新 `AGENTS.md` 現行行數與階段二目標 | `dotnet test` 194/194 通過；Godot C# 建置 0 警告 / 0 錯誤 |
| S9 | 2026-12-27 | — | 階段二收尾與護欄補齊：拆解 `CampaignTurnOrchestrator`（846→205 行＋2 個 Service）、`DiscipleProgressionService`（1,105→333 行＋3 個 Service）、`TitleAndCreationView`（1,291→264 行＋5 個元件，並清除 `ShortSkillName`/`GetOriginAccentColor` 硬編碼）；完成 `client/Game.Client/scripts/` 6 大功能子目錄歸位；補齊 `AGENTS.md` 第 9.4 節機械式自檢 | `dotnet test` 194/194 通過；Godot C# 建置 0 警告 / 0 錯誤 |

---

## Round S1 詳細檢核（2026-12-27）

- **`save-systems`**：
  - 新增 `src/Game.Core/Data/SaveFileStore.cs`（`.tmp` + `Flush(true)` + `.bak` 備份 + `File.Move` 原子取代，讀取失敗自動回退 `.bak`）。
  - 升級 `src/Game.Core/Data/GameStateSerializer.cs`（解析 `JsonObject` 檢核 `schemaVersion`、拒絕未來版本、預留 `MigrateSchema` 遷移迴圈、載入後正規化負數資源與空集合）。
  - 升級 `client/Game.Client/scripts/CampaignSaveManager.cs`（手動存檔 `campaign_slot1.json` 與自動存檔 `campaign_autosave.json` 分流，自動挑選較新且可讀的存檔並標示【手動／自動存檔】及（備份還原））。
- **`rpg`**：
  - `src/Game.Core/Progression/DiscipleProgressionService.cs` 新增 `ComputeItemScore`，`AutoEquipAvailableItems` 改依強化等級、詞條加成與特殊效果綜合評分挑選裝備。
- **`sakurai` + `game-feel` + `godot-csharp`**：
  - 新增 `client/Game.Client/scripts/BattleFeedbackController.cs`（真實時間 `Time.GetTicksUsec()` Hit-Stop 頓幀與 Trauma 鏡頭震動、依強度切換垂直／雙軸模式、支援 2x 減半與 4x 略過、`_ExitTree()` 自動復位）。
  - 升級 `client/Game.Client/scripts/BattleVfxHelper.cs`（劍氣弧線與爆點加入暗墨描邊提升明暗背景辨識度，新增 4 向火花與 KO 退場衝擊波 `SpawnDefeatBurst`）。
  - 升級 `client/Game.Client/scripts/UnitCardView.cs`（攻擊「預備→出招→收招」緩動、受擊縮放擠壓與分級閃光、`_ExitTree()` 清理 Tween 與狀態復位）。
  - 升級 `client/Game.Client/scripts/BattleArenaController.cs`（指揮列新增「減震護眼」切換鈕；戰前推演與實戰種子改用 `DeterministicSeed.Derive`）。
- **`godot-ui-control` + `game-ui-ux`**：
  - `client/Game.Client/project.godot` 加上 `window/stretch/aspect="expand"`。
  - `Main.cs` 加入 `SyncModalFocusTrap()`（彈窗開啟時停用 `_appRoot` 的 `FocusBehaviorRecursive` / `MouseBehaviorRecursive`）、`Esc` 關閉戰果面板，以及奇遇探索改用 `DeterministicSeed.Derive`。
  - `DecadeSummaryModal`、`QiyuEventModal`、`ResultBreakdownPanel`、`CampaignEndingModal` 啟用主按鈕 `FocusModeEnum.All` 並以安全 `Callable.From(...).CallDeferred()` 聚焦（實機 Visual QA 驗證 0 警告 / 0 錯誤）。
- **`fluentassertions`**：
  - 新增 `tests/Game.Tests/SkillDrivenPolishTests.cs`（6 項測試涵蓋 `.bak` 損毀還原、未來 Schema 拒絕與負數正規化、全裝備穿脫零飄移、`AutoEquip` 強化／詞條優先、高防禦不免疫與境界戰力單調遞增）。

### 驗證結果
- `dotnet test "D:\Game\JiaHu\JiaHu.sln" --nologo -v minimal`：**158 / 158 通過**（492 ms）。
- `dotnet build "D:\Game\JiaHu\client\Game.Client\Game.Client.csproj" --nologo -v minimal`：**0 警告 / 0 錯誤**。
- Godot 4.8 headless smoke（`--quit-after 120`）：**exit 0，0 `SCRIPT ERROR` / `ERROR:`**。
- Godot 4.8 Vulkan `--visual-qa`：**15 張 1920x1080 截圖 `err=Ok`，0 警告 / 0 錯誤**，已實際檢視 `02_opening_guided_start.png`、`05b_qiyu_result_modal.png`、`06_campaign_battle_prep.png`、`07_battle_live_polished.png`、`08_result_breakdown.png`。

---

## Round S2 詳細檢核（2026-12-27）

- **資料驅動戰鬥成長（`rpg` + `sakurai`）**：
  - `src/Game.Core/Models/CatalogModels.cs` 新增 `CombatScalingDef` 與 `GameCatalog.CombatScaling`（含向下相容預設值），同步於 `data/spike01_catalog.json` 新增 `combatScaling` 區塊。
  - `src/Game.Core/Models/BattleModels.cs` 與 `src/Game.Core/Battle/BattleUnit.cs` 新增 `PowerScale` 與 `ShieldAbsorbed`。
  - `src/Game.Core/Bridge/BattleAdapter.cs` 傳入玩家境界倍率與敵方 `StatScale` 至 `PowerScale`。
  - 新增 `src/Game.Core/Battle/BattleCombatFormulas.cs`，統一流血、毒煞、內傷、引爆、護盾、治療與掌門絕學（萬劍歸宗／護山金鐘）之動態倍率公式與 source ID 常數。
- **護盾吸收統計與 SuddenDeath 修正**：
  - `src/Game.Core/Battle/BattleSimulation.cs` 移除 DoT 與內傷反噬呼叫端重複乘算 `GetSuddenDeathMultiplier()` 的問題。
  - 抽出 `ApplyUnitDamage`，先以護盾吸收前之 `effectiveDamage` 計入 `DamageDealt`／`TotalDamage`／`DamageTaken`，並獨立累計 `ShieldAbsorbed`；全額被護盾吸收時發出「護盾吸收」事件避免零傷幽靈事件。
  - 新增 `BattleSimulation.GetCommanderSkillPreview` 提供即時動態倍率預覽。
- **移除硬編碼 ID**：
  - `src/Game.Core/Campaign/CampaignTurnOrchestrator.cs` 改以 `MartialTier.Basic` + 職業 `CombatTag` 親和性動態挑選開山入門武學。
  - `src/Game.Core/Battle/BattleInsightAnalyzer.cs` 內部改以 `EffectType.InterceptAndCounter` 與陣法標籤判斷，不再依賴寫死的 `pas_guard_counter`／`frm_spearhead`／`frm_tortoise`。
- **六大流派同境界對戰調校（`data/spike01_catalog.json`）**：
  - 透過 `realm_1` 與 `realm_5` 90 場循環賽發現五毒消耗隊護盾與毒爆過強（100% 勝率）、破韌連擊隊偏弱（0%～3.3%）。調整 `poisonBasePerStack`（11→7.5）、`internalInjuryBasePerStack`（28→18）、`bleedBasePerStack`（14→15.5）、`pas_venom_burst`（46→32）、`act_toxic_palm`（3→2 層毒）、`act_plague_rain`（2→1 層毒）、`frm_venom_mist`（35%→20%）、護盾數值適度下修，並強化 `act_shatter_palm`／`act_cloud_pierce`／`act_rapid_sword`／`pas_combo_chase`／`pas_breaker_frenzy`／`int_gale_sutra`。
- **`fluentassertions`**：
  - 新增 `tests/Game.Tests/CombatScalingBalanceTests.cs`（6 項測試涵蓋境界倍率成長、無雙重 SuddenDeath、掌門絕學動態預覽、護盾吸收守恆、反硬編碼與六大流派 `realm_1`/`realm_5` 循環對戰）。

### 驗證結果
- `dotnet test "D:\Game\JiaHu\JiaHu.sln" --nologo -v minimal`：**164 / 164 通過**（531 ms）。
- `dotnet build "D:\Game\JiaHu\client\Game.Client\Game.Client.csproj" --nologo -v minimal`：**0 警告 / 0 錯誤**。

---

## Round S3 詳細檢核（2026-12-27）

- **階梯強化曲線與詞條成長（`rpg`）**：
  - `src/Game.Core/Progression/EquipmentAffixModels.cs` 新增 `EnhanceLevelConfig`、`EquipmentExpansionCatalog.EnhancementLevels`、`RarityUpgradeStatBonusPerTier` 與 `EquipmentAffixDef.Tags`。
  - `data/slice12_equipment.json` 配置 `+1`～`+5` 階梯成本（`60/4` → `90/6` → `135/9` → `195/13` → `270/18`）及雙重倍率（基礎 `1.15x`～`2.00x`、詞條 `1.10x`～`1.70x`），並為全部 10 條詞條補齊 `tags`。
  - 新增 `src/Game.Core/Progression/EquipmentScoringHelper.cs` 作為裝備數值、強化倍率、階梯成本與職業／流派共鳴評分的單一真相來源。
- **AutoEquip 升級與單一真相來源**：
  - `src/Game.Core/Progression/DiscipleProgressionService.cs` 重構 `ComputeEffectiveStats` 與 `ComputeItemStatValues` 共用 `EquipmentScoringHelper.ComputeItemStats`，並將 `aff.Tags` 納入 `AnalyzeDiscipleBuild` 與 `GetSkillSynergyNote`。
  - `AutoEquipAvailableItems` 升級為「第一階段：補齊空槽」＋「第二階段：遞迴換裝升級（最多 2 輪級聯）」，依角色定位權重與流派標籤共鳴（+36／標籤）評分。
  - `src/Game.Core/Campaign/EconomyCraftingService.cs` 與 `CampaignEngine.cs` 新增 `GetEnhanceCost`，`EnhanceEquipment` 改讀階梯曲線，`ReforgeEquipmentAffixes` 若洗出相同詞條集合則確定性重骰一次。
- **點穴＋詞條永控平衡調校**：
  - 透過 `realm_4` 全流派 +3 詞條裝 90 場循環賽發現點穴封脈隊受 `aff_seal`／`aff_swift` 疊加達成 100% 勝率。適度調降 `data/slice12_equipment.json` 的 `aff_seal`（`0.8s→0.5s`、`CD 3.5s→4.5s`）、`aff_swift`（`速 +6→+4`），以及 `data/spike01_catalog.json` 的 `pas_stun_execute`（`1.3x→0.85x`、`CD 1.6s→2.4s`）、`act_finger_seal`（`1.4s→1.0s`）、`act_orchid_hand`（`1.2s→0.9s`）。
- **`fluentassertions`**：
  - 新增 `tests/Game.Tests/EquipmentProgressionFeedbackTests.cs`（4 項測試涵蓋強化成本單調遞增與扣款一致、詞條與品質升階成長、AutoEquip 升級與共鳴評分、六大流派 `realm_4` +3 詞條裝鏡像對戰與循環賽）。

### 驗證結果
- `dotnet test "D:\Game\JiaHu\JiaHu.sln" --nologo -v minimal`：**168 / 168 通過**（560 ms）。
- `dotnet build "D:\Game\JiaHu\client\Game.Client\Game.Client.csproj" --nologo -v minimal`：**0 警告 / 0 錯誤**。

---

## Round S4 詳細檢核（2026-12-27）

- **資料驅動經濟規則與單一真相來源（`sakurai` + `rpg`）**：
  - `src/Game.Core/Campaign/WorldCatalogModels.cs` 新增 `EconomyRulesDef` 與 `WorldCatalog.EconomyRules`（含向下相容預設值），同步於 `data/slice02_04_world.json` 新增 `economyRules` 區塊。
  - `src/Game.Core/Progression/GameStateModels.cs` 於 `SectResources` 新增 `SalaryArrears` 欄位。
  - 新增 `src/Game.Core/Campaign/EconomyBalanceHelper.cs`，統一管理應付俸祿、欠薪修煉懲罰倍率、品級分舵上限、遞增建舵成本與外交淨貢計算。
- **杜絕無腦最優解（風險／回報對稱）**：
  - `CampaignTurnOrchestrator.AdvanceDecade` 移除 `Math.Max(0, Silver - salary)` 免付漏洞，改為累計 `SalaryArrears`、扣除聲望（`6` 點/月）並觸發下月修煉效率 `-25%` 懲罰。
  - `EconomyCraftingService` 同步將欠薪倍率套用至 `ComputeDecadeTrainingRates`（預覽與實結算完全一致），`PreviewNextDecadeYield` 改走 `EconomyBalanceHelper` 單一真相來源，並新增 `PaySalaryArrears` 讓玩家可隨時補發清償避免軟鎖。
  - `WorldDiplomacyService.EstablishBranch` 導入品級上限（不入流 0／三流 1／二流 2／一流 4／盟主 8）、關係門檻（`≥10` 或已擊破）、階梯成本（`480 + 120×既有數`）、月維持費 `15` 銀（首座淨利 +55 銀／+6 望，約 8.7 個月回本）及外交動態倍率（交惡減半／盟友 +25%）。
- **`fluentassertions`**：
  - 新增 `tests/Game.Tests/EconomyRiskRewardTests.cs`（4 項測試涵蓋月底零銀兩欠薪懲罰與補發清償、月結預覽與實結算完全一致、分舵遞增成本／關係／上限／回本期／外交倍率，以及六大流派 `realm_4` 終驗循環賽）。

### 驗證結果
- `dotnet test "D:\Game\JiaHu\JiaHu.sln" --nologo -v minimal`：**172 / 172 通過**（605 ms）。
- `dotnet build "D:\Game\JiaHu\client\Game.Client\Game.Client.csproj" --nologo -v minimal`：**0 警告 / 0 錯誤**。

---

## Round S5 詳細檢核（2026-12-27）

- **1. 關鍵瞬間回饋（`game-feel` + `sakurai` #003/#047/#016/#056/#103/#130/#221）**：
  - 新增 `client/Game.Client/scripts/BattleEventPresenter.cs`，抽離戰鬥事件演出並依威力分層觸發微頓幀、Trauma 雙頻震動、微縮放（`TriggerZoomPunch`）、WCAG 2.3.1 限流全場閃光（1 秒內最多 3 次）與元素受擊閃爍。
  - 升級 `client/Game.Client/scripts/BattleVfxHelper.cs`，新增破韌碎盾（`SpawnGuardBreakShatter`）、流派引爆多段演出（`SpawnDetonationBurst`：閃光→爆炎→黑煙環）、前排援護護盾弧（`SpawnInterceptShield`）、萬劍歸宗三劍齊落（`SpawnTenThousandSwordsVolley`）、護山金鐘罩（`SpawnMountainBellDome`）與姿態波紋（`SpawnStanceWave`）。
  - 升級 `client/Game.Client/scripts/UnitCardView.cs` 支援 5 階傷害跳字（`Subtle` / `Normal` / `Skill` / `HeavyCrit` / `KeyBanner`），拉開普攻、護盾吸收、持續傷害、外功技能、重創／破韌與流派引爆的字級、彈跳曲線與停留時間差異。
- **2. 即時介入感與節奏轉折（`sakurai` #032/#165）**：
  - 新增 `client/Game.Client/scripts/BattleAudioSynth.cs`（純記憶體合成 16-bit mono 22050Hz `AudioStreamWav`，6 通道 `AudioStreamPlayer` 優先序搶占池，具短促起音與防破音正規化），區分普攻、外功、援護格擋、姿態切換、重創、引爆、破韌、擊倒、氣勢集滿與兩大掌門絕學音效，並於指揮列提供「音效／靜音」切換。
  - `BattleArenaController.cs` 新增陣地頂部動態橫幅（`ShowBattleCallout`）、我方團隊姿態光框與狀態徽章（鋒矢紅／龜甲金／散陣青）、氣勢集滿邊緣提醒與動態傷害／治療預覽 Tooltip，並新增鍵盤快捷鍵 `Q/W/E`（切換姿態）與 `R/F`（施放掌門絕學）。
- **3. Godot C# 生命週期與記憶體釋放（`godot-csharp`）**：
  - 所有 VFX 改由根 `Node2D` 持有 `Tween`（`SetIgnoreTimeScale(true)`），新增 `ClearLayer` 與上限 `MaxActiveVfxNodes = 48`。
  - `UnitCardView.cs` 追蹤並清理所有浮動文字 `_floatingLabels` 與 `Tween`；修復 `PlayGuardBreakShake` 未追蹤閃光 Tween；將 `_rowChip` 與卡片 `StyleBoxFlat` 改為快取就地改色，消除每幀大量配置。
  - `BattleArenaController.cs` 快取姿態鈕與掌門絕學鈕的 `StyleBoxFlat`，改用具名事件處理器於 `_ExitTree()` 解除訂閱，並於開戰、跳過結算、返回布陣與 `_ExitTree()` 呼叫 `ClearAllTransientBattleEffects()`；`Main.cs` 於 `_ExitTree()` 安全終止 `_toastTween`。
  - `VisualQaRunner.cs` 新增 `07b_battle_intervention.png` 截圖與連戰衛生檢查，實證兩場連續戰鬥結束返回布陣後 `fx=0, labels=0, hitStop=False`。

### 驗證結果
- `dotnet test "D:\Game\JiaHu\JiaHu.sln" --nologo -v minimal`：**172 / 172 通過**（536 ms）。
- `dotnet build "D:\Game\JiaHu\client\Game.Client\Game.Client.csproj" --nologo -v minimal`：**0 警告 / 0 錯誤**。
- Godot 4.8 headless smoke（`--quit-after 150`）：**exit 0，0 `SCRIPT ERROR` / `ERROR:` / `WARNING:`**。
- Godot 4.8 Vulkan `--visual-qa`：**16 張 1920x1080 截圖 `err=Ok`**，`Multi-battle hygiene check PASSED (after B1: fx=0, labels=0; after B2: fx=0, labels=0)`，並已透過 `read_file` 檢視 `07_battle_live_polished.png` 與修正後的 `07b_battle_intervention.png`，確認無文字重疊或裁切。

---

## Round S6 詳細檢核（2026-12-27）

### UI 流程與資訊層級改善前後對照

| 項目 | 改善前（Before） | 改善後（After） | 效益 / 依據 |
| --- | --- | --- | --- |
| **穿戴中裝備強化／洗詞條** | 必須至弟子養成卸下 → 切回宗門排程工坊 → 下拉選取強化／洗煉 → 再切回弟子養成重新穿戴（≥ 6 次點擊＋跨頁來回） | `EconomyCraftingService` 支援直接檢索倉庫與弟子身上裝備；`DiscipleEquipmentPanel` 提供免卸下「直接強化」鈕，`SectWorkshopPanel` 統一列出 `[弟子·穿戴]` 與 `[倉庫]` 裝備並可就地強化／洗詞條（1～2 次點擊） | 消除多餘切換與點擊（`sakurai` #167） |
| **強化費用顯示一致性** | `SectDashboardView` 硬編碼「強化(6礦+90銀)」，與 S3 階梯強化曲線不符 | `SectWorkshopPanel` 與 `DiscipleEquipmentPanel` 一律呼叫 `CampaignEngine.GetEnhanceCost`，動態顯示 `+N (X礦/Y銀)` 與精確缺口 | 單一真相來源（SSoT） |
| **旬結算推進與破境／補發** | 須切回「2. 宗門排程」才能推進下旬；結算報告無法就地破境或補發欠薪；`前往弟子養成` 也不會選取可行動弟子 | 抽出雙列 `TopCampaignBar`：常駐「結束本旬 →」快捷推進鈕＋月結預覽 Tooltip；`DecadeSummaryModal` 內建「一鍵全體破境」、「立即補發」與「前往療傷 →」，並自動跳至首位可破境／負傷弟子 | 大幅減少跨頁往返 |
| **全域資源與警報可讀性** | 頂部資源與導覽擠在同一行純文字，難以 3 秒掃視缺口或欠薪 | `TopCampaignBar` 拆為導覽列（作用分頁加 `▸` 與高亮金框）＋資源膠囊列（銀／礦／藥／殘卷／破境丹／聲望／弟子）；月結銀不足轉琥珀警告、缺破境丹加 `!`、欠薪顯示紅底警示膠囊與「補發」鈕 | 3 秒看出缺什麼資源（`game-ui-ux`） |
| **山門建設資訊層級** | 頂部僅一行純文字回饋；建造按鈕內塞滿成本與缺口長文字易超框；月俸與分舵總額硬編碼 | 新增 KPI 標題列（核心堂口 `X/6`、旬銀／月俸與欠薪警示、風水羈絆數）；建造卡改為緊湊雙列（上列名稱＋`★+N風水`膠囊，下列成本／`✓資源充足`/`✗缺...`＋固定寬度「建造」鈕）；改讀 `GetMonthlySalaryBase` 與 `GetDiplomacySummary` | 3 秒掌握建設與經濟態勢 |
| **宗門排程三欄排版** | 右欄工坊＋自創＋招募＋記事擠在同一 `VBoxContainer`，記事容易被壓縮 | 右欄改為上方 `ScrollContainer`（工坊／自創／招募）＋下方獨立高度 `宗門記事` 框；三欄採 `0.95 : 1.00 : 1.15` 比例並補上欠薪警告橫幅與「補發欠薪」鈕 | 消除裁切與留白失衡（`godot-ui-control`） |
| **弟子養成「該練誰」** | 左欄為純文字多行按鈕，破境／負傷／缺裝不明顯；中欄無捲動容器在低高度可能裁切 | 左欄改為優先度卡片：姓名／境界／戰力＋彩色狀態膠囊（`✦可破境`、`▲待破境丹`、`✚負傷`、`★可自創`、`◇缺裝備`、`潛質`）＋6px 修為進度條與頂部優先摘要；中欄加入 `ScrollContainer` 且將「境界突破」置於屬性卡上方；空槽隱藏無效的「卸下」列 | 3 秒看出該練誰 |
| **江湖地圖分舵資訊一致性** | `WorldFactionsView` 硬編碼設舵 `300 銀` 與 `+95銀/+8聲望/月`，與 S4 經濟規則脫節 | 新增 `CampaignEngine.GetBranchEstablishStatus`，動態顯示品級上限、遞增建舵成本、關係門檻與淨貢／維持費 Tooltip | 消除誤導數值（SSoT） |
| **戰前準備與破綻警告** | `_forecastLabel`／`_battleInsightLabel` 為兩行純文字；`PrepInspectorPanel` 警告藏在面板最底端且無捲動 | 新增 `BattlePrepBriefBar` 結構化雙欄摘要條（左側彩色勝率裁決膠囊＋戰力／均時／高危；右側陣型檢核＋威脅對策）；`PrepInspectorPanel` 加 `ScrollContainer`、將配招破綻警告置頂於選單上方、並獨立呈現 `開戰首攻目標` 條 | 3 秒看出陣型風險與對策 |
| **戰後結算敗因診斷** | 勝負共用相同外觀的扁平提示條；單行 `ClipText` 易截斷敵方最強招式；戰敗無直達養成入口 | `ResultBreakdownPanel` 升級為「敗因診斷」紅框主卡（顯示退場人數＋主因，並避免與下方建議重複），啟用 `WordSmart` 換行、補上 `護盾吸收` 統計、戰敗新增「前往弟子養成」按鈕並安全限縮彈窗尺寸 | 3 秒看出為什麼打輸 |
| **主題與焦點／無障礙** | `ThemeHelper` 缺 `focus`、`OptionButton`、`LineEdit`、`PopupMenu`、`Tooltip` 樣式；`CreateAccentButton` 預設 `FocusMode.None` | 補齊完整 `Theme` 元件樣式與高對比青色焦點框（與 hover 明確區分）、提高 `TextMuted` 對比度（`#A9B5C7`）、新增 `ApplyFullRect` 與 `CreateBadgePill`；主標題與三步開宗、奇遇／終局彈窗全面補齊延遲聚焦與文字自動換行 | 符合 `godot-ui-control` 與 `game-ui-ux` 規範 |

### 新增檔案與測試
- 新增客戶端元件：`TopCampaignBar.cs`、`SectWorkshopPanel.cs`、`DiscipleEquipmentPanel.cs`、`BattlePrepBriefBar.cs`。
- 新增 `Game.Core` API：`EconomyCraftingService.FindEquipmentItem`（支援已穿戴裝備強化／洗煉）、`AttemptAllReadyBreakthroughs`、`WorldDiplomacyService.GetBranchEstablishStatus`、`CampaignEngine.GetMonthlySalaryBase`。
- 新增 `tests/Game.Tests/EquipmentProgressionFeedbackTests.cs` 3 項 FluentAssertions 單元測試（已穿戴裝備直接強化與洗煉零飄移、一鍵破境尊重破境丹與重傷、分舵狀態與 `EstablishBranch` 一致性）。

### 驗證結果
- `dotnet test "D:\Game\JiaHu\JiaHu.sln" --nologo -v minimal`：**175 / 175 通過**（601 ms）。
- `dotnet build "D:\Game\JiaHu\client\Game.Client\Game.Client.csproj" --nologo -v minimal`：**0 警告 / 0 錯誤**。
- Godot 4.8 headless smoke（`--quit-after 150`）：**exit 0，0 `SCRIPT ERROR` / `ERROR:` / `WARNING:`**。
- Godot 4.8 Vulkan `--visual-qa`：**16 張 1920x1080 截圖 `err=Ok`**，`Multi-battle hygiene check PASSED (after B1: fx=0, labels=0; after B2: fx=0, labels=0)`，並已透過 `read_file` 實機檢視 `00_title_screen.png`、`02_opening_guided_start.png`、`02b_sect_mountain_built.png`、`03_sect_dashboard.png`、`03b_decade_summary_modal.png`、`04_disciple_cultivation.png`、`05_world_map.png`、`05b_qiyu_result_modal.png`、`06_campaign_battle_prep.png`、`08_result_breakdown.png`（含二次微調後的 `04` 與 `08` 複驗），確認無文字重疊、裁切或留白失衡。

---

## Round S7 詳細檢核（2026-12-27）

- **1. `SchemaVersion` 遷移管線（`save-systems`）**：
  - `src/Game.Core/CoreInfo.cs`：新增 `MinSupportedSchemaVersion = 1`，將 `SchemaVersion` 升至 `2`。
  - 新增 `src/Game.Core/Data/GameStateMigrationPipeline.cs`：實作可擴充的 `vN → vN+1` 逐步遷移管線（含連續性驗證、大小寫不敏感讀寫與正規化 `SchemaVersion` 避免重複鍵），提供 `v1→v2` 遷移步驟補齊 `SalaryArrears`、`MountainGrid`、`SelectedTalentIds`、`CustomActiveSkills`、`ForgedLegendaryIds`、`AffixIds`、`EnhanceLevel`、`SeenQiyuEventIds` 與弟子基礎屬性預設值，絕不覆寫既有有效數值。
  - 新增 `UnsupportedSchemaVersionException`（透過 `ToInvalidDataException()` 以 `InvalidDataException` 包裝拋出，100% 相容既有測試與未來版本拒絕判定）。
  - 升級 `src/Game.Core/Data/GameStateSerializer.cs`：支援尾逗號／註解／忽略未知未來欄位（`UnmappedMemberHandling.Skip`），提供 `DeserializeWithReport` 與 `TryDeserialize`，並保持 `Serialize` 純函式不變異輸入狀態。
- **2. 缺欄位防禦與跨目錄容錯（Content Evolution）**：
  - 強化 `src/Game.Core/Progression/GameStateModels.cs`：補齊弟子與招募候選者合理非零預設值，並為 `GameState` 與各子狀態新增 `Normalize`（防負數、防 `NaN`/`Infinity`、剔除陣列內 `null`、修復 `HallState.HeadDiscipleId` ↔ `DiscipleState.AssignedHallId` 雙向關聯）。
  - 為 `ConstructionCatalog`、`EquipmentExpansionCatalog`、`ProgressionCatalog`、`GameCatalog` 補上不拋例外的 `TryGet*` 查詢方法；`EquipmentScoringHelper`、`DiscipleProgressionService` 與 `MountainConstructionService` 改用 `TryGet*`，並在 `SyncHallsFromGrid` 支援舊版無 `MountainGrid` 存檔依既有堂口等級重建山門網格。
  - 新增 `src/Game.Core/Campaign/GameStateReconciler.cs` 並於 `CampaignEngine` 暴露 `ReconcileLoadedState`：載入時清理已移除建築／裝備／詞綴／特質／天賦，保留仍有效的詞綴與強化等級，並以資料驅動的 `MartialTier.Basic` 動態替補失效配招。
- **3. 原子寫入、輪替備份環與損壞降級**：
  - 升級 `src/Game.Core/Data/SaveFileStore.cs`：改用同目錄唯一暫存檔（`{path}.{guid}.tmp`）+ `Flush(flushToDisk: true)` + `File.Move(..., overwrite: true)` 原子替換，失敗時自動清理 `.tmp`；導入 3 層輪替備份（`.bak`、`.bak.1`、`.bak.2`），且寫入前驗證主存檔有效才輪替備份，絕不以毀檔覆寫健康備份。
  - 新增 `SaveLoadStatus`、`SaveLoadResult`、`LoadWithReport`、`TryLoadOrDegrade` 與 `SaveGameStateAtomic`；未來版本主存檔明確回傳 `FutureVersionRejected` 拒絕回退至舊備份，全部損壞時回傳 `AllCorrupted` 並支援安全降級。
  - 升級 `client/Game.Client/scripts/CampaignSaveManager.cs` 與 `client/Game.Client/scripts/Main.cs`：串接結構化載入報告與 `ReconcileLoadedState`，於 UI 明確提示「備份還原」、「舊版存檔遷移完成」、「未來版本拒絕」與「全檔損壞」。
- **4. FluentAssertions 單元測試（`fluentassertions`）**：
  - 新增 `tests/Game.Tests/SaveSystemRobustnessTests.cs`（15 個測試方法／19 個測試案例），涵蓋 `v1→v2` 遷移不歸零、缺 `SchemaVersion` 遷移警告、camelCase 去重複鍵、多步遷移順序與缺口檢核、無效與未來版本例外（`[Theory]` 5 例）、稀疏缺欄位與雙向堂主修復、舊檔無 `MountainGrid` 重建、未知建築／武學／詞綴／裝備優雅降級、3 層輪替備份與零 `.tmp` 殘留、主檔＋第一備份雙毀串接還原、主檔遺失備份還原、毀檔不覆寫健康備份、未來版本不回退舊備份、全毀降級與畸形 JSON `TryDeserialize` 處理。

### 驗證結果
- `dotnet test "D:\Game\JiaHu\JiaHu.sln" --nologo -v minimal`：**194 / 194 通過**（777 ms）。
- `dotnet build "D:\Game\JiaHu\client\Game.Client\Game.Client.csproj" --nologo -v minimal`：**0 警告 / 0 錯誤**。

---

## Round S8 詳細檢核（2026-12-27）

- **1. 拆分 `EconomyCraftingService.cs`（1,023 行 → 移除）並清除 `CrimsonAllianceFactionId` 硬編碼**：
  - 拆為 4 個專責內部 Service：`SectHallScheduleService.cs`（313 行）、`SectManagementService.cs`（300 行）、`EquipmentCraftingService.cs`（196 行）、`AlchemyAndManualService.cs`（223 行），由 `CampaignEngine` 保留原公開 API 作為相容 Facade。
  - 移除 `CampaignEngine.CrimsonAllianceFactionId` 常數，於 `CampaignSharedContext` 與 `CampaignEngine` 新增 `CrisisFactionId` 屬性直接讀取 `WorldCatalog.EndgameCrisis.FactionId`，並同步更新 `WorldDiplomacyService`、`CampaignTurnOrchestrator`、`WorldFactionsView` 與 3 份測試。
- **2. 拆分 `BattleSimulation.cs`（1,279 行 → 567 行）**：
  - 抽出 `BattleCommandService.cs`（126 行：掌門絕學執行與預覽、陣勢／定位／戰術中文文案）、`BattleEffectExecutor.cs`（481 行：`BattleSimContext`、`SkillAccumulator`、傷害／護盾／治療／DoT／內傷反噬／援護與破韌），並將被動觸發執行（`EvaluateRules` / `ExecuteRule`）併入既有 `RuleEvaluator.cs`（225 行），確定性亂數與 tick 順序維持 100% 不變。
- **3. 拆分 `BattleArenaController.cs`（1,507 行 → 573 行）**：
  - 抽出 `BattleCommanderHud.cs`（361 行：倍速／暫停／跳過／陣勢／氣勢／掌門絕學／減震／靜音與快捷鍵輸入）、`BattlePrepCoordinator.cs`（495 行：戰前布陣、沙盒與戰役切換、換位換人、援護與目標預覽、勝率推演）、`BattlePlaybackDriver.cs`（265 行：演武模擬推進、跳過結算、戰果回傳與 HUD 同步），遵循 Godot 4.8 C# `AddChild` 後 `Initialize` 與 `_ExitTree` 清理規範。
- **4. 同步 `AGENTS.md`**：
  - 更新第 2 節實測行數與已完成／階段二目標清單、第 3 節標註已消除的 5 項反模式、補充 `fluentassertions` NuGet 自動產生說明，並將第 8 節推進為階段二優先序。

### 驗證結果
- `dotnet test "D:\Game\JiaHu\JiaHu.sln" --nologo -v minimal`：**194 / 194 通過**（565 ms）。
- `dotnet build "D:\Game\JiaHu\client\Game.Client\Game.Client.csproj" --nologo -v minimal`：**0 警告 / 0 錯誤**。

---

## Round S9 詳細檢核（2026-12-27）

- **1. 拆分 `CampaignTurnOrchestrator.cs`（846 行 → 205 行）**：
  - 抽出 `CampaignCreationService.cs`（367 行：開局、淵源／天賦套用、弟子選秀池與客製開宗）、`CampaignBattleAndGuideService.cs`（247 行：委託／大劫戰鬥結算、7 步開宗指引與危機觸發），`CampaignTurnOrchestrator.cs` 專注旬／月推進；同步更新 `QiyuEventService.cs` 呼叫 `ctx.BattleGuide.CheckCrisisTrigger`。
- **2. 拆分 `DiscipleProgressionService.cs`（1,105 行 → 333 行）**：
  - 抽出 `DiscipleStatCalculator.cs`（178 行：有效屬性、境界突破預覽與經驗估算）、`DiscipleEquipmentService.cs`（240 行：裝備穿脫、評分、自動配裝與屬性差值摘要）、`DiscipleBuildAnalyzer.cs`（392 行：流派標籤分析、融會預覽與中文顯示輔助），完整保留 `DiscipleProgressionService` 公開 API 與巢狀 record。
- **3. `client/Game.Client/scripts/` 目錄歸位與拆分 `TitleAndCreationView.cs`（1,291 行 → 264 行）**：
  - 依功能劃分 `Battle/`（12 檔）、`Sect/`（5 檔）、`Disciple/`（2 檔）、`World/`（2 檔）、`Modals/`（3 檔）、`Title/`（6 檔），保留 `Main.cs`、`ThemeHelper.cs`、`CampaignSaveManager.cs`、`VisualQaRunner.cs` 於根層維持 `Main.tscn` 引用。
  - 將 `TitleAndCreationView.cs` 拆出 `CreationThemePalettes.cs`（69 行）、`TitleBackgroundCanvas.cs`（295 行）、`CreationOriginStepPanel.cs`（177 行）、`CreationTalentStepPanel.cs`（199 行）、`CreationDiscipleStepPanel.cs`（337 行），並移除原本硬編碼的 `ShortSkillName` 與 `GetOriginAccentColor(originId)`（改走 `CampaignEngine.GetSkillDisplayName` 與 `SectOriginDef` 屬性驅動）。
- **4. 補齊 `AGENTS.md` 第 9.4 節 Pre-Commit Gate**：
  - 補上第 1 項結尾程式碼圍欄，以及第 2 項硬編碼資料 ID 掃描、第 3 項測試與客戶端建置指令，並同步更新第 2、8 節實測行數與觀察名單。

### 驗證結果
- 所有新建檔案皆 **≤ 400 行**（最大為 `DiscipleBuildAnalyzer.cs` 392 行），新拆分檔案硬編碼 ID 掃描 **0 筆**。
- `dotnet test "D:\Game\JiaHu\JiaHu.sln" --nologo -v minimal`：**194 / 194 通過**（580 ms）。
- `dotnet build "D:\Game\JiaHu\client\Game.Client\Game.Client.csproj" --nologo -v minimal`：**0 警告 / 0 錯誤**。
