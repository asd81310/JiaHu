using Godot;
using JiaHu.Core.Campaign;
using JiaHu.Core.Progression;

namespace JiaHu.Client;

public partial class SectWorkshopPanel : VBoxContainer
{
    public event Action<CampaignActionResult>? ActionExecuted;

    private sealed record GearEntry(string InstanceId, EquipmentItemState Item, string? OwnerName);

    private ProgressionCatalog _progCatalog = null!;
    private DiscipleProgressionService _progService = null!;
    private CampaignEngine _engine = null!;
    private GameState _state = null!;

    private OptionButton _craftOption = null!;
    private OptionButton _legendaryOption = null!;
    private OptionButton _invItemOption = null!;
    private Label _invItemPreviewLabel = null!;
    private OptionButton _fusionDiscOption = null!;
    private OptionButton _fusionPrimaryOption = null!;
    private OptionButton _fusionSecondaryOption = null!;
    private Label _fusionPreviewLabel = null!;
    private LineEdit _fusionNameInput = null!;

    private Button _craftBtn = null!;
    private Button _legBtn = null!;
    private Button _pillBtn = null!;
    private Button _scrollBtn = null!;
    private Button _enhBtn = null!;
    private Button _refBtn = null!;
    private Button _fuseBtn = null!;

    private readonly List<string> _craftDefIds = [];
    private readonly List<string> _legendaryDefIds = [];
    private readonly List<GearEntry> _gearEntries = [];
    private readonly List<string> _fusionPrimaryIds = [];
    private readonly List<string> _fusionSecondaryIds = [];

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 7);
        BuildUi();
    }

    public void Initialize(ProgressionCatalog progCatalog, DiscipleProgressionService progService, CampaignEngine engine, GameState state)
    {
        _progCatalog = progCatalog;
        _progService = progService;
        _engine = engine;
        _state = state;
        RefreshAll();
    }

    public void BindState(GameState state)
    {
        _state = state;
        RefreshAll();
    }

    private void BuildUi()
    {
        var craftTitle = new Label { Text = "工坊 / 丹房 / 藏經閣" };
        craftTitle.AddThemeFontSizeOverride("font_size", 16);
        craftTitle.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        AddChild(craftTitle);

        var craftRow = new HBoxContainer();
        craftRow.AddThemeConstantOverride("separation", 6);
        AddChild(craftRow);
        _craftOption = new OptionButton
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        _craftOption.ItemSelected += _ => UpdateActionButtonStates();
        craftRow.AddChild(_craftOption);
        _craftBtn = new Button { Text = "打造", CustomMinimumSize = new Vector2(72, 0) };
        _craftBtn.Pressed += () =>
        {
            if (_craftOption.Selected >= 0 && _craftOption.Selected < _craftDefIds.Count)
                EmitResult(_engine.CraftEquipment(_state, _craftDefIds[_craftOption.Selected]));
        };
        craftRow.AddChild(_craftBtn);

        var legRow = new HBoxContainer();
        legRow.AddThemeConstantOverride("separation", 6);
        AddChild(legRow);
        _legendaryOption = new OptionButton
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        _legendaryOption.ItemSelected += _ => UpdateActionButtonStates();
        legRow.AddChild(_legendaryOption);
        _legBtn = ThemeHelper.CreateAccentButton("鍛造傳世", ThemeHelper.GoldAccent, Color.FromHtml("#3C311D"), 13);
        _legBtn.Pressed += () =>
        {
            if (_legendaryOption.Selected >= 0 && _legendaryOption.Selected < _legendaryDefIds.Count)
                EmitResult(_engine.ForgeLegendaryEquipment(_state, _legendaryDefIds[_legendaryOption.Selected]));
        };
        legRow.AddChild(_legBtn);

        var utilRow = new HBoxContainer();
        utilRow.AddThemeConstantOverride("separation", 6);
        AddChild(utilRow);
        _pillBtn = new Button { Text = "煉破境丹 (10藥+80銀)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _pillBtn.Pressed += () => EmitResult(_engine.RefineBreakthroughPill(_state));
        utilRow.AddChild(_pillBtn);
        _scrollBtn = new Button { Text = "解鎖秘籍 (2殘卷)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _scrollBtn.Pressed += () => EmitResult(_engine.UnlockManualFromScrolls(_state));
        utilRow.AddChild(_scrollBtn);

        var gearTitle = new Label { Text = "裝備強化 / 洗詞條（支援已穿戴與倉庫裝備）" };
        gearTitle.AddThemeFontSizeOverride("font_size", 12);
        gearTitle.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        AddChild(gearTitle);

        _invItemOption = new OptionButton
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        _invItemOption.ItemSelected += _ => UpdateActionButtonStates();
        AddChild(_invItemOption);

        var invBtnRow = new HBoxContainer();
        invBtnRow.AddThemeConstantOverride("separation", 6);
        AddChild(invBtnRow);
        _enhBtn = ThemeHelper.CreateAccentButton("強化", ThemeHelper.PlayerAccent, Color.FromHtml("#1D383A"), 12);
        _enhBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _enhBtn.Pressed += () =>
        {
            if (_invItemOption.Selected >= 0 && _invItemOption.Selected < _gearEntries.Count)
                EmitResult(_engine.EnhanceEquipment(_state, _gearEntries[_invItemOption.Selected].InstanceId));
        };
        invBtnRow.AddChild(_enhBtn);
        _refBtn = new Button { Text = "洗詞條 (8礦+110銀)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _refBtn.Pressed += () =>
        {
            if (_invItemOption.Selected >= 0 && _invItemOption.Selected < _gearEntries.Count)
                EmitResult(_engine.ReforgeEquipmentAffixes(_state, _gearEntries[_invItemOption.Selected].InstanceId));
        };
        invBtnRow.AddChild(_refBtn);

        _invItemPreviewLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _invItemPreviewLabel.AddThemeFontSizeOverride("font_size", 11);
        _invItemPreviewLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        AddChild(_invItemPreviewLabel);

        // Level-5 Custom Skill Fusion Panel
        var fuseBox = new PanelContainer();
        fuseBox.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.GoldAccent, 1, 6, 8));
        AddChild(fuseBox);
        var fuseVBox = new VBoxContainer();
        fuseVBox.AddThemeConstantOverride("separation", 4);
        fuseBox.AddChild(fuseVBox);
        var fuseTitle = new Label
        {
            Text = "滿層武學融會自創（主外功Lv5 + 輔武學Lv3+ / 2殘卷+250銀）",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        fuseTitle.AddThemeFontSizeOverride("font_size", 12);
        fuseTitle.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        fuseVBox.AddChild(fuseTitle);
        var fuseRow = new HBoxContainer();
        fuseRow.AddThemeConstantOverride("separation", 6);
        fuseVBox.AddChild(fuseRow);
        _fusionDiscOption = new OptionButton
        {
            CustomMinimumSize = new Vector2(105, 0),
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        _fusionDiscOption.ItemSelected += _ => RefreshFusionSkillOptions();
        fuseRow.AddChild(_fusionDiscOption);
        _fusionNameInput = new LineEdit { PlaceholderText = "自創絕學名稱", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        fuseRow.AddChild(_fusionNameInput);
        _fuseBtn = new Button { Text = "融會自創" };
        _fuseBtn.Pressed += TryFuseCustomSkill;
        fuseRow.AddChild(_fuseBtn);

        var fuseSkillRow = new HBoxContainer();
        fuseSkillRow.AddThemeConstantOverride("separation", 6);
        fuseVBox.AddChild(fuseSkillRow);
        _fusionPrimaryOption = new OptionButton
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        _fusionPrimaryOption.ItemSelected += _ => UpdateFusionPreview();
        fuseSkillRow.AddChild(_fusionPrimaryOption);
        _fusionSecondaryOption = new OptionButton
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        _fusionSecondaryOption.ItemSelected += _ => UpdateFusionPreview();
        fuseSkillRow.AddChild(_fusionSecondaryOption);

        _fusionPreviewLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _fusionPreviewLabel.AddThemeFontSizeOverride("font_size", 11);
        _fusionPreviewLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        fuseVBox.AddChild(_fusionPreviewLabel);
    }

    public void RefreshAll()
    {
        if (_state is null || _progCatalog is null) return;
        RefreshCraftOptions();
        RefreshGearEntries();

        _fusionDiscOption.Clear();
        foreach (var d in _state.Disciples.Where(x => x.InjuryStatus != InjuryStatus.Dead))
            _fusionDiscOption.AddItem(d.Name);
        RefreshFusionSkillOptions();
        UpdateActionButtonStates();
    }

    private void RefreshGearEntries()
    {
        var prevId = _invItemOption.Selected >= 0 && _invItemOption.Selected < _gearEntries.Count
            ? _gearEntries[_invItemOption.Selected].InstanceId
            : null;
        _invItemOption.Clear();
        _gearEntries.Clear();

        foreach (var d in _state.Disciples.Where(x => x.InjuryStatus != InjuryStatus.Dead))
        {
            if (d.WeaponInstance is not null)
                _gearEntries.Add(new GearEntry(d.WeaponInstance.InstanceId, d.WeaponInstance, d.Name));
            if (d.ArmorInstance is not null)
                _gearEntries.Add(new GearEntry(d.ArmorInstance.InstanceId, d.ArmorInstance, d.Name));
        }

        foreach (var item in _state.Sect.InventoryItems)
        {
            _gearEntries.Add(new GearEntry(item.InstanceId, item, null));
        }

        var selIdx = 0;
        for (var i = 0; i < _gearEntries.Count; i++)
        {
            var entry = _gearEntries[i];
            var tag = entry.OwnerName is not null ? $"[{entry.OwnerName}·穿戴]" : "[倉庫]";
            var name = _progService.GetItemDisplayName(entry.Item);
            var stats = _progService.GetItemStatSummary(entry.Item);
            _invItemOption.AddItem($"{tag} {name} ({stats})");
            if (prevId is not null && entry.InstanceId == prevId) selIdx = i;
        }
        if (_gearEntries.Count > 0) _invItemOption.Selected = selIdx;
    }

    private void RefreshCraftOptions()
    {
        var prevCraftId = _craftOption.Selected >= 0 && _craftOption.Selected < _craftDefIds.Count
            ? _craftDefIds[_craftOption.Selected]
            : null;
        var prevLegId = _legendaryOption.Selected >= 0 && _legendaryOption.Selected < _legendaryDefIds.Count
            ? _legendaryDefIds[_legendaryOption.Selected]
            : null;

        _craftOption.Clear();
        _craftDefIds.Clear();
        _legendaryOption.Clear();
        _legendaryDefIds.Clear();

        var craftSel = 0;
        var legSel = 0;
        foreach (var eq in _progCatalog.EquipmentDefs)
        {
            var label = FormatEquipmentRecipeLabel(eq);
            if (eq.Rarity == ItemRarity.Legendary)
            {
                if (prevLegId is not null && eq.Id == prevLegId) legSel = _legendaryDefIds.Count;
                _legendaryOption.AddItem(label);
                _legendaryDefIds.Add(eq.Id);
            }
            else
            {
                if (prevCraftId is not null && eq.Id == prevCraftId) craftSel = _craftDefIds.Count;
                _craftOption.AddItem(label);
                _craftDefIds.Add(eq.Id);
            }
        }

        if (_craftDefIds.Count > 0) _craftOption.Selected = craftSel;
        if (_legendaryDefIds.Count > 0) _legendaryOption.Selected = legSel;
    }

    private string FormatEquipmentRecipeLabel(EquipmentDef eq)
    {
        var slotLabel = eq.Rarity == ItemRarity.Legendary
            ? (eq.Slot == EquipmentSlot.Weapon ? "傳世兵器" : "傳世護甲")
            : (eq.Slot == EquipmentSlot.Weapon ? "兵器" : "護甲");

        var stats = new List<string>();
        if (eq.HpBonus != 0) stats.Add($"血{eq.HpBonus:+#;-#;0}");
        if (eq.AtkBonus != 0) stats.Add($"攻{eq.AtkBonus:+#;-#;0}");
        if (eq.DefBonus != 0) stats.Add($"防{eq.DefBonus:+#;-#;0}");
        if (eq.SpeedBonus != 0) stats.Add($"速{eq.SpeedBonus:+#;-#;0}");
        if (eq.GuardBonus != 0) stats.Add($"架{eq.GuardBonus:+#;-#;0}");
        var statText = stats.Count > 0 ? $" · {string.Join(" ", stats)}" : "";

        var (silverCost, oreCost) = _engine.GetEquipmentCraftCost(_state, eq.Rarity);
        var forgedSuffix = _state.Sect.ForgedLegendaryIds.Contains(eq.Id) ? " [已鍛造]" : "";
        return $"{eq.Name} ({slotLabel}{statText} · {silverCost}銀/{oreCost}礦){forgedSuffix}";
    }

    private void UpdateActionButtonStates()
    {
        if (_state is null || _craftBtn is null) return;
        var res = _state.Sect.Resources;
        var workLv = _state.Sect.Halls.GetValueOrDefault("WorkshopHall")?.Level ?? 0;
        var libLv = _state.Sect.Halls.GetValueOrDefault("LibraryHall")?.Level ?? 0;

        // Craft
        if (_craftOption.Selected >= 0 && _craftOption.Selected < _craftDefIds.Count)
        {
            var def = _progCatalog.EquipmentDefs.FirstOrDefault(e => e.Id == _craftDefIds[_craftOption.Selected]);
            _craftOption.TooltipText = _craftOption.GetItemText(_craftOption.Selected);
            if (def is not null)
            {
                var (silverCost, oreCost) = _engine.GetEquipmentCraftCost(_state, def.Rarity);
                if (workLv < 1)
                {
                    _craftBtn.Disabled = true;
                    _craftBtn.TooltipText = "需先於「山門建設」建造【工坊丹房】。";
                }
                else if (res.Silver < silverCost || res.Ore < oreCost)
                {
                    _craftBtn.Disabled = true;
                    _craftBtn.TooltipText = FormatShortfallTooltip("打造資源不足", Math.Max(0, silverCost - res.Silver), Math.Max(0, oreCost - res.Ore), 0, 0);
                }
                else
                {
                    _craftBtn.Disabled = false;
                    _craftBtn.TooltipText = $"打造【{def.Name}】（消耗 {silverCost}銀/{oreCost}礦）";
                }
            }
            else
            {
                _craftBtn.Disabled = true;
                _craftBtn.TooltipText = "找不到裝備配方。";
            }
        }
        else
        {
            _craftBtn.Disabled = true;
            _craftBtn.TooltipText = "無可用裝備配方。";
        }

        // Legendary
        if (_legendaryOption.Selected >= 0 && _legendaryOption.Selected < _legendaryDefIds.Count)
        {
            var def = _progCatalog.EquipmentDefs.FirstOrDefault(e => e.Id == _legendaryDefIds[_legendaryOption.Selected]);
            var baseLegTooltip = _legendaryOption.GetItemText(_legendaryOption.Selected);
            _legendaryOption.TooltipText = !string.IsNullOrWhiteSpace(def?.CombatRule?.Description)
                ? $"{baseLegTooltip}\n神兵特效：{def.CombatRule.Description}"
                : baseLegTooltip;
            var (legSilver, legOre) = _engine.GetEquipmentCraftCost(_state, def?.Rarity ?? ItemRarity.Legendary);
            if (def is null)
            {
                _legBtn.Disabled = true;
                _legBtn.TooltipText = "無可用傳世配方。";
            }
            else if (_state.Sect.ForgedLegendaryIds.Contains(def.Id))
            {
                _legBtn.Disabled = true;
                _legBtn.TooltipText = $"【{def.Name}】已於本局鍛造過。";
            }
            else if (workLv < 2 && _state.Sect.Tier < SectTier.SecondRate)
            {
                _legBtn.Disabled = true;
                _legBtn.TooltipText = workLv < 1
                    ? "需先於「山門建設」建造【工坊丹房】並升至 Lv.2（或達二流門派）。"
                    : "需將【工坊丹房】升至 Lv.2 或門派達【二流門派】。";
            }
            else if (res.Silver < legSilver || res.Ore < legOre)
            {
                _legBtn.Disabled = true;
                _legBtn.TooltipText = FormatShortfallTooltip("鍛造資源不足", Math.Max(0, legSilver - res.Silver), Math.Max(0, legOre - res.Ore), 0, 0);
            }
            else
            {
                _legBtn.Disabled = false;
                _legBtn.TooltipText = $"鍛造傳世神兵【{def.Name}】（消耗 {legSilver}銀/{legOre}礦）";
            }
        }
        else
        {
            _legBtn.Disabled = true;
            _legBtn.TooltipText = "無可用傳世配方。";
        }

        // Pill
        var pillHerbCost = _engine.GetRefinePillHerbCost(_state);
        _pillBtn.Text = $"煉破境丹 ({pillHerbCost}藥+80銀)";
        if (workLv < 1)
        {
            _pillBtn.Disabled = true;
            _pillBtn.TooltipText = "需先於「山門建設」建造【工坊丹房】。";
        }
        else if (res.Herb < pillHerbCost || res.Silver < 80)
        {
            _pillBtn.Disabled = true;
            _pillBtn.TooltipText = FormatShortfallTooltip("煉丹資源不足", Math.Max(0, 80 - res.Silver), 0, Math.Max(0, pillHerbCost - res.Herb), 0);
        }
        else
        {
            _pillBtn.Disabled = false;
            _pillBtn.TooltipText = $"煉製【破境丹 ×1】（消耗 {pillHerbCost}藥/80銀）";
        }

        // Scroll
        var (lockedBasic, lockedAdv, lockedMaster) = _engine.GetLockedManualCountsByTier(_state);
        var lockedTierSummary = $"未收錄：入門 {lockedBasic} / 上乘 {lockedAdv} / 鎮派 {lockedMaster}";
        if (libLv < 1)
        {
            _scrollBtn.Disabled = true;
            _scrollBtn.TooltipText = $"需先於「山門建設」建造【藏經閣】。\n{lockedTierSummary}";
        }
        else if (res.ManualScroll < 2)
        {
            _scrollBtn.Disabled = true;
            _scrollBtn.TooltipText = FormatShortfallTooltip("殘卷不足", 0, 0, 0, Math.Max(0, 2 - res.ManualScroll))
                                     + $"\n優先復原：入門 → 上乘 → 鎮派（藏經閣 Lv.2 / 二流解鎖鎮派）\n{lockedTierSummary}";
        }
        else
        {
            _scrollBtn.Disabled = false;
            _scrollBtn.TooltipText = $"消耗 2 殘卷復原未收錄之秘籍。\n優先復原：入門 → 上乘 → 鎮派（藏經閣 Lv.2 / 二流解鎖鎮派）\n{lockedTierSummary}";
        }

        // Selected gear (equipped or inventory)
        GearEntry? selected = null;
        if (_invItemOption.Selected >= 0 && _invItemOption.Selected < _gearEntries.Count)
        {
            selected = _gearEntries[_invItemOption.Selected];
            var ownerNote = selected.OwnerName is not null ? $"（{selected.OwnerName}穿戴中）" : "（倉庫）";
            _invItemOption.TooltipText = $"{ownerNote}\n{_progService.GetItemFullTooltip(selected.Item)}";
            var rarity = _progService.GetItemRarity(selected.Item);
            var rarityLabel = DiscipleProgressionService.GetItemRarityDisplayName(rarity);
            var statSum = _progService.GetItemStatSummary(selected.Item);
            var effect = _progService.GetItemEffectDescription(selected.Item);
            var enhanceHint = selected.Item.EnhanceLevel < EquipmentScoringHelper.MaxEnhanceLevel
                ? _progService.GetItemNextEnhanceDelta(selected.Item)
                : "已滿強化(+5)";
            var effectPart = string.IsNullOrEmpty(effect) ? "" : $"\n特效：{effect}";
            _invItemPreviewLabel.Text = $"[{rarityLabel}] {ownerNote} {statSum}  |  {enhanceHint}{effectPart}";
            _invItemPreviewLabel.AddThemeColorOverride("font_color", Color.FromHtml(DiscipleProgressionService.GetItemRarityColorHex(rarity)));
        }
        else
        {
            _invItemOption.TooltipText = "目前無裝備";
            _invItemPreviewLabel.Text = "目前無可用裝備。";
            _invItemPreviewLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        }

        // Enhance (Dynamic escalated cost from Core!)
        if (selected is null)
        {
            _enhBtn.Text = "強化";
            _enhBtn.Disabled = true;
            _enhBtn.TooltipText = "請先選擇裝備。";
        }
        else if (selected.Item.EnhanceLevel >= EquipmentScoringHelper.MaxEnhanceLevel)
        {
            _enhBtn.Text = "已滿 +5";
            _enhBtn.Disabled = true;
            _enhBtn.TooltipText = "此裝備已達最高強化等級（+5）。";
        }
        else
        {
            var (enhSilver, enhOre) = _engine.GetEnhanceCost(_state, selected.Item);
            _enhBtn.Text = $"強化+{selected.Item.EnhanceLevel + 1} ({enhOre}礦/{enhSilver}銀)";
            if (workLv < 1)
            {
                _enhBtn.Disabled = true;
                _enhBtn.TooltipText = "需先於「山門建設」建造【工坊丹房】。";
            }
            else if (res.Ore < enhOre || res.Silver < enhSilver)
            {
                _enhBtn.Disabled = true;
                _enhBtn.TooltipText = FormatShortfallTooltip("強化資源不足", Math.Max(0, enhSilver - res.Silver), Math.Max(0, enhOre - res.Ore), 0, 0);
            }
            else
            {
                _enhBtn.Disabled = false;
                _enhBtn.TooltipText = $"強化至 +{selected.Item.EnhanceLevel + 1}（消耗 {enhOre}礦/{enhSilver}銀）\n{_progService.GetItemNextEnhanceDelta(selected.Item)}";
            }
        }

        // Reforge
        if (workLv < 1)
        {
            _refBtn.Disabled = true;
            _refBtn.TooltipText = "需先於「山門建設」建造【工坊丹房】。";
        }
        else if (selected is null)
        {
            _refBtn.Disabled = true;
            _refBtn.TooltipText = "請先選擇裝備。";
        }
        else if (res.Ore < 8 || res.Silver < 110)
        {
            _refBtn.Disabled = true;
            _refBtn.TooltipText = FormatShortfallTooltip("洗煉資源不足", Math.Max(0, 110 - res.Silver), Math.Max(0, 8 - res.Ore), 0, 0);
        }
        else
        {
            _refBtn.Disabled = false;
            _refBtn.TooltipText = "重洗裝備詞條（消耗 8礦/110銀，穿戴中亦可直接洗煉）";
        }

        // Custom Skill Fusion
        var previewReady = _fusionPreviewLabel?.Text.StartsWith("✓") ?? false;
        if (libLv < 1)
        {
            _fuseBtn.Disabled = true;
            _fuseBtn.TooltipText = "需先於「山門建設」建造【藏經閣】。";
        }
        else if (!previewReady)
        {
            _fuseBtn.Disabled = true;
            _fuseBtn.TooltipText = string.IsNullOrEmpty(_fusionPreviewLabel?.Text)
                ? "請選擇達標的主外功（Lv.5）與輔武學（Lv.3+）。"
                : _fusionPreviewLabel.Text;
        }
        else if (res.ManualScroll < 2 || res.Silver < 250)
        {
            _fuseBtn.Disabled = true;
            _fuseBtn.TooltipText = FormatShortfallTooltip("自創資源不足", Math.Max(0, 250 - res.Silver), 0, 0, Math.Max(0, 2 - res.ManualScroll));
        }
        else
        {
            _fuseBtn.Disabled = false;
            _fuseBtn.TooltipText = "消耗 2殘卷/250銀 融會自創絕學。";
        }
    }

    private void RefreshFusionSkillOptions()
    {
        _fusionPrimaryOption.Clear();
        _fusionSecondaryOption.Clear();
        _fusionPrimaryIds.Clear();
        _fusionSecondaryIds.Clear();

        var alive = _state.Disciples.Where(x => x.InjuryStatus != InjuryStatus.Dead).ToList();
        if (_fusionDiscOption.Selected < 0 || _fusionDiscOption.Selected >= alive.Count)
        {
            _fusionPreviewLabel.Text = "";
            return;
        }

        var disc = alive[_fusionDiscOption.Selected];
        foreach (var m in disc.LearnedSkills.Values.OrderByDescending(x => x.Level))
        {
            _progService.TryGetSkillInfo(m.SkillId, out var name, out var slot);
            if (slot == SkillSlotType.Active)
            {
                _fusionPrimaryOption.AddItem($"主:{name} (Lv.{m.Level})");
                _fusionPrimaryIds.Add(m.SkillId);
            }
            _fusionSecondaryOption.AddItem($"輔:{name} (Lv.{m.Level})");
            _fusionSecondaryIds.Add(m.SkillId);
        }

        if (_fusionSecondaryIds.Count > 1 && _fusionPrimaryIds.Count > 0 && _fusionSecondaryIds[0] == _fusionPrimaryIds[0])
            _fusionSecondaryOption.Selected = 1;

        UpdateFusionPreview();
    }

    private void UpdateFusionPreview()
    {
        var alive = _state.Disciples.Where(x => x.InjuryStatus != InjuryStatus.Dead).ToList();
        if (_fusionDiscOption.Selected < 0 || _fusionDiscOption.Selected >= alive.Count
            || _fusionPrimaryOption.Selected < 0 || _fusionPrimaryOption.Selected >= _fusionPrimaryIds.Count
            || _fusionSecondaryOption.Selected < 0 || _fusionSecondaryOption.Selected >= _fusionSecondaryIds.Count)
        {
            _fusionPreviewLabel.Text = "請選擇主外功與輔武學。";
            return;
        }

        var disc = alive[_fusionDiscOption.Selected];
        var primary = _fusionPrimaryIds[_fusionPrimaryOption.Selected];
        var secondary = _fusionSecondaryIds[_fusionSecondaryOption.Selected];
        var preview = _engine.PreviewCustomSkillFusion(_state, disc.Id, primary, secondary);
        _fusionPreviewLabel.Text = preview;
        _fusionPreviewLabel.AddThemeColorOverride("font_color",
            preview.StartsWith("✓") ? ThemeHelper.SuccessGreen : ThemeHelper.TextMuted);
        UpdateActionButtonStates();
    }

    private void TryFuseCustomSkill()
    {
        var alive = _state.Disciples.Where(x => x.InjuryStatus != InjuryStatus.Dead).ToList();
        if (_fusionDiscOption.Selected < 0 || _fusionDiscOption.Selected >= alive.Count
            || _fusionPrimaryOption.Selected < 0 || _fusionPrimaryOption.Selected >= _fusionPrimaryIds.Count
            || _fusionSecondaryOption.Selected < 0 || _fusionSecondaryOption.Selected >= _fusionSecondaryIds.Count) return;
        var disc = alive[_fusionDiscOption.Selected];
        var primary = _fusionPrimaryIds[_fusionPrimaryOption.Selected];
        var secondary = _fusionSecondaryIds[_fusionSecondaryOption.Selected];
        EmitResult(_engine.FuseCustomSkill(_state, disc.Id, primary, secondary, _fusionNameInput.Text));
    }

    private void EmitResult(CampaignActionResult res)
    {
        RefreshAll();
        ActionExecuted?.Invoke(res);
    }

    private static string FormatShortfallTooltip(string prefix, int missSilver, int missOre, int missHerb, int missScroll)
    {
        var parts = new List<string>();
        if (missSilver > 0) parts.Add($"{missSilver}銀");
        if (missOre > 0) parts.Add($"{missOre}礦");
        if (missHerb > 0) parts.Add($"{missHerb}藥");
        if (missScroll > 0) parts.Add($"{missScroll}殘卷");
        return parts.Count > 0 ? $"{prefix}（缺 {string.Join("、", parts)}）" : prefix;
    }
}
