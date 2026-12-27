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
