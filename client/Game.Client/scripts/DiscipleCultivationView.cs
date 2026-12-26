using Godot;
using JiaHu.Core.Campaign;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace JiaHu.Client;

public partial class DiscipleCultivationView : Control
{
    public event Action<string>? TreatRequested;
    public event Action? StateChanged;

    private GameCatalog _battleCatalog = null!;
    private ProgressionCatalog _progCatalog = null!;
    private DiscipleProgressionService _service = null!;
    private CampaignEngine _engine = null!;
    private GameState _state = null!;
    private string _selectedDiscipleId = "";

    private Label _resourcesLabel = null!;
    private VBoxContainer _discipleList = null!;

    private Label _discNameLabel = null!;
    private Label _discTitleLabel = null!;
    private Label _statsLabel = null!;
    private Label _traitsLabel = null!;
    private ProgressBar _realmBar = null!;
    private Label _realmInfoLabel = null!;
    private Button _cultivateBtn = null!;
    private Button _breakthroughBtn = null!;
    private Label _injuryStateLabel = null!;
    private Button _treatBtn = null!;

    private OptionButton _weaponOption = null!;
    private OptionButton _armorOption = null!;
    private Label _weaponCurLabel = null!;
    private Label _armorCurLabel = null!;
    private readonly List<string> _weaponInstanceIds = [];
    private readonly List<string> _armorInstanceIds = [];

    private VBoxContainer _learnedList = null!;
    private VBoxContainer _libraryList = null!;
    private RichTextLabel _logLabel = null!;

