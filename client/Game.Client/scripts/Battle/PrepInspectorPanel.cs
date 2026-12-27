using Godot;
using JiaHu.Core.Battle;
using JiaHu.Core.Models;
using JiaHu.Core.Progression;

namespace JiaHu.Client;

public partial class PrepInspectorPanel : PanelContainer
{
    public event Action? AssignmentChanged;
    public event Action<string>? CampaignSwapRequested;

    private Label _titleLabel = null!;
    private Label _subLabel = null!;
    private VBoxContainer _editBox = null!;
    private OptionButton _roleOption = null!;
    private OptionButton _tacticOption = null!;
    private OptionButton _activeOption = null!;
    private OptionButton _internalOption = null!;
    private OptionButton _passiveOption = null!;
    private VBoxContainer _swapBox = null!;
    private OptionButton _swapOption = null!;
    private readonly List<string> _swapCandidateIds = [];
    private PanelContainer _openingTargetPanel = null!;
    private Label _openingTargetLabel = null!;
    private Label _descLabel = null!;
    private PanelContainer _warningPanel = null!;
    private Label _warningLabel = null!;

    private GameCatalog? _catalog;
    private SlotAssignment? _currentSlot;
    private IReadOnlyList<SlotAssignment>? _teamSlots;
    private IReadOnlyList<SlotAssignment>? _enemySlots;
    private IReadOnlyDictionary<string, string>? _playerNameOverrides;
    private bool _isReadOnly;
    private readonly List<string> _activeIds = [];
    private readonly List<string> _internalIds = [];
    private readonly List<string> _passiveIds = [];
    private bool _isBinding;

