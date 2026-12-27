using Godot;
using JiaHu.Core.Campaign;
using JiaHu.Core.Progression;

namespace JiaHu.Client;

public partial class DiscipleEquipmentPanel : PanelContainer
{
    public event Action<ProgressionActionResult>? ProgressionActionExecuted;
    public event Action<CampaignActionResult>? CampaignActionExecuted;

    private ProgressionCatalog _progCatalog = null!;
    private DiscipleProgressionService _service = null!;
    private CampaignEngine _engine = null!;
    private GameState _state = null!;
    private DiscipleState? _disciple;

    private Label _weaponCurLabel = null!;
    private Label _weaponEffectLabel = null!;
    private HBoxContainer _weaponActionsRow = null!;
    private Button _weaponEnhanceBtn = null!;
    private Button _weaponRemoveBtn = null!;
    private OptionButton _weaponOption = null!;
    private Button _weaponEquipBtn = null!;
    private Label _weaponCandPreviewLabel = null!;

    private Label _armorCurLabel = null!;
    private Label _armorEffectLabel = null!;
    private HBoxContainer _armorActionsRow = null!;
    private Button _armorEnhanceBtn = null!;
    private Button _armorRemoveBtn = null!;
    private OptionButton _armorOption = null!;
    private Button _armorEquipBtn = null!;
    private Label _armorCandPreviewLabel = null!;

