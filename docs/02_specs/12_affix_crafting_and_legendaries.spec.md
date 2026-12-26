# Slice 12：詞條鍛造、強化洗煉與傳世神兵 Spec

- **狀態**：Implemented
- **所屬層級**：`Game.Core` / `data/` / `Game.Client`

## 1. 目標
- 裝備支援 **5 階品質（凡品／良品／上品／珍品／傳世）** 與 **10 種可隨機抽取詞條**（`aff_bleed`、`aff_poison`、`aff_break`、`aff_swift`、`aff_bulwark`、`aff_iron`、`aff_focus`、`aff_thorn`、`aff_seal`、`aff_chill`）。
- 工坊升級／`巧手神匠` 堂主提高高品質詞條抽取機率。
- 新增 **強化（`+0..+5`）** 與 **詞條洗煉（Reforge）**。
- 新增 **5 件全域唯一傳世神兵**（每場戰役限鍛造一次）：`倚天斷鋒`、`孔雀翎`、`血河飲魔刀`、`玄冥護心鏡`、`金絲軟蝟甲`。

## 2. 驗收測試
- `Slice12_AffixCraftEnhanceReforgeAndLegendary_ShouldWorkAndRoundTripSave`
