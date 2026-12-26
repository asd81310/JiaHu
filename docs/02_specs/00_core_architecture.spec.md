# Slice 0：核心機制總架構與資料契約 Spec

- **狀態**：Draft for Review
- **SchemaVersion**：`1`
- **所屬層級**：`Game.Core`（純 C#，零 Godot 依賴）/ `data/` / `Game.Client`（表現層）
- **適用範圍**：Slice 1 ～ Slice 4 全專案開發藍圖

---

## 1. 核心設計憲法（已拍板決策與 Non-Goals）

### 1.1 四項已確認的核心設計決策

| 面向 | 定案方案 | 設計意義與限制 |
| :--- | :--- | :--- |
| **時間推進節奏** | **旬／月排程制** | 每旬執行「指派修煉與堂口事務 → 執行 1 次核心行動／出擊 → 旬末自動結算」；`3 旬 = 1 月`、`12 月 = 1 年`，下旬額外結算月度開銷與江湖推進。 |
| **弟子差異化來源** | **精簡基礎屬性 ＋ 2～3 個質變先天特質詞條 ＋ 武學熟練度** | 避免千人一面的水桶五維；特質（Trait）必須能改寫戰鬥或堂口規則，而不只是靜態加攻加血。 |
| **武學習得與養成** | **藏經閣收錄秘籍 → 熟練度 1～5 層（3 層小成 / 5 層圓滿）** | 弟子修習或實戰累積熟練度，3 層／5 層解鎖進階詞條；滿層（5 層）方可參與融會自創。 |
| **戰敗與受傷懲罰** | **重傷掛彩制** | 敗陣或瀕死進入 `1～3 旬` 輕／重傷，需入醫館療傷或輪換二隊；僅明確標記「生死戰」的關卡才可能陣亡。 |

### 1.2 明確不做清單（Non-Goals）

- ❌ 不做即時動作手操（無手動閃避、走位微操競賽）。
- ❌ 不做 50 種分散建築（收斂為 6 大核心堂口）。
- ❌ 不為每本武學、心法、特質、事件硬編碼獨立類別（一律走純資料驅動規則管線）。
- ❌ 不讓外門弟子佔用微操管理精力（外門抽象成數值人力）。
- ❌ 不在核心 Spec 與程式碼內寫死平衡數值（數值一律外置於 `data/` JSON）。

---

## 2. 分層工程架構與依賴方向

專案嚴格維持**單向依賴**與 **`Command → State → DomainEvent`** 資料流，確保模擬層可在沒有 Godot 的環境下完整執行、存檔與自動化測試。

```mermaid
flowchart TB
    Client["Game.Client (Godot 4.8 UI / 演出 / 輸入)"]
    App["Game.Core.Application (Command 處理 / Campaign 流程協調)"]
    Domain["Game.Core.Domain (五大子系統純規則 / 戰鬥模擬 / 狀態模型)"]
    Data["Game.Core.Data (JSON CatalogLoader / Schema 校驗)"]
    Tests["Game.Tests (xUnit 不變量 / 存檔往返 / 無頭模擬)"]

    Client -->|"送出 Command"| App
    App -->|"讀取/套用狀態"| Domain
    Domain -.->|"回傳 DomainEvent"| Client
    Data -->|"提供唯讀 Def"| Domain
    Data -->|"提供唯讀 Def"| App
    Tests -->|"直接驗證"| Domain
    Tests -->|"驗證"| App
    Tests -->|"校驗"| Data
```

### 鐵律約束
1. `Game.Core` 禁止引用任何 `Godot*` 組件（已由 `ArchitectureSmokeTests` 強制把關）。
2. `Game.Client` **禁止直接修改 `GameState` 欄位**，所有狀態變更必須經由 `Command` 進入 `Game.Core.Application`。
3. 戰鬥模擬引擎保留 `BattleSimulation` 純粹性：它只認識編譯後的 `BattleRequest`（數值與規則），**不直接持有 `GameState` 或 `DiscipleState` 參考**。

---

## 3. 五大核心子系統邊界與契約

### 3.1 `CampaignClock`（旬／月排程引擎）

每旬（`TenDay`）嚴格遵循四階段單向狀態機，避免即時日曆帶來的競態與中後期操作疲勞：

```mermaid
stateDiagram-v2
    [*] --> AssignPhase
    AssignPhase --> ActionPhase: "確認本旬指派"
    ActionPhase --> BattlePhase: "選擇出擊/委託"
    ActionPhase --> ResolvePhase: "選擇非戰鬥行動"
    BattlePhase --> ResolvePhase: "回傳 BattleOutcome"
    ResolvePhase --> AssignPhase: "旬數+1 (下旬附帶月結)"
    ResolvePhase --> GameOver: "門派覆滅或終局大劫結算"
```

