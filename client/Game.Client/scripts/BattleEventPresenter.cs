using Godot;
using JiaHu.Core.Battle;
using JiaHu.Core.Models;

namespace JiaHu.Client;

public sealed class BattleEventPresenter(
    BattleFeedbackController feedback,
    BattleAudioSynth audio,
    Node2D fxLayer,
    RichTextLabel combatLog)
{
    public void PresentEvent(
        BattleEvent evt,
        BattleSimulation? sim,
        IReadOnlyDictionary<string, UnitCardView> cardMap,
        double speedMultiplier,
        bool animate,
        Action onSynergyTriggered)
    {
        switch (evt)
        {
            case UnitActedEvent acted when animate:
                PresentUnitActed(acted, cardMap, speedMultiplier);
                break;

            case DamageEvent dmg when animate:
                PresentDamage(dmg, sim, cardMap, speedMultiplier);
                break;

            case SynergyEvent syn:
                onSynergyTriggered();
                combatLog.AppendText($"[color=#E6B85C][{syn.TimeSeconds:F1}s] {syn.UnitName} 觸發【{syn.RuleName}】{syn.LabelText}[/color]\n");
                if (animate) PresentSynergy(syn, sim, cardMap, speedMultiplier);
                break;

            case GuardBrokenEvent gb:
                combatLog.AppendText($"[color=#F6AD55][{gb.TimeSeconds:F1}s] {gb.TargetName} 護體破韌！[/color]\n");
                if (animate && cardMap.TryGetValue(gb.TargetId, out var gbCard))
                {
                    gbCard.SpawnFloatingText("破韌!", ThemeHelper.GoldAccent, FloatingTextTier.KeyBanner);
                    gbCard.PlayGuardBreakShake(reducedMotion: feedback.ReducedMotion);
                    BattleVfxHelper.SpawnGuardBreakShatter(fxLayer, gbCard);
                    feedback.TriggerHitStop(0.09, speedMultiplier, allowExtendIfActive: true);
                    feedback.AddTrauma(0.72f);
                    feedback.TriggerZoomPunch(0.018f);
                    feedback.TriggerArenaFlash(ThemeHelper.GoldAccent, 0.20f, 0.24);
                    audio.Play(BattleSfxCue.GuardBreak, speedMultiplier);
                }
                break;

            case HealEvent heal when animate:
                if (cardMap.TryGetValue(heal.TargetUnitId, out var healCard))
                {
                    var tier = heal.Amount < 20 ? FloatingTextTier.Subtle : FloatingTextTier.Normal;
                    healCard.SpawnFloatingText($"+{(int)heal.Amount}", Color.FromHtml("#68D391"), tier);
                }
                break;

            case StanceChangedEvent st:
                combatLog.AppendText($"[color=#4FC3F7][{st.TimeSeconds:F1}s] 我方變陣：{st.DisplayName}[/color]\n");
                if (animate && st.Team == TeamSide.Player)
                    PresentStanceChanged(st.Stance, cardMap, speedMultiplier);
                break;

            case CommanderSkillEvent cs:
                combatLog.AppendText($"[color=#B794F4][{cs.TimeSeconds:F1}s] 掌門施展【{cs.SkillName}】！[/color]\n");
                if (animate) PresentCommanderSkill(cs, cardMap, speedMultiplier);
                break;

            case UnitDefeatedEvent def:
                combatLog.AppendText($"[color=#E05A5A][{def.TimeSeconds:F1}s] {def.UnitName} 重傷退場！[/color]\n");
                if (animate && cardMap.TryGetValue(def.UnitId, out var defCard))
                {
                    var burstCol = defCard.Team == TeamSide.Enemy ? ThemeHelper.GoldAccent : ThemeHelper.BleedRed;
                    BattleVfxHelper.SpawnDefeatBurst(fxLayer, defCard, burstCol);
                    feedback.TriggerHitStop(0.085, speedMultiplier, allowExtendIfActive: true);
                    feedback.AddTrauma(0.68f);
                    feedback.TriggerArenaFlash(burstCol, 0.16f, 0.20);
                    audio.Play(BattleSfxCue.Defeat, speedMultiplier);
                }
                break;
        }
    }

    public void PresentUltimateReady(double speedMultiplier)
    {
        audio.Play(BattleSfxCue.UltimateReady, speedMultiplier);
        feedback.ShowBattleCallout(
            "氣勢已滿！可施放掌門絕學 [R]萬劍歸宗 / [F]護山金鐘",
            ThemeHelper.GoldAccent,
            Color.FromHtml("#2B1F3A"),
            holdSeconds: 1.35);
    }

    private void PresentUnitActed(UnitActedEvent acted, IReadOnlyDictionary<string, UnitCardView> cardMap, double speed)
    {
        if (!cardMap.TryGetValue(acted.AttackerId, out var attackerCard)) return;
        attackerCard.PlayAttackLunge(acted.Team == TeamSide.Player, reducedMotion: feedback.ReducedMotion);
        if (acted.IsActiveSkill)
        {
            feedback.TriggerTier(FeedbackTier.Small, speed);
            audio.Play(BattleSfxCue.ActiveHit, speed);
            var fxColor = acted.Team == TeamSide.Player ? ThemeHelper.QiCyan : ThemeHelper.BleedRed;
            foreach (var tid in acted.TargetIds)
            {
                if (cardMap.TryGetValue(tid, out var tc))
                {
                    BattleVfxHelper.SpawnWuxiaArc(fxLayer, attackerCard, tc, fxColor);
                    BattleVfxHelper.SpawnImpactBurst(fxLayer, tc, fxColor, isGuardBreak: false);
                }
            }
        }
        else
        {
            audio.Play(BattleSfxCue.BasicHit, speed);
        }
    }

    private void PresentDamage(
        DamageEvent dmg,
        BattleSimulation? sim,
        IReadOnlyDictionary<string, UnitCardView> cardMap,
        double speed)
    {
        if (!cardMap.TryGetValue(dmg.TargetUnitId, out var targetCard)) return;

        var targetUnit = FindUnit(sim, dmg.TargetUnitId);
        var hpPct = targetUnit is { MaxHp: > 0 } ? dmg.Amount / targetUnit.MaxHp : 0.0;
        var isGuardBroken = targetUnit?.IsGuardBroken ?? false;
        var amt = (int)dmg.Amount;

        if (dmg.TagLabel == "護盾吸收")
        {
            targetCard.PlayElementalFlash(new Color(0.88f, 1.15f, 1.32f, 1f), heavy: false, feedback.ReducedMotion);
            targetCard.SpawnFloatingText($"盾擋 {amt}", Color.FromHtml("#90CDF4"), FloatingTextTier.Subtle);
            return;
        }

        if (dmg.TagLabel == "援護")
        {
            targetCard.PlayInterceptBrace(targetCard.Team == TeamSide.Player, feedback.ReducedMotion);
            BattleVfxHelper.SpawnInterceptShield(fxLayer, targetCard);
            targetCard.SpawnFloatingText($"援護 -{amt}", Color.FromHtml("#7CE8FF"), FloatingTextTier.Skill);
            feedback.TriggerTier(FeedbackTier.Small, speed);
            audio.Play(BattleSfxCue.InterceptClang, speed);
            return;
        }

        if (dmg.TagLabel is "毒爆" or "引爆" or "內傷")
        {
            var col = dmg.TagLabel switch
            {
                "毒爆" => Color.FromHtml("#68D391"),
                "內傷" => Color.FromHtml("#F687B3"),
                _ => Color.FromHtml("#FF5C5C")
            };
            targetCard.PlayElementalFlash(col.Lightened(0.35f), heavy: true, feedback.ReducedMotion);
            targetCard.SpawnFloatingText($"{dmg.TagLabel}! -{amt}", col, FloatingTextTier.HeavyCrit);
            return;
        }

        if (dmg.TagLabel == "掌門絕學")
        {
            var violet = Color.FromHtml("#D6BCFA");
            targetCard.PlayElementalFlash(new Color(1.38f, 1.05f, 1.65f, 1f), heavy: true, feedback.ReducedMotion);
            targetCard.SpawnFloatingText($"絕學 -{amt}", violet, FloatingTextTier.HeavyCrit);
            return;
        }

        if (dmg.TagLabel is "流血" or "毒煞")
        {
            var dotCol = dmg.TagLabel == "毒煞" ? Color.FromHtml("#68D391") : ThemeHelper.BleedRed;
            targetCard.PlayElementalFlash(dotCol.Lerp(Colors.White, 0.55f), heavy: false, feedback.ReducedMotion);
            targetCard.SpawnFloatingText($"{dmg.TagLabel} -{amt}", dotCol, FloatingTextTier.Subtle);
            return;
        }

        var isDirectHighTierSource = dmg.SourceCategory is "外功" or "心法" or "內功" or "連攜"
            || dmg.TagLabel is "連擊" or "反擊";
        if (isDirectHighTierSource && (isGuardBroken || hpPct >= 0.20 || dmg.Amount >= 150))
        {
            var text = isGuardBroken ? $"破韌重創 -{amt}" : $"重創 -{amt}";
            targetCard.PlayElementalFlash(new Color(1.50f, 0.85f, 0.55f, 1f), heavy: true, feedback.ReducedMotion);
            BattleVfxHelper.SpawnHeavyStrikeBurst(fxLayer, targetCard, Color.FromHtml("#FFD166"));
            targetCard.SpawnFloatingText(text, Color.FromHtml("#FFD166"), FloatingTextTier.HeavyCrit);
            feedback.TriggerHitStop(0.055, speed, allowExtendIfActive: false);
            feedback.AddTrauma(0.42f);
            audio.Play(BattleSfxCue.HeavyCrit, speed);
            return;
        }

        if (dmg.SourceCategory == "外功" || dmg.TagLabel is "連擊" or "反擊" or "反震")
        {
            targetCard.PlayHitFlash(heavy: false, reducedMotion: feedback.ReducedMotion);
            var col = dmg.TagLabel is "反擊" or "反震" ? ThemeHelper.GoldAccent : Color.FromHtml("#FFF3D1");
            var label = string.IsNullOrEmpty(dmg.TagLabel) ? $"-{amt}" : $"{dmg.TagLabel} -{amt}";
            targetCard.SpawnFloatingText(label, col, FloatingTextTier.Skill);
            feedback.AddTrauma(0.16f);
            return;
        }

        targetCard.PlayHitFlash(heavy: false, reducedMotion: feedback.ReducedMotion);
        var normalCol = targetCard.Team == TeamSide.Enemy ? Color.FromHtml("#FFF7E6") : Color.FromHtml("#FEB2B2");
        var normalLabel = string.IsNullOrEmpty(dmg.TagLabel) ? $"-{amt}" : $"{dmg.TagLabel} -{amt}";
        targetCard.SpawnFloatingText(normalLabel, normalCol, FloatingTextTier.Normal);
    }

    private void PresentSynergy(
        SynergyEvent syn,
        BattleSimulation? sim,
        IReadOnlyDictionary<string, UnitCardView> cardMap,
        double speed)
    {
        if (!cardMap.TryGetValue(syn.UnitId, out var synCard)) return;

        var targetCard = ResolveSynergyTarget(syn, synCard, sim, cardMap);
        if (syn.LabelText.Contains("引爆") || syn.LabelText.Contains("反噬"))
        {
            var col = syn.LabelText.Contains("萬毒") ? Color.FromHtml("#68D391")
                : (syn.LabelText.Contains("內傷") ? Color.FromHtml("#F687B3") : Color.FromHtml("#FF5C5C"));
            if (targetCard is not null) BattleVfxHelper.SpawnDetonationBurst(fxLayer, targetCard, col);
            else BattleVfxHelper.SpawnDetonationBurst(fxLayer, synCard, col);
            synCard.SpawnFloatingText(syn.LabelText, col, FloatingTextTier.KeyBanner);
            feedback.TriggerHitStop(0.075, speed, allowExtendIfActive: true);
            feedback.AddTrauma(0.58f);
            feedback.TriggerArenaFlash(col, 0.16f, 0.20);
            audio.Play(BattleSfxCue.Detonation, speed);
            return;
        }

        if (syn.LabelText.Contains("援護反擊"))
        {
            BattleVfxHelper.SpawnInterceptShield(fxLayer, synCard);
            if (targetCard is not null && targetCard != synCard)
            {
                BattleVfxHelper.SpawnWuxiaArc(fxLayer, synCard, targetCard, ThemeHelper.GoldAccent, isHeavy: true, isSynergy: true);
            }
            synCard.SpawnFloatingText(syn.LabelText, ThemeHelper.GoldAccent, FloatingTextTier.KeyBanner);
            feedback.TriggerHitStop(0.045, speed, allowExtendIfActive: false);
            feedback.AddTrauma(0.32f);
            audio.Play(BattleSfxCue.InterceptClang, speed);
            return;
        }

        synCard.SpawnFloatingText(syn.LabelText, ThemeHelper.GoldAccent, FloatingTextTier.KeyBanner);
        if (targetCard is not null && targetCard != synCard)
        {
            BattleVfxHelper.SpawnWuxiaArc(fxLayer, synCard, targetCard, ThemeHelper.GoldAccent, isSynergy: true);
        }
        feedback.AddTrauma(0.22f);
    }

    private void PresentStanceChanged(StanceType stance, IReadOnlyDictionary<string, UnitCardView> cardMap, double speed)
    {
        var (text, color, bg, cue) = stance switch
        {
            StanceType.Assault => ("鋒矢強攻 · 攻+18% / 防-12%", ThemeHelper.EnemyAccent, Color.FromHtml("#331D20"), BattleSfxCue.StanceAssault),
            StanceType.Guard => ("龜甲守禦 · 防+22% 反+25% / 攻-10%", ThemeHelper.GoldAccent, Color.FromHtml("#332917"), BattleSfxCue.StanceGuard),
            _ => ("散陣避鋒 · 群傷-30%", ThemeHelper.QiCyan, Color.FromHtml("#152A36"), BattleSfxCue.StanceSpread)
        };

        var allies = cardMap.Values.Where(c => c.Team == TeamSide.Player && c.Visible && !c.IsDead).Cast<Control>().ToList();
        BattleVfxHelper.SpawnStanceWave(fxLayer, allies, stance, color);
        foreach (var card in allies.Cast<UnitCardView>())
        {
            card.PlayElementalFlash(color.Lerp(Colors.White, 0.35f), heavy: false, feedback.ReducedMotion);
        }
        feedback.ShowBattleCallout($"變陣 · {text}", color, bg, holdSeconds: 0.90);
        feedback.TriggerHitStop(0.035, speed, allowExtendIfActive: false);
        feedback.AddTrauma(0.20f);
        audio.Play(cue, speed);
    }

    private void PresentCommanderSkill(CommanderSkillEvent cs, IReadOnlyDictionary<string, UnitCardView> cardMap, double speed)
    {
        if (cs.SkillType == CommanderSkillType.TenThousandSwords)
        {
            var violet = Color.FromHtml("#B794F4");
            var origin = cardMap.Values.FirstOrDefault(c => c.Team == TeamSide.Player && c.Visible && !c.IsDead);
            var enemies = cardMap.Values.Where(c => c.Team == TeamSide.Enemy && c.Visible && !c.IsDead).Cast<Control>().ToList();
            BattleVfxHelper.SpawnTenThousandSwordsVolley(fxLayer, origin, enemies);
            foreach (var ec in enemies.Cast<UnitCardView>())
            {
                ec.PlayHitFlash(heavy: true, reducedMotion: feedback.ReducedMotion);
            }
            feedback.ShowBattleCallout("【掌門絕學 · 萬劍歸宗】", violet, Color.FromHtml("#2D2140"), holdSeconds: 1.05);
            feedback.TriggerHitStop(0.11, speed, allowExtendIfActive: true);
            feedback.AddTrauma(0.85f);
            feedback.TriggerZoomPunch(0.024f);
            feedback.TriggerArenaFlash(violet, 0.24f, 0.28);
            audio.Play(BattleSfxCue.UltimateSwords, speed);
        }
        else
        {
            var allies = cardMap.Values.Where(c => c.Team == TeamSide.Player && c.Visible && !c.IsDead).Cast<Control>().ToList();
            BattleVfxHelper.SpawnMountainBellDome(fxLayer, allies);
            foreach (var pc in allies.Cast<UnitCardView>())
            {
                pc.PlayElementalFlash(new Color(1.40f, 1.25f, 0.85f, 1f), heavy: false, feedback.ReducedMotion);
                pc.SpawnFloatingText("護山金鐘!", ThemeHelper.GoldAccent, FloatingTextTier.KeyBanner);
            }
            feedback.ShowBattleCallout("【掌門絕學 · 護山金鐘】", ThemeHelper.GoldAccent, Color.FromHtml("#3A311E"), holdSeconds: 1.05);
            feedback.TriggerHitStop(0.075, speed, allowExtendIfActive: true);
            feedback.AddTrauma(0.42f);
            feedback.TriggerArenaFlash(ThemeHelper.GoldAccent, 0.18f, 0.26);
            audio.Play(BattleSfxCue.UltimateBell, speed);
        }
    }

    private static UnitCardView? ResolveSynergyTarget(
        SynergyEvent syn,
        UnitCardView synCard,
        BattleSimulation? sim,
        IReadOnlyDictionary<string, UnitCardView> cardMap)
    {
        if (!string.IsNullOrEmpty(syn.TargetId) && cardMap.TryGetValue(syn.TargetId, out var direct) && direct.Visible)
            return direct;
        if (sim is null) return null;
        var livingOpponent = (synCard.Team == TeamSide.Player ? sim.EnemyUnits : sim.PlayerUnits).FirstOrDefault(u => u.IsAlive);
        return livingOpponent is not null && cardMap.TryGetValue(livingOpponent.RuntimeId, out var fallback) && fallback.Visible
            ? fallback
            : null;
    }

    private static BattleUnit? FindUnit(BattleSimulation? sim, string unitId)
    {
        if (sim is null) return null;
        for (var i = 0; i < sim.PlayerUnits.Count; i++)
            if (sim.PlayerUnits[i].RuntimeId == unitId) return sim.PlayerUnits[i];
        for (var i = 0; i < sim.EnemyUnits.Count; i++)
            if (sim.EnemyUnits[i].RuntimeId == unitId) return sim.EnemyUnits[i];
        return null;
    }
}
