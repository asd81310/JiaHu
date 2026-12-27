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
- **已完成拆分（階段一＋階段二＋Round S8/S9 核心瘦身）**：
  - `CampaignEngine.cs`（原 2,944 行 → Facade，214 行）
  - `Main.cs`（原 2,130 行 → 684 行）
  - `BattleArenaController.cs`（原 1,507 行 → 573 行）
  - `TitleAndCreationView.cs`（原 1,291 行 → 264 行，已移至 `scripts/Title/` 並拆出 `TitleBackgroundCanvas`、`CreationOriginStepPanel`、`CreationTalentStepPanel`、`CreationDiscipleStepPanel`、`CreationThemePalettes`）
  - `BattleSimulation.cs`（原 1,279 行 → 567 行）
  - `DiscipleProgressionService.cs`（原 1,105 行 → 333 行，已拆出 `DiscipleStatCalculator`、`DiscipleEquipmentService`、`DiscipleBuildAnalyzer`）
  - `EconomyCraftingService.cs`（原 1,023 行 → 已移除，拆為 4 個 ≤ 315 行之專責 Service）
  - `CampaignTurnOrchestrator.cs`（原 846 行 → 205 行，已拆出 `CampaignCreationService`、`CampaignBattleAndGuideService`）
  - `client/Game.Client/scripts/` 已依功能劃分為 `Battle/`、`Sect/`、`Disciple/`、`World/`、`Modals/`、`Title/` 子目錄（`Main.cs`、`ThemeHelper.cs`、`CampaignSaveManager.cs`、`VisualQaRunner.cs` 留於根層以維持 `Main.tscn` 引用）。
- **既有微超標觀察名單（套用第 9.1 節棘輪規則，未來只減不增）**：
  - `client/Game.Client/scripts/Battle/UnitCardView.cs`（1,087 行）
  - `client/Game.Client/scripts/Disciple/DiscipleCultivationView.cs`（798 行）
  - `src/Game.Core/Battle/BattleInsightAnalyzer.cs`（707 行）
  - `client/Game.Client/scripts/Main.cs`（684 行）
  - `client/Game.Client/scripts/Battle/ResultBreakdownPanel.cs`（633 行）
  - `client/Game.Client/scripts/Sect/SectWorkshopPanel.cs`（630 行）
  - `client/Game.Client/scripts/Sect/SectDashboardView.cs`（618 行）
  - `src/Game.Core/Bridge/BattleAdapter.cs`（611 行）

> **重構原則**：拆分巨型檔案時，**保留原本公開 API 當 Facade**，確保現有測試與 UI 零痛切換；不要在同一個 commit 同時做大搬家與改玩法數值。

---

## 3. 禁止 Hardcode：資料驅動（Data-Driven）規範

所有會影響平衡、文案、掉落、技能行為或門派差異的規則，**一律從 `data/*.json` 讀取**，禁止在 C# 中用 `if (id == "...")` 或 `switch (factionId)` 寫死內容邏輯。

### 已消除的階段一反模式（保留作為防退步基準）
- ~~`BattleSimulation.cs`：`if (skill.Id == "act_rapid_sword" && target.IsGuardBroken)`~~ → 已改為 JSON 欄位 `bonusDamageWhenGuardBroken`。
- ~~`CampaignEngine.cs`：寫死 8 個門派秘籍池~~ → 已移至 `data/slice02_04_world.json` 的 `factions[].signatureManualIds`。
- ~~`CampaignEngine.cs`：寫死 `"trt_artisan"`、`"trt_healer"` 堂主效果~~ → 已移至 `data/slice01_progression.json` 的 `traits[].progressionMod`。
- ~~`CampaignEngine.cs`：寫死 `"act_basic_sword"` / `"int_basic_breath"` 等入門武學 ID~~ → 已改為 `MartialTier.Basic` + 職業／槽位動態篩選。
- ~~`CampaignEngine.cs`：`CrimsonAllianceFactionId` 常數硬編碼~~ → 已移除，統一讀取 `worldCatalog.EndgameCrisis.FactionId`（透過 `CampaignSharedContext.CrisisFactionId` / `CampaignEngine.CrisisFactionId`）。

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
- 撰寫或修改 `tests/` 測試時：一律遵循 `fluentassertions` 技能規範（註：`.agents/skills/fluentassertions/SKILL.md` 由 `FluentAssertions` NuGet 套件建置時自動產生，並由該目錄 `.gitignore` 排除於版本控制外）。
- 紅線：每輪優化前先讀 `OPTIMIZATION_LOG.md`，改完必須通過 `dotnet test` 與 Godot C# 建置才可宣告完成。

---

## 8. 重構優先序（已完成紀錄）

> **階段一、Round S8 核心瘦身與階段二（Round S9）已全部完成**：
> - `DeterministicSeed` 子流隔離、5 項 Hardcode 清除、`main` 主幹對齊。
> - `CampaignEngine` / `Main` / `EconomyCraftingService` / `BattleSimulation` / `BattleArenaController` / `CampaignTurnOrchestrator` / `DiscipleProgressionService` / `TitleAndCreationView` 全部拆解完畢，且每個新檔皆 ≤ 400 行。
> - `client/Game.Client/scripts/` 已完成 `Battle/`、`Sect/`、`Disciple/`、`World/`、`Modals/`、`Title/` 目錄歸位。
> - 後續新增功能與 UI 調整，請依第 9.1 節棘輪規則漸進瘦身觀察名單檔案（優先 `UnitCardView.cs` 與 `DiscipleCultivationView.cs`）。