- **時間結構**：`Year >= 1`、`Month ∈ [1..12]`、`Decade ∈ {1(上旬), 2(中旬), 3(下旬)}`。
- **旬末結算（`ResolvePhase`）**：結算堂口產出、弟子修煉熟練度、傷勢恢復、醫館療傷；若為下旬（`Decade == 3`），額外執行月度俸祿開銷、NPC 門派推演與委託池刷新。

### 3.2 `DiscipleSystem`（弟子養成系統）

- **定位**：掌管核心弟子的屬性、先天特質、境界突破、傷勢狀態與武學 1～5 層熟練度。
- **關鍵契約 `DiscipleState`**：
  - 身份與狀態：`Id`、`Name`、`Title`、`RealmId`（境界）、`RealmExp`、`InjuryStatus`（`Healthy` / `LightInjury` / `SevereInjury` / `Dead`）、`InjuryDecadesLeft`。
  - 精簡基礎屬性：`MaxHp`、`Atk`、`Def`、`Speed`、`MaxGuard`、`MaxQi`。
  - 先天特質：`TraitIds`（每位核心弟子固定 `2～3` 個）。**特質定義 `TraitDef` 直接複用 `PassiveRuleDef`（戰鬥規則）或 `HallModifierDef`（堂口加成）**，不另造第二套規則引擎。
  - 武學修習紀錄：`LearnedSkills`（`SkillId → { Level: 1..5, Exp: int }`），其中：
    - `1～2 層`：入門，基礎威力運作。
    - `3 層（小成）`：解鎖 `Tier3Effect`（進階詞條／數值質變）。
    - `5 層（圓滿）`：解鎖 `Tier5Effect`，並標記為可用於「融會自創（`CustomSkillFusion`）」的母本。
  - 裝備槽：`WeaponItemId`、`ArmorItemId`（詞條同樣複用統一規則管線）。
  - 現行配置：`AssignedHallId`（本旬指派堂口或空值代表閉關／療傷）與 `Loadout`（`ActiveSkillId`、`InternalArtId`、`PassiveRuleId`、`Role`）。

### 3.3 `SectSystem`（門派堂口與經濟系統）

- **精簡資源模型 `SectResources`**（避免數十種無意義雜項素材）：
  - `Silver`（銀兩：招募、俸祿、拍賣、建置）
  - `Ore`（礦材：鍛造與護甲）
  - `Herb`（藥材：煉丹與醫館療傷）
  - `ManualScroll`（殘卷：藏經閣研習、解鎖／自創武學）
  - `Reputation`（聲望：決定三流 → 二流 → 一流 → 盟主躍遷）
  - `OuterDisciples`（外門人力：抽象為整數，供應堂口基礎運作效率，不佔微操）
- **六大核心堂口**（取代分散的 50 種小建築，每堂口可指派 1 名核心弟子擔任「堂主」帶來質變）：
  1. `MainHall`（議事殿）：決定門派上限、核心弟子編制、外交與分舵容量。
  2. `TrainingHall`（演武場）：提升本旬修煉獲得的境界經驗與武學熟練度。
  3. `LibraryHall`（藏經閣）：收錄秘籍、開放高階武學研習與滿層融會自創。
  4. `WorkshopHall`（工坊丹房）：消耗礦材／藥材鍛造裝備與煉製突破／療傷丹藥。
  5. `CommerceHall`（外務商號）：穩定產出銀兩與調度物資，減少月度開銷壓力。
  6. `InfirmaryHall`（醫館）：縮短輕／重傷恢復旬數，消耗藥材可加速康復。

### 3.4 `BattleBridge`（戰鬥與養成雙向橋接層）

透過 `BattleAdapter` 把 `DiscipleSystem` 與 Spike 01 的 `BattleSimulation` 乾淨解耦：

1. **進戰編譯（`CompileRequest`）**：
   - 輸入：`GameState` ＋ 出戰陣容槽位 ＋ 目標關卡／委託 `EncounterDef` ＋ 隨機種子。
   - 處理：讀取弟子真實屬性 ＋ 裝備詞條 ＋ 先天特質（戰鬥向）＋ 武學層數（`1..5` 層加成與 3/5 層解鎖規則）。
   - 輸出：純粹的 `BattleSetup`（完全相容 Spike 01 戰鬥引擎）。
2. **戰後結算（`ApplyOutcome`）**：
   - 輸入：`BattleResult` ＋ 關卡 `EncounterDef`（含是否為生死戰 `IsLethal`）。
   - 產出並寫回 `GameState`：
     - **實戰感悟**：依 `SkillReports` 實際觸發與貢獻，發放對應武學的熟練度經驗。
     - **傷勢檢定**：退場弟子 → 重傷（`2～3 旬`）；殘血（`< 25%`）→ 輕傷（`1 旬`）；若 `IsLethal == true` 且戰敗退場 → 檢定陣亡。
     - **戰利品與聲望**：寫入銀兩、材料、秘籍殘卷與門派聲望。

### 3.5 `WorldSystem`（動態江湖與三階段躍遷）

