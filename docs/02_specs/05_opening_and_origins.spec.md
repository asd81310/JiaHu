# Slice 5：開場主選單與開宗立派出身 Spec

- **狀態**：Implemented
- **所屬層級**：`Game.Core` / `data/` / `Game.Client`

## 1. 目標
- 在不依賴重型美術資源的前提下，使用程式化水墨山影繪製開場標題畫面，提供 **`開宗立派（新遊戲）`**、**`繼續江湖（讀取存檔）`** 與 **`自由演武沙盒`**。
- 新增 3 種開局立派出身（`名門遺脈` / `血煞立宗` / `隱世劍閣`），各自影響初始資源、堂口等級、裝備、秘籍與正邪門派關係。

## 2. 驗收測試
- `CreateCampaignWithOrigin_ShouldApplyOriginPerksAndRoundTripSave`
