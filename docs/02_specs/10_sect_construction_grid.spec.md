# Slice 10：山門建設與風水佈局系統 Spec

- **狀態**：Implemented
- **所屬層級**：`Game.Core` / `data/` / `Game.Client`

## 1. 目標
- 將原本「開局即齊全」的 6 大堂口，升級為真正的 **白手起家 6×4 山門策略網格**：
  - 開局僅建成 **`議事殿 Lv.1` `(2,1)`** 與 **`演武場 Lv.1` `(3,1)`**。
  - 其餘四大核心堂口（`藏經閣`、`工坊丹房`、`外務商號`、`醫館`）初始 `Level = 0`，須由玩家選地親手蓋起後才會解鎖對應功能。
- 5 種山門地形：`Plain`（平地）、`SpiritSpring`（靈泉）、`OreVein`（礦脈）、`BambooGrove`（竹林）、`Boulders`（荒石，可花費銀兩開墾並獲贈礦材）。
- 12 種建築（6 核心堂口 + 6 輔助設施：`藥圃`、`精鐵礦井`、`弟子廂房`、`聚靈碑`、`迎客樓`、`劍塚石碑`）。
- 6 條 **風水相鄰羈絆**（四向鄰格觸發）：`文武相濟`、`本草生息`、`百煉金脈`、`客似雲來`、`靈氣灌頂`、`竹林劍韻`。

## 2. 不變量與功能解鎖閘門
- `MainHall` 不可拆除；拆除其他建築退還 50% 建造成本（若為核心堂口，同步歸零 `Halls[id].Level`）。
- 核心堂口 `MaxCount = 1`；輔助設施 `MaxCount = 3`。
- `WorkshopHall == 0` 時禁止鍛造／煉丹／強化／洗煉／傳世神兵；`LibraryHall == 0` 時禁止解鎖秘籍／融會自創；`InfirmaryHall == 0` 時禁止醫館急診。

## 3. 驗收測試
- `StarterMountainGrid_ShouldBeTrueBlankSlateWithMainAndTrainingOnly`
- `ConstructionLifecycle_ClearBuildUpgradeDemolish_ShouldEnforceGatingAndRefunds`
- `AdjacencySynergies_ShouldActivateAndBoostDecadeYields`
- `MountainGrid_JsonRoundTrip_ShouldPreserveFullLayout`
