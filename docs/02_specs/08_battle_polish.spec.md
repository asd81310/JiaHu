# Slice 8：演武視覺表現與實戰布陣打磨 Spec

- **狀態**：Implemented
- **所屬層級**：`Game.Core` / `Game.Client`

## 1. 目標
- **實戰戰前布陣**：從「江湖委託」或「終局大劫」點選 `親臨演武` 後，先將真實養成後的弟子載入 3×2 陣型，玩家可自由換位、換陣法與偵查敵方後再點擊開戰。
- **戰鬥可讀性**：卡片新增 `ActionGauge` 行動條、三軌道防重疊飄字、程式化劍氣光束閃現特效。
- **記帳修正**：修正 `流血` DoT 在結算表中的 `TriggerCount` 固定為 0 的問題。

## 2. 驗收測試
- `BleedDot_ShouldRecordNonZeroTriggerCountInBattleResult`