- **NPC 門派（`FactionState`）**：控制在 `8～12` 個鮮明門派，各自具備固定武學流派、立場傾向、強弱等級、好感度與宿敵標記。
- **動態委託與事件（`MissionOffer`）**：每旬／每月刷新可接取的歷練、護商、踢館、擂台與奇遇，支援 `IsLethal` 標記。
- **三階段宏觀躍遷支援**：
  - `BranchState`（分舵自治，Slice 4 啟用）：一流門派後可將勢力託管給分舵，按月自動進貢與守衛，日常戰事可一鍵戰報結算。
  - `EndgameCrisisState`（武林大劫，Slice 4 啟用）：達到頂尖聲望後啟動倒數危機，驅動終局決戰與破關結局。

---

## 4. 統一存檔根模型（`GameState` Save Schema v1）

**嚴格分離原則**：
- **靜態規則（Config）**：放在 `data/*.json`（技能、特質、堂口等級表、關卡定義），**絕不重複寫進存檔**。
- **動態狀態（Runtime）**：全部收斂在單一可序列化的 `GameState` 根物件，一律使用字串 `Id` 引用 Config 定義。

```json
{
  "schemaVersion": 1,
  "campaignSeed": 20261226,
  "clock": {
    "year": 1,
    "month": 1,
    "decade": 1,
    "phase": "AssignPhase"
  },
  "sect": {
    "name": "無名小派",
    "tier": "Unranked",
    "resources": {
      "silver": 500,
      "ore": 20,
      "herb": 20,
      "manualScroll": 2,
      "reputation": 0,
      "outerDisciples": 5
    },
    "halls": {
      "MainHall": { "level": 1, "headDiscipleId": null },
      "TrainingHall": { "level": 1, "headDiscipleId": null },
      "LibraryHall": { "level": 1, "headDiscipleId": null },
      "WorkshopHall": { "level": 1, "headDiscipleId": null },
      "CommerceHall": { "level": 1, "headDiscipleId": null },
      "InfirmaryHall": { "level": 1, "headDiscipleId": null }
    },
    "unlockedManualIds": ["act_blood_blade", "int_taiji_sutra", "pas_guard_counter"],
    "inventoryItems": []
  },
  "disciples": [],
  "world": {
    "factions": [],
    "missionOffers": [],
    "branches": [],
    "crisis": null
  }
}
```

### 存檔升級策略（Migration Policy）
- 每次讀取存檔時必須檢查 `schemaVersion`；若為舊版，透過 `ISaveMigrator` 鏈（`v1 → v2 → ...`）逐版轉換，並保留原始舊檔備份。
- 目標是徹底避免《江湖錄》改版就壞存檔的痛點。

---

## 5. 全域工程不變量（Global Invariants）

以下 5 條不變量必須由 `tests/Game.Tests` 自動化守護，任何切片合入前皆須全數通過：

1. **純邏輯隔離**：`Game.Core` 不得引用任何 `Godot*` 組件。
2. **確定性重播**：相同的 `GameState`／`BattleSetup` ＋ 相同的 `Seed` 必須產出完全相同的模擬結果。
3. **存檔往返等價**：任何合法 `GameState` 經 `System.Text.Json` 序列化再反序列化後，語意與所有數值／集合必須完全等價。
4. **記帳守恆**：
   - 資源扣除不得產生 `NaN` 或非預期負數。
   - 戰鬥內 `sum(SkillReports.TotalDamage)` 必須與 `sum(UnitReports.DamageTaken)` 在誤差範圍內相等。
5. **引用完整性**：`GameState` 內的所有 `SkillId`、`TraitId`、`ItemId`、`HallId`、`FactionId` 必須可在 `GameCatalog` 或狀態集合中找到對應項目。

---

## 6. 垂直切片交付路線圖（Slice 1 ～ Slice 4）

| 切片 | Spec 檔案 | 依賴 | 交付後的可玩驗收目標 |
| :--- | :--- | :--- | :--- |
| **Slice 0** | `00_core_architecture.spec.md` | Spike 01 | **本文件**：鎖定 5 大子系統契約、`GameState` Schema v1 與不變量 |
| **Slice 1** | `01_disciple_progression.spec.md` | Slice 0 | 精簡屬性＋特質詞條＋武學 1～5 層熟練度＋境界突破＋裝備模型（含驗證測試） |
| **Slice 2** | `02_battle_campaign_bridge.spec.md` | Slice 1 | 正式弟子上陣演武、戰後自動獲得熟練度／掉落／輕重傷判定 |
| **Slice 3** | `03_sect_economy_loop.spec.md` | Slice 2 | 旬／月排程、6 大堂口建造升級與堂主指派、藏經閣研習、醫館療傷、招募（2～3 小時完整開荒閉環） |
| **Slice 4** | `04_world_factions_endgame.spec.md` | Slice 3 | 8～12 特色門派、武林大會、分舵自治與一鍵結算、終局武林大劫 |