    public override void _Ready()
    {
        SizeFlagsVertical = SizeFlags.ExpandFill;

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        AddChild(scroll);

        var root = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(root);

        _titleLabel = new Label { Text = "點選弟子編輯配招" };
        _titleLabel.AddThemeFontSizeOverride("font_size", 18);
        _titleLabel.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        root.AddChild(_titleLabel);

        _subLabel = new Label
        {
            Text = "點選我方任意格子可選取或換位；點選敵方格子可偵查對手配招。",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _subLabel.AddThemeFontSizeOverride("font_size", 13);
        _subLabel.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        root.AddChild(_subLabel);

        // Elevated Warning Banner right below subtitle so broken loadouts stand out immediately
        _warningPanel = new PanelContainer { Visible = false };
        _warningPanel.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#2F2116"), ThemeHelper.WarnAmber, 2, 6, 8));
        _warningLabel = new Label
        {
            Text = "",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _warningLabel.AddThemeFontSizeOverride("font_size", 12);
        _warningLabel.AddThemeColorOverride("font_color", ThemeHelper.WarnAmber);
        _warningPanel.AddChild(_warningLabel);
        root.AddChild(_warningPanel);

        _editBox = new VBoxContainer();
        _editBox.AddThemeConstantOverride("separation", 6);
        root.AddChild(_editBox);

        _roleOption = AddDropdown("職責定位", idx =>
        {
            if (_isBinding || _currentSlot is null) return;
            _currentSlot.Role = (RoleTemplate)idx;
            UpdateDescription();
            AssignmentChanged?.Invoke();
        });
        foreach (RoleTemplate r in Enum.GetValues<RoleTemplate>())
        {
            _roleOption.AddItem(BattleSimulation.GetRoleDisplayName(r));
        }

        _tacticOption = AddDropdown("戰術指令（出招優先級）", idx =>
        {
            if (_isBinding || _currentSlot is null) return;
            _currentSlot.Tactic = (TacticCondition)idx;
            UpdateDescription();
            AssignmentChanged?.Invoke();
        });
        foreach (TacticCondition t in Enum.GetValues<TacticCondition>())
        {
            _tacticOption.AddItem(BattleSimulation.GetTacticDisplayName(t));
        }

        _activeOption = AddDropdown("外功（主動招式）", idx =>
        {
            if (_isBinding || _currentSlot is null || idx < 0 || idx >= _activeIds.Count) return;
            _currentSlot.ActiveSkillId = _activeIds[(int)idx];
            UpdateDescription();
            AssignmentChanged?.Invoke();
        });

        _internalOption = AddDropdown("內功（屬性與運轉）", idx =>
        {
            if (_isBinding || _currentSlot is null || idx < 0 || idx >= _internalIds.Count) return;
            _currentSlot.InternalArtId = _internalIds[(int)idx];
            UpdateDescription();
            AssignmentChanged?.Invoke();
        });

        _passiveOption = AddDropdown("心法（條件觸發）", idx =>
        {
            if (_isBinding || _currentSlot is null || idx < 0 || idx >= _passiveIds.Count) return;
            _currentSlot.PassiveRuleId = _passiveIds[(int)idx];
            UpdateDescription();
            AssignmentChanged?.Invoke();
        });

        _openingTargetPanel = new PanelContainer { Visible = false };
        _openingTargetPanel.AddThemeStyleboxOverride("panel", ThemeHelper.MakeBox(Color.FromHtml("#162530"), ThemeHelper.QiCyan, 1, 6, 7));
        _openingTargetLabel = new Label
        {
            Text = "",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _openingTargetLabel.AddThemeFontSizeOverride("font_size", 12);
        _openingTargetLabel.AddThemeColorOverride("font_color", ThemeHelper.QiCyan);
        _openingTargetPanel.AddChild(_openingTargetLabel);
        root.AddChild(_openingTargetPanel);

        _descLabel = new Label
        {
            Text = "",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _descLabel.AddThemeFontSizeOverride("font_size", 12);
        root.AddChild(_descLabel);

        _swapBox = new VBoxContainer { Visible = false };
        _swapBox.AddThemeConstantOverride("separation", 6);
        root.AddChild(_swapBox);
        var swapLbl = new Label { Text = "替換出戰弟子（實戰自由點將）" };
        swapLbl.AddThemeFontSizeOverride("font_size", 13);
        swapLbl.AddThemeColorOverride("font_color", ThemeHelper.GoldAccent);
        _swapBox.AddChild(swapLbl);
        var swapRow = new HBoxContainer();
        swapRow.AddThemeConstantOverride("separation", 6);
        _swapBox.AddChild(swapRow);
        _swapOption = new OptionButton
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        swapRow.AddChild(_swapOption);
        var swapBtn = new Button { Text = "替換" };
        swapBtn.Pressed += () =>
        {
            if (_swapOption.Selected >= 0 && _swapOption.Selected < _swapCandidateIds.Count)
                CampaignSwapRequested?.Invoke(_swapCandidateIds[_swapOption.Selected]);
        };
        swapRow.AddChild(swapBtn);
    }

    public void SetSwapCandidates(IReadOnlyList<(string Id, string Label)> candidates)
    {
        _swapOption.Clear();
        _swapCandidateIds.Clear();
        foreach (var (id, lbl) in candidates)
        {
            _swapOption.AddItem(lbl);
            _swapCandidateIds.Add(id);
        }
        _swapBox.Visible = candidates.Count > 0;
    }

    public void SetCatalog(GameCatalog catalog)
    {
        _catalog = catalog;
        BindFullCatalogSkills();
    }

    public void SetTeamSlots(IReadOnlyList<SlotAssignment> slots)
    {
        _teamSlots = slots;
    }

    public void SetPrepContext(
        IReadOnlyList<SlotAssignment> playerSlots,
        IReadOnlyList<SlotAssignment> enemySlots,
        IReadOnlyDictionary<string, string>? playerNameOverrides = null)
    {
        _teamSlots = playerSlots;
        _enemySlots = enemySlots;
        _playerNameOverrides = playerNameOverrides;
        if (_currentSlot is not null)
        {
            UpdateDescription();
        }
    }

    private void BindFullCatalogSkills()
    {
        if (_catalog is null) return;
        _isBinding = true;

        _activeOption.Clear();
        _activeIds.Clear();
        foreach (var s in _catalog.ActiveSkills)
        {
            _activeOption.AddItem($"[{DiscipleProgressionService.GetMartialTierDisplayName(s.Tier)}] {s.Name}");
            _activeIds.Add(s.Id);
        }

        _internalOption.Clear();
        _internalIds.Clear();
        foreach (var s in _catalog.InternalArts)
        {
            _internalOption.AddItem($"[{DiscipleProgressionService.GetMartialTierDisplayName(s.Tier)}] {s.Name}");
            _internalIds.Add(s.Id);
        }

        _passiveOption.Clear();
        _passiveIds.Clear();
        foreach (var s in _catalog.PassiveRules)
        {
            _passiveOption.AddItem($"[{DiscipleProgressionService.GetMartialTierDisplayName(s.Tier)}] {s.Name}");
            _passiveIds.Add(s.Id);
        }

        _isBinding = false;
    }

    public void InspectCampaignDisciple(DiscipleState disc, SlotAssignment slot, IReadOnlyList<SlotAssignment>? teamSlots = null)
    {
        if (_catalog is null) return;
        _currentSlot = slot;
        _isReadOnly = false;
        if (teamSlots is not null) _teamSlots = teamSlots;
        _titleLabel.Text = $"【戰前配招】{disc.Name}";
        _subLabel.Text = $"{disc.Title}（僅顯示已習得武學；可自由調整戰術與陣位）";
        _editBox.Visible = true;
        _isBinding = true;

        _activeOption.Clear();
        _activeIds.Clear();
        foreach (var s in _catalog.ActiveSkills.Where(x => disc.LearnedSkills.ContainsKey(x.Id) || x.Id == slot.ActiveSkillId))
        {
            var lv = disc.LearnedSkills.GetValueOrDefault(s.Id)?.Level ?? 1;
            _activeOption.AddItem($"[{DiscipleProgressionService.GetMartialTierDisplayName(s.Tier)}] {s.Name} (Lv.{lv})");
            _activeIds.Add(s.Id);
        }

        _internalOption.Clear();
        _internalIds.Clear();
        foreach (var s in _catalog.InternalArts.Where(x => disc.LearnedSkills.ContainsKey(x.Id) || x.Id == slot.InternalArtId))
        {
            var lv = disc.LearnedSkills.GetValueOrDefault(s.Id)?.Level ?? 1;
            _internalOption.AddItem($"[{DiscipleProgressionService.GetMartialTierDisplayName(s.Tier)}] {s.Name} (Lv.{lv})");
            _internalIds.Add(s.Id);
        }

        _passiveOption.Clear();
        _passiveIds.Clear();
        foreach (var s in _catalog.PassiveRules.Where(x => disc.LearnedSkills.ContainsKey(x.Id) || x.Id == slot.PassiveRuleId))
        {
            var lv = disc.LearnedSkills.GetValueOrDefault(s.Id)?.Level ?? 1;
            _passiveOption.AddItem($"[{DiscipleProgressionService.GetMartialTierDisplayName(s.Tier)}] {s.Name} (Lv.{lv})");
            _passiveIds.Add(s.Id);
        }

        _roleOption.Selected = (int)slot.Role;
        _tacticOption.Selected = (int)slot.Tactic;
        _activeOption.Selected = Math.Max(0, _activeIds.IndexOf(slot.ActiveSkillId));
        _internalOption.Selected = Math.Max(0, _internalIds.IndexOf(slot.InternalArtId));
        _passiveOption.Selected = Math.Max(0, _passiveIds.IndexOf(slot.PassiveRuleId));

        _roleOption.Disabled = false;
        _tacticOption.Disabled = false;
        _activeOption.Disabled = _activeIds.Count <= 1;
        _internalOption.Disabled = _internalIds.Count <= 1;
        _passiveOption.Disabled = _passiveIds.Count <= 1;

        _isBinding = false;
        UpdateDescription();
    }

    public void InspectSlot(SlotAssignment? slot, bool readOnly, IReadOnlyList<SlotAssignment>? teamSlots = null)
    {
        if (_catalog is null || slot is null)
        {
            _currentSlot = null;
            _isReadOnly = readOnly;
            _titleLabel.Text = "點選弟子查看／編輯";
            _subLabel.Text = "點選我方任意格子可選取或換位；點選敵方格子可偵查對手配方。";
            _editBox.Visible = false;
            _descLabel.Text = "";
            _openingTargetPanel.Visible = false;
            _warningPanel.Visible = false;
            return;
        }

        BindFullCatalogSkills();
        _currentSlot = slot;
        _isReadOnly = readOnly;
        if (teamSlots is not null) _teamSlots = teamSlots;
        var disc = _catalog.GetDisciple(slot.DiscipleId);
        _titleLabel.Text = readOnly ? $"【敵方偵查】{disc.Name}" : $"【我方編輯】{disc.Name}";
        _subLabel.Text = readOnly ? disc.Title : $"{disc.Title}（再次點選他格即可換位）";

        _editBox.Visible = true;
        _isBinding = true;

        _roleOption.Selected = (int)slot.Role;
        _tacticOption.Selected = (int)slot.Tactic;
        _activeOption.Selected = _activeIds.IndexOf(slot.ActiveSkillId);
        _internalOption.Selected = _internalIds.IndexOf(slot.InternalArtId);
        _passiveOption.Selected = _passiveIds.IndexOf(slot.PassiveRuleId);

        _roleOption.Disabled = readOnly;
        _tacticOption.Disabled = readOnly;
        _activeOption.Disabled = readOnly;
        _internalOption.Disabled = readOnly;
        _passiveOption.Disabled = readOnly;

        _isBinding = false;
        UpdateDescription();
    }

    private void UpdateDescription()
    {
        if (_catalog is null || _currentSlot is null)
        {
            _descLabel.Text = "";
            _openingTargetPanel.Visible = false;
            _warningPanel.Visible = false;
            return;
        }

        var act = _catalog.GetActiveSkill(_currentSlot.ActiveSkillId);
        var art = _catalog.GetInternalArt(_currentSlot.InternalArtId);
        var pas = _catalog.GetPassiveRule(_currentSlot.PassiveRuleId);
        var tacticName = BattleSimulation.GetTacticDisplayName(_currentSlot.Tactic);
        var tacticSummary = BattleSimulation.GetTacticEffectSummary(_currentSlot.Tactic);
        var openingLine = BuildOpeningTargetLine(act);
        if (openingLine.Length > 0)
        {
            _openingTargetLabel.Text = $"⚔ {openingLine}";
            _openingTargetPanel.Visible = true;
        }
        else
        {
            _openingTargetPanel.Visible = false;
        }

        _descLabel.Text =
            $"• 戰術：{tacticName} — {tacticSummary}\n\n" +
            $"• 外功 [{DiscipleProgressionService.GetMartialTierDisplayName(act.Tier)}]：{act.Description}\n  (耗氣 {(int)act.QiCost} / CD {act.CooldownSeconds:F1}s)\n\n" +
            $"• 內功 [{DiscipleProgressionService.GetMartialTierDisplayName(art.Tier)}]：{art.Description}\n  (回氣 {art.QiPerSecond:F1}/s)\n\n" +
            $"• 心法 [{DiscipleProgressionService.GetMartialTierDisplayName(pas.Tier)}]：{pas.Description}\n  (CD {pas.CooldownSeconds:F1}s)";

        if (!_isReadOnly && _teamSlots is not null)
        {
            var warnings = BattleInsightAnalyzer.AnalyzeSlotWarnings(_catalog, _currentSlot, _teamSlots);
            if (warnings.Count > 0)
            {
                _warningLabel.Text = "⚠ 配招提醒：\n" + string.Join("\n", warnings.Select(w => $"• {w}"));
                _warningPanel.Visible = true;
                return;
            }
        }

        _warningLabel.Text = "";
        _warningPanel.Visible = false;
    }

    private string BuildOpeningTargetLine(ActiveSkillDef act)
    {
        if (_catalog is null || _currentSlot is null || _teamSlots is null || _enemySlots is null)
            return string.Empty;

        var side = _isReadOnly ? TeamSide.Enemy : TeamSide.Player;
        var attackerKey = TargetSelector.MakeSlotKey(side, _currentSlot.Row, _currentSlot.Col);
        var previews = TargetSelector.ComputeOpeningTargetPreviews(_catalog, _teamSlots, _enemySlots, _playerNameOverrides);
        var preview = previews.FirstOrDefault(p => p.AttackerKey == attackerKey);
        if (preview is null) return string.Empty;

        var tag = preview.IsTargetingBackline
            ? (preview.IsCoveredByFrontline ? "（後排·有擋護）" : "（後排·無援護!）")
            : "（前排）";
        var aoeNote = act.TargetRule switch
        {
            TargetRule.AllEnemies => "；外功保留全體群傷",
            TargetRule.EnemyRow when _currentSlot.Tactic == TacticCondition.PreferBackline => "；整排外功改掃後排",
            TargetRule.EnemyRow => "；外功保留整排群傷",
            _ => ""
        };
        return $"開戰首攻目標：{preview.PrimaryTargetName}{tag}{aoeNote}";
    }

    private OptionButton AddDropdown(string label, Action<long> onSelected)
    {
        var lbl = new Label { Text = label };
        lbl.AddThemeFontSizeOverride("font_size", 13);
        lbl.AddThemeColorOverride("font_color", ThemeHelper.TextMuted);
        _editBox.AddChild(lbl);

        var opt = new OptionButton
        {
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        opt.ItemSelected += idx => onSelected(idx);
        _editBox.AddChild(opt);
        return opt;
    }
}
