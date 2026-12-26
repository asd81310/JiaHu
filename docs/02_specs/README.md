# SDD 正式規格目錄（`docs/02_specs/`）

本專案採用**分層 SDD（Spec-Driven Development）**：
- **結構與契約重度 Spec**：資料 Schema、模組邊界、狀態機、存檔相容性、不變量（Invariants）必須在開發前確認。
- **平衡數值與手感輕量處理**：數值一律外置於 `data/` JSON，經試玩與無頭模擬調整，不寫死在程式碼與 Spec 內。
- **樂趣未知的機制先走 Spike**：先在 `docs/01_spikes/` 做實驗驗證好玩，再固化成正式 Spec。

## 規格索引

| 切片 | 檔案 | 狀態 | 說明 |
| :--- | :--- | :--- | :--- |
| **Slice 0** | [00_core_architecture.spec.md](00_core_architecture.spec.md) | Approved | 核心設計憲法、五大子系統邊界、`GameState` Save Schema v1 與全域不變量 |
| **Slice 1** | [01_disciple_progression.spec.md](01_disciple_progression.spec.md) | Implemented | 弟子屬性、先天特質詞條、武學 1～5 層熟練度、境界突破與裝備 |
| **Slice 2** | [02_battle_campaign_bridge.spec.md](02_battle_campaign_bridge.spec.md) | Implemented | 正式弟子上陣編譯、戰後實戰感悟／掉落／輕重傷回寫 |
| **Slice 3** | [03_sect_economy_loop.spec.md](03_sect_economy_loop.spec.md) | Implemented | 旬／月排程、6 大核心堂口、招募、療傷、自創融會與存檔循環 |
| **Slice 4** | [04_world_factions_endgame.spec.md](04_world_factions_endgame.spec.md) | Implemented | 8 門派動態江湖、一鍵戰報快算、分舵自治與三波終局武林大劫 |
| **Slice 5** | [05_opening_and_origins.spec.md](05_opening_and_origins.spec.md) | Implemented | 程式化水墨開場主選單與三種開宗立派出身 |
| **Slice 6** | [06_world_map.spec.md](06_world_map.spec.md) | Implemented | 互動式九州江湖大地圖（9 節點、分舵旗幟、委託與大劫動態視覺） |
| **Slice 7** | [07_qiyu_events_and_fusion.spec.md](07_qiyu_events_and_fusion.spec.md) | Implemented | 8 則資料驅動奇遇事件、特質檢定彈窗與滿層自創融會 UI |
| **Slice 8** | [08_battle_polish.spec.md](08_battle_polish.spec.md) | Implemented | 戰役實戰布陣換位、行動條、三軌防重疊飄字、劍氣閃線與流血計次修正 |
| **Slice 9** | [09_six_archetypes_and_tactics.spec.md](09_six_archetypes_and_tactics.spec.md) | Implemented | 六大武學流派擴充（毒煞/點穴/內傷/護盾）、戰術條件、真・融會自創與自由點將 |
| **Slice 10** | [10_sect_construction_grid.spec.md](10_sect_construction_grid.spec.md) | Implemented | 白手起家 6×4 山門建設網格、12 種建築、6 條風水相鄰羈絆與堂口功能解鎖 |
| **Slice 12** | [12_affix_crafting_and_legendaries.spec.md](12_affix_crafting_and_legendaries.spec.md) | Implemented | 10 種隨機詞條鍛造、強化/洗煉與 5 件唯一傳世神兵 |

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
