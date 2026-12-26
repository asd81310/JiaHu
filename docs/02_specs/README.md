# SDD 正式規格目錄（`docs/02_specs/`）

本專案採用**分層 SDD（Spec-Driven Development）**：
- **結構與契約重度 Spec**：資料 Schema、模組邊界、狀態機、存檔相容性、不變量（Invariants）必須在開發前確認。
- **平衡數值與手感輕量處理**：數值一律外置於 `data/` JSON，經試玩與無頭模擬調整，不寫死在程式碼與 Spec 內。
- **樂趣未知的機制先走 Spike**：先在 `docs/01_spikes/` 做實驗驗證好玩，再固化成正式 Spec。

## 建議規格檔模板

```markdown
# <系統名稱> Spec

- **狀態**：Draft / Approved / Implemented
- **所屬層級**：Game.Core / Game.Client / data

## 1. 目標與範圍（Goals / Non-Goals）
## 2. 資料契約（Data Schema）
## 3. 狀態機與核心流程（附 Mermaid 圖）
## 4. 不變量與邊界條件（Invariants & Edge Cases）
## 5. 驗收測試案例（對應 tests/Game.Tests）
```