    public override void _Ready()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        BuildUi();
    }

    public void Initialize(
        GameCatalog battleCatalog,
        ProgressionCatalog progCatalog,
        DiscipleProgressionService service,
        CampaignEngine engine,
        GameState state)
    {
        _battleCatalog = battleCatalog;
        _progCatalog = progCatalog;
        _service = service;
        _engine = engine;
        _state = state;
        _selectedDiscipleId = state.Disciples.FirstOrDefault()?.Id ?? "";

        AppendLog($"[color=#E6B85C]已載入宗門【{state.Sect.Name}】（核心弟子 {state.Disciples.Count} 人、藏經閣秘籍 {state.Sect.UnlockedManualIds.Count} 本、倉庫裝備 {state.Sect.InventoryItems.Count} 件）。[/color]");
        RefreshAll();
    }

    private void BuildUi()
    {
        var columns = new HBoxContainer
        {
            AnchorsPreset = (int)LayoutPreset.FullRect,
            AnchorRight = 1,
            AnchorBottom = 1
        };
        columns.AddThemeConstantOverride("separation", 12);
        AddChild(columns);

        // Left column: resources + disciple roster
        var leftPanel = new PanelContainer { CustomMinimumSize = new Vector2(355, 0), SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddChild(leftPanel);
        var leftVBox = new VBoxContainer();
        leftVBox.AddThemeConstantOverride("separation", 8);
        leftPanel.AddChild(leftVBox);

        var leftHeaderRow = new HBoxContainer();
        leftHeaderRow.AddThemeConstantOverride("separation", 8);
        leftVBox.AddChild(leftHeaderRow);
        var leftTitle = new Label { Text = "核心弟子名冊", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        leftTitle.AddThemeFontSizeOverride("font_size", 18);
        leftTitle.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        leftHeaderRow.AddChild(leftTitle);
        var autoEquipBtn = ThemeHelper.CreateAccentButton("自動配裝", ThemeHelper.PlayerAccent, Color.FromHtml("#1D383A"), 12);
        autoEquipBtn.Pressed += () =>
        {
            var res = _service.AutoEquipAvailableItems(_state);
            AppendLog(res.Message);
            RefreshAll();
            StateChanged?.Invoke();
        };
        leftHeaderRow.AddChild(autoEquipBtn);

        _resourcesLabel = new Label
        {
            Text = "",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _resourcesLabel.AddThemeFontSizeOverride("font_size", 13);
        _resourcesLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        leftVBox.AddChild(_resourcesLabel);

        var leftScroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        leftVBox.AddChild(leftScroll);
        _discipleList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _discipleList.AddThemeConstantOverride("separation", 8);
        leftScroll.AddChild(_discipleList);

        // Center column: selected disciple details, realm, equipment, injury sandbox
        var centerPanel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddChild(centerPanel);
        var centerVBox = new VBoxContainer();
        centerVBox.AddThemeConstantOverride("separation", 10);
        centerPanel.AddChild(centerVBox);

        _discNameLabel = new Label { Text = "" };
        _discNameLabel.AddThemeFontSizeOverride("font_size", 24);
        _discNameLabel.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        centerVBox.AddChild(_discNameLabel);

        _discTitleLabel = new Label { Text = "" };
        _discTitleLabel.AddThemeFontSizeOverride("font_size", 14);
        _discTitleLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        centerVBox.AddChild(_discTitleLabel);

        var statsBox = new PanelContainer();
        statsBox.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.BorderSubtle, 1, 8, 12));
        centerVBox.AddChild(statsBox);
        _statsLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _statsLabel.AddThemeFontSizeOverride("font_size", 15);
        statsBox.AddChild(_statsLabel);

        var traitBox = new PanelContainer();
        traitBox.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.PlayerAccent, 1, 8, 12));
        centerVBox.AddChild(traitBox);
        _traitsLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _traitsLabel.AddThemeFontSizeOverride("font_size", 13);
        traitBox.AddChild(_traitsLabel);

        // Realm breakthrough section
        var realmPanel = new PanelContainer();
        realmPanel.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.GoldAccent, 1, 8, 12));
        centerVBox.AddChild(realmPanel);
        var realmVBox = new VBoxContainer();
        realmVBox.AddThemeConstantOverride("separation", 6);
        realmPanel.AddChild(realmVBox);

        _realmInfoLabel = new Label { Text = "" };
        _realmInfoLabel.AddThemeFontSizeOverride("font_size", 14);
        realmVBox.AddChild(_realmInfoLabel);

        _realmBar = ThemeHelper.CreateBar(ThemeHelper.GoldAccent, 14, 100);
        realmVBox.AddChild(_realmBar);

        var realmBtns = new HBoxContainer();
        realmBtns.AddThemeConstantOverride("separation", 10);
        realmVBox.AddChild(realmBtns);

        _cultivateBtn = ThemeHelper.CreateAccentButton("掌門指點 (-60銀 → +55修為)", ThemeHelper.PlayerAccent, Color.FromHtml("#1D383A"), 14);
        _cultivateBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _cultivateBtn.Pressed += () => ExecuteCampaignAction(_engine.CoachDiscipleRealm(_state, _selectedDiscipleId));
        realmBtns.AddChild(_cultivateBtn);

        _breakthroughBtn = ThemeHelper.CreateAccentButton("境界突破", ThemeHelper.GoldAccent, Color.FromHtml("#3C311D"), 14);
        _breakthroughBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _breakthroughBtn.Pressed += () => ExecuteAction(_service.AttemptBreakthrough(_state, _selectedDiscipleId));
        realmBtns.AddChild(_breakthroughBtn);

        // Equipment section
        var eqPanel = new PanelContainer();
        eqPanel.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.BorderSubtle, 1, 8, 12));
        centerVBox.AddChild(eqPanel);
        var eqVBox = new VBoxContainer();
        eqVBox.AddThemeConstantOverride("separation", 8);
        eqPanel.AddChild(eqVBox);

        var eqTitle = new Label { Text = "裝備穿脫（倉庫守恆）" };
        eqTitle.AddThemeFontSizeOverride("font_size", 15);
        eqTitle.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        eqVBox.AddChild(eqTitle);

        _weaponCurLabel = new Label { Text = "兵器：無" };
        eqVBox.AddChild(_weaponCurLabel);
        var wRow = new HBoxContainer();
        wRow.AddThemeConstantOverride("separation", 6);
        eqVBox.AddChild(wRow);
        _weaponOption = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        wRow.AddChild(_weaponOption);
        var wEquip = new Button { Text = "裝備" };
        wEquip.Pressed += () =>
        {
            if (_weaponOption.Selected >= 0 && _weaponOption.Selected < _weaponInstanceIds.Count)
                ExecuteAction(_service.EquipItem(_state, _selectedDiscipleId, _weaponInstanceIds[_weaponOption.Selected]));
        };
        wRow.AddChild(wEquip);
        var wRemove = new Button { Text = "卸下" };
        wRemove.Pressed += () => ExecuteAction(_service.UnequipItem(_state, _selectedDiscipleId, EquipmentSlot.Weapon));
        wRow.AddChild(wRemove);

        _armorCurLabel = new Label { Text = "護甲：無" };
        eqVBox.AddChild(_armorCurLabel);
        var aRow = new HBoxContainer();
        aRow.AddThemeConstantOverride("separation", 6);
        eqVBox.AddChild(aRow);
        _armorOption = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        aRow.AddChild(_armorOption);
        var aEquip = new Button { Text = "裝備" };
        aEquip.Pressed += () =>
        {
            if (_armorOption.Selected >= 0 && _armorOption.Selected < _armorInstanceIds.Count)
                ExecuteAction(_service.EquipItem(_state, _selectedDiscipleId, _armorInstanceIds[_armorOption.Selected]));
        };
        aRow.AddChild(aEquip);
        var aRemove = new Button { Text = "卸下" };
        aRemove.Pressed += () => ExecuteAction(_service.UnequipItem(_state, _selectedDiscipleId, EquipmentSlot.Armor));
        aRow.AddChild(aRemove);

        // Injury treatment bar (clean production UI, no debug simulation buttons)
        var injRow = new HBoxContainer();
        injRow.AddThemeConstantOverride("separation", 10);
        centerVBox.AddChild(injRow);
        _injuryStateLabel = new Label { Text = "傷勢狀態：健康", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _injuryStateLabel.AddThemeFontSizeOverride("font_size", 14);
        _injuryStateLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        injRow.AddChild(_injuryStateLabel);

        _treatBtn = ThemeHelper.CreateAccentButton("目前健康", ThemeHelper.GoldAccent, Color.FromHtml("#3A311E"), 13);
        _treatBtn.Disabled = true;
        _treatBtn.Pressed += () => TreatRequested?.Invoke(_selectedDiscipleId);
        injRow.AddChild(_treatBtn);

        // Right column: Martial Arts mastery + Library + log
        var rightPanel = new PanelContainer { CustomMinimumSize = new Vector2(540, 0), SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddChild(rightPanel);
        var rightVBox = new VBoxContainer();
        rightVBox.AddThemeConstantOverride("separation", 8);
        rightPanel.AddChild(rightVBox);

        var learnedTitle = new Label { Text = "已習得武學（1～5 層熟練度）" };
        learnedTitle.AddThemeFontSizeOverride("font_size", 16);
        learnedTitle.AddThemeColorOverride("font_color", ThemeHelper.PlayerAccent);
        rightVBox.AddChild(learnedTitle);

        var learnedScroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.4f };
        rightVBox.AddChild(learnedScroll);
        _learnedList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _learnedList.AddThemeConstantOverride("separation", 6);
        learnedScroll.AddChild(_learnedList);

        var libTitle = new Label { Text = "藏經閣可修習秘籍" };
        libTitle.AddThemeFontSizeOverride("font_size", 15);
        libTitle.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        rightVBox.AddChild(libTitle);

        var libScroll = new ScrollContainer { CustomMinimumSize = new Vector2(0, 195), SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 0.85f };
        rightVBox.AddChild(libScroll);
        _libraryList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _libraryList.AddThemeConstantOverride("separation", 6);
        libScroll.AddChild(_libraryList);

        _logLabel = new RichTextLabel
        {
            BbcodeEnabled = true,
            ScrollFollowing = true,
            CustomMinimumSize = new Vector2(0, 120)
        };
        var logBox = new PanelContainer();
        logBox.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#14171D"), ThemeHelper.BorderSubtle, 1, 6, 8));
        logBox.AddChild(_logLabel);
        rightVBox.AddChild(logBox);
    }

    private void ExecuteAction(ProgressionActionResult result)
    {
        if (!result.Success)
        {
            AppendLog($"[color=#E05A5A]• {result.Message}[/color]");
            return;
        }

        foreach (var evt in result.Events)
        {
            var color = evt is RealmBreakthroughEvent or SkillTierUnlockedEvent ? "#E6B85C" : "#9AE6B4";
            AppendLog($"[color={color}]• {evt.Message}[/color]");
        }
        RefreshAll();
        StateChanged?.Invoke();
    }

    private void ExecuteCampaignAction(CampaignActionResult result)
    {
        var color = result.Success ? "#9AE6B4" : "#E05A5A";
        AppendLog($"[color={color}]• {result.Message}[/color]");
        if (!result.Success) return;
        RefreshAll();
        StateChanged?.Invoke();
    }

    public void BindState(GameState state)
    {
        _state = state;
        if (!_state.Disciples.Any(d => d.Id == _selectedDiscipleId))
        {
            _selectedDiscipleId = _state.Disciples.FirstOrDefault()?.Id ?? "";
        }
        RefreshAll();
    }

    public void AppendExternalLog(string text)
    {
        AppendLog($"[color=#E6B85C]• {text}[/color]");
        RefreshAll();
    }

    public void RefreshAll()
    {
        if (_state is null) return;

        var res = _state.Sect.Resources;
        _resourcesLabel.Text =
            $"宗門：{ _state.Sect.Name }  |  破境丹：{res.BreakthroughPills} 顆\n" +
            $"藏經閣：{ _state.Sect.UnlockedManualIds.Count } 本  |  倉庫裝備：{ _state.Sect.InventoryItems.Count } 件";

        ClearChildren(_discipleList);
        foreach (var d in _state.Disciples)
        {
            var eff = _service.ComputeEffectiveStats(d);
            var realm = _progCatalog.GetRealm(d.RealmId);
            var selected = d.Id == _selectedDiscipleId;

            var isReady = _service.IsBreakthroughReady(_state, d);
            var realmProgress = realm.NextRealmId is null
                ? "巔峰"
                : $"修為 {d.RealmExp}/{realm.RequiredExpToNext}";
            var readyTag = isReady ? "  ✦可破境" : "";

            var card = new Button
            {
                Text = $"{d.Name}  [{realm.Name}]{readyTag}\n{realmProgress} | 戰力 {eff.CombatPowerScore} | {DiscipleProgressionService.GetInjuryDisplayName(d.InjuryStatus)} | 潛質 {d.Potential:F2}",
                Alignment = HorizontalAlignment.Left
            };
            card.AddThemeStyleboxOverride("normal", ThemeHelper.MakeBox(
                selected ? Color.FromHtml("#2B3445") : ThemeHelper.PanelAlt,
                (selected || isReady) ? ThemeHelper.GoldAccent : ThemeHelper.BorderSubtle,
                (selected || isReady) ? 2 : 1, 6, 8));
            var id = d.Id;
            card.Pressed += () =>
            {
                _selectedDiscipleId = id;
                RefreshAll();
            };
            _discipleList.AddChild(card);
        }

        var disc = _state.Disciples.FirstOrDefault(d => d.Id == _selectedDiscipleId);
        if (disc is null) return;

        var stats = _service.ComputeEffectiveStats(disc);
        var curRealm = _progCatalog.GetRealm(disc.RealmId);
        _discNameLabel.Text = $"{disc.Name}  [{curRealm.Name}]  戰力 {stats.CombatPowerScore}";
        _discTitleLabel.Text = $"{disc.Title}  |  潛質 {disc.Potential:F2}x  |  狀態：{DiscipleProgressionService.GetInjuryDisplayName(disc.InjuryStatus)}" +
                               (disc.InjuryDecadesLeft > 0 ? $"（餘 {disc.InjuryDecadesLeft} 旬）" : "");

        var isInjured = disc.InjuryStatus is InjuryStatus.LightInjury or InjuryStatus.SevereInjury;
        _injuryStateLabel.Text = isInjured
            ? $"傷勢狀態：{DiscipleProgressionService.GetInjuryDisplayName(disc.InjuryStatus)}（餘 {disc.InjuryDecadesLeft} 旬；可排程休養或醫館急診）"
            : "傷勢狀態：健康（戰力發揮 100%）";
        _injuryStateLabel.AddThemeColorOverride("font_color", isInjured ? ThemeHelper.BleedRed : Color.FromHtml("#9AE6B4"));
        _treatBtn.Disabled = !isInjured;
        _treatBtn.Text = isInjured ? "醫館急診 (-8藥)" : "目前健康";

        _statsLabel.Text =
            $"氣血 {stats.MaxHp:F0}    攻擊 {stats.Atk:F1}    防禦 {stats.Def:F1}\n" +
            $"身法 {stats.Speed:F1}    韌性 {stats.MaxGuard:F0}    真氣上限 {stats.MaxQi:F0}\n" +
            $"傷勢倍率 {(stats.InjuryMultiplier * 100):F0}%    武學倍率 外{stats.ActiveSkillPowerMult:F2}x / 內{stats.InternalPowerMult:F2}x / 心{stats.PassivePowerMult:F2}x";

        var traitLines = disc.TraitIds.Select(tid =>
        {
            var t = _progCatalog.GetTrait(tid);
            return $"• 【{t.Name} ({t.Category})】{t.Description}";
        });
        _traitsLabel.Text = "先天特質：\n" + string.Join("\n", traitLines);

        if (curRealm.NextRealmId is null)
        {
            _realmInfoLabel.Text = $"境界：{curRealm.Name}（已達巔峰）";
            _realmBar.MaxValue = 1;
            _realmBar.Value = 1;
            _breakthroughBtn.Disabled = true;
            _breakthroughBtn.Text = "已達巔峰";
        }
        else
        {
            var next = _progCatalog.GetRealm(curRealm.NextRealmId);
            _realmInfoLabel.Text = $"修為 {disc.RealmExp} / {curRealm.RequiredExpToNext} → 下一境【{next.Name}】（需破境丹 {curRealm.RequiredPillsToNext} 顆）";
            _realmBar.MaxValue = Math.Max(1, curRealm.RequiredExpToNext);
            _realmBar.Value = Math.Min(curRealm.RequiredExpToNext, disc.RealmExp);
            _breakthroughBtn.Disabled = disc.InjuryStatus == InjuryStatus.SevereInjury
                                        || disc.RealmExp < curRealm.RequiredExpToNext
                                        || _state.Sect.Resources.BreakthroughPills < curRealm.RequiredPillsToNext;
            _breakthroughBtn.Text = disc.InjuryStatus == InjuryStatus.SevereInjury ? "重傷禁止突破" : "境界突破";
        }

        // Equipment dropdowns
        _weaponCurLabel.Text = disc.WeaponInstance is null
            ? "兵器：未裝備"
            : $"兵器：{_service.GetItemDisplayName(disc.WeaponInstance)} [{_service.GetItemRarity(disc.WeaponInstance)}]  {_service.GetItemStatSummary(disc.WeaponInstance)}";
        _armorCurLabel.Text = disc.ArmorInstance is null
            ? "護甲：未裝備"
            : $"護甲：{_service.GetItemDisplayName(disc.ArmorInstance)} [{_service.GetItemRarity(disc.ArmorInstance)}]  {_service.GetItemStatSummary(disc.ArmorInstance)}";

        _weaponOption.Clear();
        _weaponInstanceIds.Clear();
        _armorOption.Clear();
        _armorInstanceIds.Clear();
        foreach (var item in _state.Sect.InventoryItems)
        {
            var def = _progCatalog.GetEquipment(item.EquipmentDefId);
            var itemName = _service.GetItemDisplayName(item);
            var rarity = _service.GetItemRarity(item);
            var statSummary = _service.GetItemStatSummary(item);
            if (def.Slot == EquipmentSlot.Weapon)
            {
                var deltaSummary = _service.GetItemDeltaSummary(item, disc.WeaponInstance);
                _weaponOption.AddItem($"{itemName} [{rarity}] ({statSummary} | {deltaSummary})");
                _weaponInstanceIds.Add(item.InstanceId);
            }
            else
            {
                var deltaSummary = _service.GetItemDeltaSummary(item, disc.ArmorInstance);
                _armorOption.AddItem($"{itemName} [{rarity}] ({statSummary} | {deltaSummary})");
                _armorInstanceIds.Add(item.InstanceId);
            }
        }

        // Learned skills
        ClearChildren(_learnedList);
        foreach (var mastery in disc.LearnedSkills.Values.OrderBy(m => m.SkillId))
        {
            _service.TryGetSkillInfo(mastery.SkillId, out var sName, out var slot);
            var tierDef = _progCatalog.GetMasteryTier(mastery.Level);
            var isEquipped = disc.Loadout.ActiveSkillId == mastery.SkillId
                             || disc.Loadout.InternalArtId == mastery.SkillId
                             || disc.Loadout.PassiveRuleId == mastery.SkillId;
            var box = new PanelContainer();
            box.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(
                ThemeHelper.PanelAlt,
                isEquipped ? ThemeHelper.PlayerAccent : ThemeHelper.BorderSubtle,
                isEquipped ? 2 : 1, 6, 8));
            var v = new VBoxContainer();
            v.AddThemeConstantOverride("separation", 4);
            box.AddChild(v);

            var top = new HBoxContainer();
            v.AddChild(top);
            var title = new Label
            {
                Text = $"[{DiscipleProgressionService.GetSlotDisplayName(slot)}] {sName}  第 {mastery.Level}/5 層（{tierDef.TierTitle}）" +
                       (isEquipped ? " ★出戰" : "") + (tierDef.EnablesFusion ? " ✦可自創" : ""),
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            title.AddThemeFontSizeOverride("font_size", 14);
            top.AddChild(title);

            var trainBtn = new Button { Text = "陪練 (-45銀)", Disabled = mastery.Level >= _progCatalog.MaxMasteryLevel };
            var sid = mastery.SkillId;
            trainBtn.Pressed += () => ExecuteCampaignAction(_engine.CoachDiscipleSkill(_state, _selectedDiscipleId, sid));
            top.AddChild(trainBtn);

            if (!isEquipped)
            {
                var eqBtn = new Button { Text = "出戰" };
                eqBtn.Pressed += () => ExecuteAction(_service.EquipSkill(_state, _selectedDiscipleId, slot, sid));
                top.AddChild(eqBtn);
            }

            var bar = ThemeHelper.CreateBar(tierDef.EnablesFusion ? ThemeHelper.GoldAccent : ThemeHelper.QiCyan, 8, Math.Max(1, tierDef.ExpToNext));
            bar.Value = tierDef.ExpToNext <= 0 ? 1 : mastery.Exp;
            v.AddChild(bar);

            var bonus = _progCatalog.TryGetSkillTierBonus(mastery.SkillId);
            if (bonus is not null)
            {
                var bLbl = new Label
                {
                    Text = mastery.Level >= 5 ? $"✓ {bonus.Tier5Summary}" :
                           mastery.Level >= 3 ? $"✓ {bonus.Tier3Summary}  |  5層：{bonus.Tier5Summary}" :
                           $"3層：{bonus.Tier3Summary}",
                    AutowrapMode = TextServer.AutowrapMode.WordSmart
                };
                bLbl.AddThemeFontSizeOverride("font_size", 11);
                bLbl.AddThemeColorOverride("font_color", mastery.Level >= 3 ? ThemeHelper.GoldAccent : ThemeHelper.TextMuted);
                v.AddChild(bLbl);
            }

            _learnedList.AddChild(box);
        }

        // Unlearned manuals in Sect Library
        ClearChildren(_libraryList);
        foreach (var manualId in _state.Sect.UnlockedManualIds.Where(id => !disc.LearnedSkills.ContainsKey(id)))
        {
            _service.TryGetSkillInfo(manualId, out var sName, out var slot);
            var card = new PanelContainer();
            card.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(ThemeHelper.PanelAlt, ThemeHelper.BorderSubtle, 1, 6, 8));
            var v = new VBoxContainer();
            v.AddThemeConstantOverride("separation", 4);
            card.AddChild(v);

            var top = new HBoxContainer();
            top.AddThemeConstantOverride("separation", 8);
            v.AddChild(top);
            var lbl = new Label
            {
                Text = $"[{DiscipleProgressionService.GetSlotDisplayName(slot)}] {sName}",
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            lbl.AddThemeFontSizeOverride("font_size", 14);
            top.AddChild(lbl);
            var learnBtn = new Button { Text = "修習", CustomMinimumSize = new Vector2(68, 0) };
            var mid = manualId;
            learnBtn.Pressed += () => ExecuteAction(_service.LearnSkill(_state, _selectedDiscipleId, mid));
            top.AddChild(learnBtn);

            var detailLbl = new Label
            {
                Text = _service.GetSkillPreviewText(manualId),
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            detailLbl.AddThemeFontSizeOverride("font_size", 11);
            detailLbl.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
            v.AddChild(detailLbl);

            _libraryList.AddChild(card);
        }
    }

    private void AppendLog(string bbcodeLine)
    {
        _logLabel.AppendText(bbcodeLine + "\n");
    }

    private static void ClearChildren(Node parent)
    {
        foreach (var child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }
}
