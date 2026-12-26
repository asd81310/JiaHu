# Slice 4：動態江湖、分舵自治與終局大劫 Spec

- **狀態**：Implemented
- **SchemaVersion**：`1`
- **所屬層級**：`Game.Core`（`Campaign`） / `data/` / `Game.Client`
- **前置依賴**：[03_sect_economy_loop.spec.md](03_sect_economy_loop.spec.md)

---

## 1. 目標與範圍
- 建立 **8 個鮮明 NPC 門派**（正道／邪道／魔道／中立／朝廷），支援贈禮交好與關係變化。
- 提供動態委託板（支援 **`親臨演武`** 與 **`一鍵戰報快算 AutoResolveMission`**，徹底消除後期重複操作坐牢感）。
- 實作 **分舵自治（`BranchState`）**：二流門派或擊破門派後可設立分舵，每月自動進貢銀兩與聲望。
- 實作 **終局大劫（`血煞浩劫`）**：達標後啟動 3 波遞增決戰倒數；擊破第 3 波即達成「武林盟主」勝利結局，倒數歸零未解則進入敗局。

## 2. 驗收測試
- `WorldLoop_AutoResolveBranchesAndEndgameCrisis_ShouldReachVictory`
