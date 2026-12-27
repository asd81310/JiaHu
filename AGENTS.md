# AGENTS.md — JiaHu（江湖錄）開發守則與架構規範

本文件是所有 AI Agent 與開發者修改 `D:\Game\JiaHu` 時**必須遵守**的工程規範。目標是防止檔案繼續膨脹、杜絕不該有的 Hardcode、保持確定性模擬與資料驅動架構乾淨俐落。

---

## 1. 專案結構與硬性邊界

- **三層架構**（`.NET 10` / `Godot 4.8 C# Mono`）：
  - `src/Game.Core/`：純邏輯核心（**嚴禁任何 Godot 依賴**，`ArchitectureSmokeTests` 會強制檢查）。
  - `tests/Game.Tests/`：xUnit + FluentAssertions 單元測試與平衡長局模擬（Soak Tests）。
  - `client/Game.Client/`：Godot 4.8 表現層（UI、動畫、VFX、輸入、存讀檔 I/O）。
  - `data/`：所有遊戲內容與數值定義（JSON 單一真相來源）。
- **絕對禁區**：
  - 永遠不要讀取、修改或提交 `D:\Game\JiaHu\JianghuChronicles\` 內的任何檔案。
  - Windows PowerShell 5.1 環境下禁止使用 `&&` 或 `||`；一律用 `;` 並檢查 `$LASTEXITCODE`。
  - 所有 `.bat` 啟動腳本必須維持 **純 ASCII + Windows CRLF (`\r\n`)**，避免 Big5/CP950 解析失敗。
  - 視覺表現維持輕量程序化繪圖，未經使用者明確要求不引入重型外部美術資源。

---

## 2. 檔案大小上限與單一職責（SRP）原則

- **目標長度**：單一 `.cs` 檔案 **≤ 400 行**。
- **拆分門檻**：超過 **600 行** 禁止再塞入新子系統，必須先抽出獨立 Service / Controller / Modal / Partial。
- **禁止繼續膨脹的現有巨型檔案**（未來修改只能**往外抽離**，不要再堆新功能進去）：
  - `src/Game.Core/Campaign/CampaignEngine.cs`（2,944 行）→ 目標拆為 Facade +：
    - `MountainConstructionService`（開墾、建造、升級、拆除、風水羈絆）
    - `EconomyCraftingService`（堂口產出、打造、強化、洗煉、傳世鍛造、煉丹、殘卷研讀、自創絕學）
    - `WorldDiplomacyService`（勢力關係、贈禮、換藝、分舵、活世界月結演進）
    - `QiyuEventService`（奇遇條件檢核、探訪限制、結果套用）
    - `CampaignTurnOrchestrator`（旬／月結算流程、開宗指引、大劫觸發）
  - `client/Game.Client/scripts/Main.cs`（2,130 行）→ 目標抽離：
    - `BattleArenaController`（戰鬥迴圈、HUD、VFX、指令列）
    - `CampaignSaveManager`（存讀檔與自動存檔）
    - `VisualQaRunner`（`--visual-qa` 截圖流程）
  - `client/Game.Client/scripts/TitleAndCreationView.cs`（1,281 行）→ 依三步開宗儀軌拆分背景繪製與各步驟面板。
  - `src/Game.Core/Battle/BattleSimulation.cs`（1,253 行）→ 技能效果執行、陣勢／掌門技、狀態結算可依職責抽出 helper。
  - `client/Game.Client/scripts/SectDashboardView.cs`（1,130 行）→ 依堂口、排程、工坊、自創、招募區塊拆分子面板。
  - `src/Game.Core/Progression/DiscipleProgressionService.cs`（1,097 行）→ 屬性計算、裝備詞條、武學熟練預覽分離。

> **重構原則**：拆分巨型檔案時，**保留原本公開 API 當 Facade**，確保現有測試與 UI 零痛切換；不要在同一個 commit 同時做大搬家與改玩法數值。

---

## 3. 禁止 Hardcode：資料驅動（Data-Driven）規範

所有會影響平衡、文案、掉落、技能行為或門派差異的規則，**一律從 `data/*.json` 讀取**，禁止在 C# 中用 `if (id == "...")` 或 `switch (factionId)` 寫死內容邏輯。

### 目前已知、應優先消除的反模式
- `BattleSimulation.cs`：`if (skill.Id == "act_rapid_sword" && target.IsGuardBroken)`
  - **正確做法**：改寫為 JSON 技能特效欄位（例如條件式增傷 `bonusDamageWhenGuardBroken` 或 `EffectDef` 條件規則）。
- `CampaignEngine.cs`：`ExchangeManualWithFaction` 中寫死 `"fac_tang_clan" => [...]` 等 8 個門派秘籍池。
  - **正確做法**：移至 `data/slice02_04_world.json` 的 `factions[].signatureManualIds`。
- `CampaignEngine.cs`：寫死 `"trt_artisan"`、`"trt_healer"` 判斷堂主額外效果。
  - **正確做法**：在 `data/slice01_progression.json` 的 `traits[].progressionMod` 加上對應屬性旗標／數值。
- `CampaignEngine.cs`：寫死 `"act_basic_sword"` / `"int_basic_breath"` 等入門武學 ID。
  - **正確做法**：從 `GameCatalog` 以 `MartialTier.Basic` + `Role`／`Slot` 動態篩選，僅在資料驗證階段確保每類至少有一本入門武學。
- `CampaignEngine.cs`：`ResolveCrisisWaveBattle` 內硬編 `"fac_crimson_alliance"`。
  - **正確做法**：使用已定義的常數或從 `worldCatalog.EndgameCrisis.FactionId` 讀取。

### JSON Schema 演進規則
- 新增欄位一律提供**安全預設值**，確保舊存檔與既有測試 JSON 可向下相容反序列化。
- 禁止未同步更新 `CatalogLoader` 驗證邏輯就新增跨檔參照 ID（技能／特質／裝備／勢力／建築）。

---

## 4. 單一真相來源（Single Source of Truth）

- **預覽與結算共用同一份公式**：
  - 凡是 UI 顯示的「預計收益、預計經驗、突破增量、建造花費、裝備差值、風水預覽、戰前勝率推演」，**必須呼叫 `Game.Core` 中與實際執行共用公式的 Helper**，禁止在 Godot UI 腳本重寫一次算式。
- **薄 UI 原則**：
  - `client/Game.Client/scripts/` 只負責渲染狀態、處理輸入、播放動畫與呼叫 Service／Facade，不持有遊戲規則或經濟扣款邏輯。
- **狀態一致性**：
  - 變更關聯狀態（如拆除堂口、撤換／指派堂主、死亡、換裝）必須同步更新雙向欄位（如 `HallState.HeadDiscipleId` ↔ `DiscipleState.AssignedHallId`）。

---

## 5. 確定性亂數（Deterministic RNG）與子流隔離

- **同一個種子必須永遠重現相同結果**（戰鬥模擬、委託刷新、招募刷新、奇遇觸發、掉落）。
- **重要警告**：.NET 的 `HashCode.Combine(...)` **在每個程序啟動時會隨機化（randomized per process）**，**不可**直接拿來當跨次執行的確定性存檔／模擬種子。
- **正確做法**：在 `src/Game.Core/` 建立純確定性雜湊工具（例如 `DeterministicSeed.Derive(int baseSeed, string streamKey, int year, int month, int decade)`，使用固定常數的 FNV-1a 或 SplitMix64），並為不同系統拆開獨立子流：
  - `missions`（委託刷新）
  - `recruits`（招募刷新）
  - `qiyu`（自然奇遇／江湖探訪）
  - `living_world`（每月勢力動態）
  - `craft`／`reforge`（鍛造與洗詞條）
  - `battle_loot`（戰利品與傷亡）
- 新增或改動某個系統的抽樣次數時，不得影響其他系統的 RNG 序列。

---

## 6. Godot 4.8 C# 客戶端慣例

- **生命週期順序**：動態建立 `Control` 時，**一律先 `parent.AddChild(control)` 再呼叫 `control.Initialize(...)`**，確保 `_Ready()` 已初始化子節點。
- **資源與事件清理**：訂閱全域或視窗事件（如 `GetViewport().SizeChanged`）必須在 `_ExitTree()` 解除訂閱。
- **浮動文字與特效**：不要把需要自由定位的浮動標籤直接塞進 `PanelContainer` / `VBoxContainer` 內，避免佈局覆寫位置；使用 `TopLevel = true` 或獨立 overlay FX 圖層。
- **防呆與零測試殘留**：
  - 正式戰役介面禁止殘留「免費加經驗、模擬受傷、一鍵開大劫」等開發除錯按鈕。
  - 所有花費資源或具前置條件的按鈕，必須同步顯示缺口／原因並正確設定 `Disabled`。
- **中文語系**：所有玩家可見 UI、提示、戰報與日誌一律使用繁體中文（勿洩漏英文枚舉名如 `Weapon`/`Armor`/`Rare`）。

---

## 7. 驗證門檻與提交紀律

每次完成修改後，依序執行：

1. **單元測試與平衡長局測試**：
   ```powershell
   dotnet test "D:\Game\JiaHu\JiaHu.sln" --nologo -v minimal
   ```
   必須 **100% 通過**（新增核心規則／修 Bug 必補對應測試）。
2. **客戶端編譯檢查**（必須先於 `Play_JiaHu.bat`，避免編譯失敗導致 `.bat` 卡在 `pause`）：
   ```powershell
   dotnet build "D:\Game\JiaHu\client\Game.Client\Game.Client.csproj" --nologo -v minimal
   ```
   必須 **0 警告 / 0 錯誤**。
3. **實機視覺 QA（涉及 UI／演出變更時必跑）**：
   ```powershell
   cmd /c "D:\Game\JiaHu\Play_JiaHu.bat" -- --visual-qa="<qa_output_dir>"
   ```
   實際用 `read_file` 檢查相關截圖，確認無文字重疊、裁切、破版或狀態顯示錯誤。
4. **Commit 規範**：
   - 使用清楚的 Conventional Commit 前綴（`feat:`、`fix:`、`refactor:`、`polish:`、`docs:`、`test:`）。
   - 保持每次 commit 單一主題、工作樹乾淨。

---

## Skill 使用規範
- 調整武學、境界、經濟、流派數值與任務循環時：先讀取 `rpg` 與 `sakurai` 技能。
- 強化戰鬥演出、打擊感、破韌回饋、節奏與視覺提示時：先讀取 `game-feel`、`sakurai` 與 `godot-csharp` 技能。
- 優化門派／弟子／江湖介面排版、操作流程與 Godot Theme 時：先讀取 `game-ui-ux` 與 `godot-ui-control` 技能。
- 修改 `GameState` 欄位、存讀檔或版本升級時：必須先讀取 `save-systems` 技能並確保舊存檔可遷移。
- 撰寫或修改 `tests/` 測試時：一律遵循 `fluentassertions` 技能規範。
- 紅線：每輪優化前先讀 `OPTIMIZATION_LOG.md`，改完必須通過 `dotnet test` 與 Godot C# 建置才可宣告完成。

---

## 8. 近期重構優先序（階段一清單）

1. **確定性種子子流**：新增純確定性 `DeterministicSeed` helper，拆開 `AdvanceDecade` 內的委託／招募／奇遇／活世界 RNG 子流。
2. **消除核心 Hardcode**：把 `act_rapid_sword` 破韌增傷抽回 JSON 技能特效規則；把門派招牌秘籍池與堂主特質加旗標移入 JSON。
3. **拆分 `CampaignEngine.cs`**：抽出 `MountainConstructionService`、`EconomyCraftingService`、`WorldDiplomacyService`、`QiyuEventService`、`CampaignTurnOrchestrator`，保留 `CampaignEngine` 為相容 Facade。
4. **拆分 `Main.cs`**：抽出 `BattleArenaController`、`CampaignSaveManager`、`VisualQaRunner`。
