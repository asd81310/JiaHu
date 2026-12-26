# Slice 7：奇遇動態事件與滿層自創融會 UI Spec

- **狀態**：Implemented
- **所屬層級**：`Game.Core` / `data/` / `Game.Client`

## 1. 目標
- 以 `data/slice05_07_events.json` 驅動 8 則多分支江湖奇遇，選項支援**弟子先天特質檢定**、**銀兩門檻**與**聲望門檻**。
- 推進旬結時自動依機率觸發奇遇彈窗（亦可在宗門介面點擊「江湖探訪」主動觸發）。
- 在 `1. 宗門排程` 補上**滿 5 層武學融會自創 UI**，讓玩家能親手合成命名宗門絕學。

## 2. 驗收測試
- `NarrativeCatalog_ShouldLoadAndCrossValidate`
- `QiyuEvent_ShouldEnforceTraitRequirementAndApplyOutcome`