    private readonly List<string> _weaponInstanceIds = [];
    private readonly List<string> _armorInstanceIds = [];

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.BorderSubtle, 1, 8, 12));
        BuildUi();
    }

    public void Initialize(ProgressionCatalog progCatalog, DiscipleProgressionService service, CampaignEngine engine, GameState state)
    {
        _progCatalog = progCatalog;
        _service = service;
        _engine = engine;
        _state = state;
    }

    public void BindState(GameState state) => _state = state;

    private void BuildUi()
    {
        var eqVBox = new VBoxContainer();
        eqVBox.AddThemeConstantOverride("separation", 8);
        AddChild(eqVBox);

        var eqTitle = new Label { Text = "裝備與直接強化（穿戴中可直接強化，免先卸下）" };
        eqTitle.AddThemeFontSizeOverride("font_size", 15);
        eqTitle.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        eqVBox.AddChild(eqTitle);

        BuildSlotBlock(
            eqVBox,
            EquipmentSlot.Weapon,
            out _weaponCurLabel,
            out _weaponEffectLabel,
            out _weaponActionsRow,
            out _weaponEnhanceBtn,
            out _weaponRemoveBtn,
            out _weaponOption,
            out _weaponEquipBtn,
            out _weaponCandPreviewLabel);

        eqVBox.AddChild(new HSeparator());

        BuildSlotBlock(
            eqVBox,
            EquipmentSlot.Armor,
            out _armorCurLabel,
            out _armorEffectLabel,
            out _armorActionsRow,
            out _armorEnhanceBtn,
            out _armorRemoveBtn,
            out _armorOption,
            out _armorEquipBtn,
            out _armorCandPreviewLabel);
    }

    private void BuildSlotBlock(
        VBoxContainer parent,
        EquipmentSlot slot,
        out Label curLabel,
        out Label effectLabel,
        out HBoxContainer actionsRow,
        out Button enhanceBtn,
        out Button removeBtn,
        out OptionButton option,
        out Button equipBtn,
        out Label candPreviewLabel)
    {
        var block = new VBoxContainer();
        block.AddThemeConstantOverride("separation", 4);
        parent.AddChild(block);

        var slotName = slot == EquipmentSlot.Weapon ? "兵器" : "護甲";
        curLabel = new Label { Text = $"{slotName}：未裝備", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        curLabel.AddThemeFontSizeOverride("font_size", 13);
        block.AddChild(curLabel);

        effectLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
        effectLabel.AddThemeFontSizeOverride("font_size", 11);
        effectLabel.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        block.AddChild(effectLabel);

        var equippedActions = new HBoxContainer();
        equippedActions.AddThemeConstantOverride("separation", 6);
        block.AddChild(equippedActions);
        actionsRow = equippedActions;

        enhanceBtn = ThemeHelper.CreateAccentButton("直接強化", ThemeHelper.PlayerAccent, Color.FromHtml("#1D383A"), 12);
        enhanceBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        enhanceBtn.Pressed += () =>
        {
            if (_disciple is null) return;
            var equipped = slot == EquipmentSlot.Weapon ? _disciple.WeaponInstance : _disciple.ArmorInstance;
            if (equipped is null) return;
            CampaignActionExecuted?.Invoke(_engine.EnhanceEquipment(_state, equipped.InstanceId));
        };
        equippedActions.AddChild(enhanceBtn);

        removeBtn = new Button { Text = "卸下", CustomMinimumSize = new Vector2(68, 0) };
        removeBtn.Pressed += () =>
        {
            if (_disciple is null) return;
            ProgressionActionExecuted?.Invoke(_service.UnequipItem(_state, _disciple.Id, slot));
        };
        equippedActions.AddChild(removeBtn);

        var swapRow = new HBoxContainer();
        swapRow.AddThemeConstantOverride("separation", 6);
        block.AddChild(swapRow);

        option = new OptionButton
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        option.ItemSelected += _ => UpdateCandidatePreviews();
        swapRow.AddChild(option);

        equipBtn = new Button { Text = "裝備", CustomMinimumSize = new Vector2(68, 0) };
        equipBtn.Pressed += () =>
        {
            if (_disciple is null) return;
            var ids = slot == EquipmentSlot.Weapon ? _weaponInstanceIds : _armorInstanceIds;
            var sel = slot == EquipmentSlot.Weapon ? _weaponOption.Selected : _armorOption.Selected;
            if (sel >= 0 && sel < ids.Count)
                ProgressionActionExecuted?.Invoke(_service.EquipItem(_state, _disciple.Id, ids[sel]));
        };
        swapRow.AddChild(equipBtn);

        candPreviewLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
        candPreviewLabel.AddThemeFontSizeOverride("font_size", 11);
        candPreviewLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        block.AddChild(candPreviewLabel);
    }

    public void Refresh(DiscipleState disc)
    {
        _disciple = disc;
        RefreshEquippedSlot(disc.WeaponInstance, "兵器", _weaponCurLabel, _weaponEffectLabel, _weaponActionsRow, _weaponEnhanceBtn, _weaponRemoveBtn);
        RefreshEquippedSlot(disc.ArmorInstance, "護甲", _armorCurLabel, _armorEffectLabel, _armorActionsRow, _armorEnhanceBtn, _armorRemoveBtn);

        _weaponOption.Clear();
        _weaponInstanceIds.Clear();
        _armorOption.Clear();
        _armorInstanceIds.Clear();

        var artisanRate = disc.TraitIds.Sum(tid => _progCatalog.GetTrait(tid).ProgressionMod.EquipmentStatBonusRate);
        foreach (var item in _state.Sect.InventoryItems)
        {
            var def = _progCatalog.GetEquipment(item.EquipmentDefId);
            var itemName = _service.GetItemDisplayName(item);
            var rarityLabel = DiscipleProgressionService.GetItemRarityDisplayName(_service.GetItemRarity(item));
            var statSummary = _service.GetItemStatSummary(item);
            var equipped = def.Slot == EquipmentSlot.Weapon ? disc.WeaponInstance : disc.ArmorInstance;
            string optionText;
            if (equipped is null)
            {
                optionText = artisanRate > 0
                    ? $"{itemName} [{rarityLabel}] ({statSummary} | 有效 {_service.GetItemDeltaSummary(item, null, artisanRate)})"
                    : $"{itemName} [{rarityLabel}] ({statSummary})";
            }
            else
            {
                var deltaSummary = _service.GetItemDeltaSummary(item, equipped, artisanRate);
                optionText = $"{itemName} [{rarityLabel}] ({statSummary} | {deltaSummary})";
            }

            if (def.Slot == EquipmentSlot.Weapon)
            {
                _weaponOption.AddItem(optionText);
                _weaponInstanceIds.Add(item.InstanceId);
            }
            else
            {
                _armorOption.AddItem(optionText);
                _armorInstanceIds.Add(item.InstanceId);
            }
        }

        _weaponEquipBtn.Disabled = _weaponInstanceIds.Count == 0;
        _armorEquipBtn.Disabled = _armorInstanceIds.Count == 0;
        UpdateCandidatePreviews();
    }

    private void RefreshEquippedSlot(
        EquipmentItemState? equipped,
        string slotLabel,
        Label curLabel,
        Label effectLabel,
        HBoxContainer actionsRow,
        Button enhanceBtn,
        Button removeBtn)
    {
        if (equipped is null)
        {
            curLabel.Text = $"{slotLabel}：未裝備";
            curLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
            effectLabel.Visible = false;
            actionsRow.Visible = false;
            enhanceBtn.Visible = false;
            removeBtn.Disabled = true;
            return;
        }

        actionsRow.Visible = true;

        var rarity = _service.GetItemRarity(equipped);
        curLabel.Text = $"{slotLabel}：{_service.GetItemDisplayName(equipped)} [{DiscipleProgressionService.GetItemRarityDisplayName(rarity)}]  {_service.GetItemStatSummary(equipped)}";
        curLabel.AddThemeColorOverride("font_color", Color.FromHtml(DiscipleProgressionService.GetItemRarityColorHex(rarity)));

        var eff = _service.GetItemEffectDescription(equipped);
        effectLabel.Text = string.IsNullOrEmpty(eff) ? "" : $"特效：{eff}";
        effectLabel.Visible = !string.IsNullOrEmpty(eff);

        removeBtn.Disabled = false;
        enhanceBtn.Visible = true;

        var workLv = _state.Sect.Halls.GetValueOrDefault("WorkshopHall")?.Level ?? 0;
        var res = _state.Sect.Resources;
        if (equipped.EnhanceLevel >= EquipmentScoringHelper.MaxEnhanceLevel)
        {
            enhanceBtn.Text = "已達強化上限 (+5)";
            enhanceBtn.Disabled = true;
            enhanceBtn.TooltipText = "此裝備已達最高強化等級（+5）。";
            return;
        }

        var (silverCost, oreCost) = _engine.GetEnhanceCost(_state, equipped);
        var nextDelta = _service.GetItemNextEnhanceDelta(equipped);
        if (workLv < 1)
        {
            enhanceBtn.Text = "需先建工坊丹房";
            enhanceBtn.Disabled = true;
            enhanceBtn.TooltipText = "請先至「山門建設」建造【工坊丹房】後方可強化。";
        }
        else if (res.Silver < silverCost || res.Ore < oreCost)
        {
            var missing = new List<string>(2);
            if (silverCost > res.Silver) missing.Add($"{silverCost - res.Silver}銀");
            if (oreCost > res.Ore) missing.Add($"{oreCost - res.Ore}礦");
            enhanceBtn.Text = $"直接強化 +{equipped.EnhanceLevel + 1} · 缺 {string.Join("/", missing)}";
            enhanceBtn.Disabled = true;
            enhanceBtn.TooltipText = $"需要 {silverCost}銀/{oreCost}礦（缺 {string.Join("、", missing)}）\n{nextDelta}";
        }
        else
        {
            enhanceBtn.Text = $"直接強化 +{equipped.EnhanceLevel + 1} ({silverCost}銀/{oreCost}礦)";
            enhanceBtn.Disabled = false;
            enhanceBtn.TooltipText = $"免卸下直接強化此裝備\n{nextDelta}";
        }
    }

    private void UpdateCandidatePreviews()
    {
        if (_state is null || _weaponOption is null || _armorOption is null) return;
        UpdateOnePreview(_weaponOption, _weaponInstanceIds, _weaponCandPreviewLabel, "倉庫中無可用兵器");
        UpdateOnePreview(_armorOption, _armorInstanceIds, _armorCandPreviewLabel, "倉庫中無可用護甲");
    }

    private void UpdateOnePreview(OptionButton option, List<string> ids, Label previewLabel, string emptyTooltip)
    {
        EquipmentItemState? item = null;
        if (option.Selected >= 0 && option.Selected < ids.Count)
        {
            var id = ids[option.Selected];
            item = _state.Sect.InventoryItems.FirstOrDefault(i => i.InstanceId == id);
        }

        if (item is not null)
        {
            option.TooltipText = _service.GetItemFullTooltip(item);
            var eff = _service.GetItemEffectDescription(item);
            previewLabel.Text = string.IsNullOrEmpty(eff) ? "" : $"候選特效：{eff}";
            previewLabel.Visible = !string.IsNullOrEmpty(eff);
        }
        else
        {
            option.TooltipText = emptyTooltip;
            previewLabel.Text = "";
            previewLabel.Visible = false;
        }
    }
}