## 9.架構防跑偏硬性護欄（Architectural Guardrails）

任何功能實作、重構或 `/goal` 迭代皆須嚴格遵守以下紅線；違反任一條即視為本輪未通過，禁止 commit。

### 1. 單檔體積與「防巨型類別轉移」規則
- **硬性上限**：一般業務檔案目標 **≤ 400 行**，絕對上限 **600 行**（純資料模型 `Models/` 與測試檔例外）。
- **動手前檢查（Pre-Edit Gate）**：在既有檔案新增功能前，先檢查該檔目前行數。若修改後會超過 **550 行**，**必須先拆分職責**（抽離 Service / Helper / Sub-View），再實作新功能；禁止「先塞進去、之後再重構」。
- **禁止巨型類別轉移**：重構超標檔案時，禁止將 600 行以上程式碼整坨搬進另一個新檔。**任何新建檔案建立當下必須 ≤ 400 行**。
- **既有超標檔棘輪規則（Ratchet Rule）**：若必須修改目前仍超過 600 行的舊檔，本次修改後的總行數**只准減少、不准淨增加**（每新增一段邏輯，必須同步抽離至少同等行數的舊職責）。

### 2. 零硬編碼（Zero Hardcode）與資料驅動規則
- **禁止寫死資料 ID**：在 `src/Game.Core/` 與 `client/Game.Client/`（`tests/` 與 `GameStateMigrationPipeline.cs` 舊版相容遷移除外）**嚴禁**出現特定資料 ID 字串常數或分支判斷（例如 `"act_*"`、`"pas_*"`、`"fac_*"`、`"bld_*"`、`"trait_*"`、`"item_*"`、`"qiyu_*"`、`CrimsonAllianceFactionId` 等）。
- **行為一律走規則與標籤**：特殊武學效果、門派特性、大劫勢力、建築加成必須定義在 `data/*.json` 的欄位、`CombatTag` 或通用效果結構中，由引擎依欄位驅動，禁止寫 `if (skill.Id == ...)` 或 `if (faction.Id == ...)`。
- **平衡常數集中化**：禁止在邏輯函式內散落魔法數字（Magic Numbers）；戰鬥係數、經濟倍率、成本曲線必須讀取 JSON Catalog 或集中於對應的 `*Formulas.cs` / `*BalanceHelper.cs`。

### 3. 三層邊界與薄 UI 原則
- **`Game.Core` 純淨度**：嚴禁引用 `Godot` 命名空間；禁止在核心模擬類別內混入大量 UI 排版與長段顯示文案（顯示格式化需抽至獨立 Presenter / Formatter）。
- **薄 UI（Single Source of Truth）**：`client/Game.Client/` 禁止自行計算傷害、成長、強化費用、旬收益或流派評分，一律呼叫 `Game.Core` 提供的 Preview / Query API。
- **目錄歸位**：新增檔案必須放入對應功能子目錄（如 `Battle/`、`Sect/`、`Disciple/`、`World/`、`Modals/`），禁止再將新腳本直接平放於 `client/Game.Client/scripts/` 根層。

### 4. 每次 Commit 前必跑的機械式自檢（Pre-Commit Gate）
完成修改後、執行 `git commit` 前，必須在終端機執行以下三項檢查並全數通過：
1. **超標檔案檢查**（確認本次異動的新檔 ≤ 400 行，且沒有任何非 Model/Test 檔案因本次修改突破 600 行）：
   ```powershell
   git diff --name-only -- "*.cs" | ForEach-Object { if (Test-Path $_) { $c = (Get-Content $_).Count; Write-Output "$c`t$_" } }
   ```
2. **硬編碼資料 ID 掃描**（確認新增或修改的業務程式碼未出現寫死 ID；`tests/`、`*Models.cs` 與 `GameStateMigrationPipeline.cs` 除外）：
   ```powershell
   git diff --name-only -- "src/Game.Core/*.cs" "client/Game.Client/scripts/*.cs" |
     Where-Object { $_ -notmatch 'Models\.cs$|GameStateMigrationPipeline\.cs$' -and (Test-Path $_) } |
     ForEach-Object { Select-String -Path $_ -Pattern '"(act_|int_|pas_|fac_|bld_|trt_|tal_|ori_|eq_|qiyu_)' }
   ```
3. **自動化驗證全綠**（`dotnet test` 100% 通過、`Game.Client.csproj` 0 警告 / 0 錯誤）：
   ```powershell
   dotnet test "D:\Game\JiaHu\JiaHu.sln" --nologo -v minimal; if ($LASTEXITCODE -eq 0) { dotnet build "D:\Game\JiaHu\client\Game.Client\Game.Client.csproj" --nologo -v minimal }
   ```

