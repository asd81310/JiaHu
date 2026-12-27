using Godot;
using JiaHu.Core.Campaign;
using JiaHu.Core.Models;

namespace JiaHu.Client;

public static class VisualQaRunner
{
    public static async Task RunAsync(Main host, string outDir)
    {
        try
        {
            Directory.CreateDirectory(outDir);

            // 1. Title & 3-Step Creation
            host.QaShowTitleOverlay(true);
            await WaitFramesAsync(host, 8);
            SaveScreenshot(host, Path.Combine(outDir, "00_title_screen.png"));
            host.QaShowCreationStep(0);
            await WaitFramesAsync(host, 8);
            SaveScreenshot(host, Path.Combine(outDir, "01_title_and_creation.png"));
            host.QaShowCreationStep(1);
            await WaitFramesAsync(host, 8);
            SaveScreenshot(host, Path.Combine(outDir, "01b_creation_talents.png"));
            host.QaShowCreationStep(2);
            await WaitFramesAsync(host, 8);
            SaveScreenshot(host, Path.Combine(outDir, "01c_creation_disciples.png"));

            // Start campaign with Origin + 2 Sect Talents + 5 drafted starter disciples
            host.QaStartCustomCampaign();
            host.QaShowTitleOverlay(false);

            // 2. Opening guided start (BEFORE building anything)
            host.QaResetGuideAndSelectTile(1, 1);
            host.QaSwitchTab(0);
            await WaitFramesAsync(host, 8);
            SaveScreenshot(host, Path.Combine(outDir, "02_opening_guided_start.png"));

            // 2a. Build CommerceHall (1,1) and LibraryHall (3,2) -> double feng-shui + Step 3/7
            host.QaBuildStarterHalls();
            await WaitFramesAsync(8, host);
            SaveScreenshot(host, Path.Combine(outDir, "02b_sect_mountain_built.png"));

            // 2b. Sect Dashboard
            host.QaSwitchTab(1);
            await WaitFramesAsync(host, 8);
            SaveScreenshot(host, Path.Combine(outDir, "03_sect_dashboard.png"));

            // 2c. Advance Decade & showcase DecadeSummaryModal
            host.QaAdvanceAndShowDecadeModal();
            await WaitFramesAsync(host, 8);
            SaveScreenshot(host, Path.Combine(outDir, "03b_decade_summary_modal.png"));
            host.QaHideDecadeModal();

            // 4. Disciple Cultivation
            host.QaSwitchTab(2);
            host.QaBoostDiscipleForPreview();
            await WaitFramesAsync(host, 8);
            SaveScreenshot(host, Path.Combine(outDir, "04_disciple_cultivation.png"));

            // 5. Interactive Kyushu World Map
            host.QaSwitchTab(3);
            await WaitFramesAsync(host, 8);
            SaveScreenshot(host, Path.Combine(outDir, "05_world_map.png"));

            // 5b. Qiyu Event Modal Outcome screen
            host.QaShowSampleQiyuOutcome();
            await WaitFramesAsync(host, 8);
            SaveScreenshot(host, Path.Combine(outDir, "05b_qiyu_result_modal.png"));
            host.QaHideQiyuModal();

            // 6. Campaign Pre-Fight Deployment
            host.QaOpenFirstMissionPrep();
            await WaitFramesAsync(host, 8);
            SaveScreenshot(host, Path.Combine(outDir, "06_campaign_battle_prep.png"));

            // 7. Live Battle
            host.QaStartAndStepLiveBattle(16);
            await WaitFramesAsync(host, 6);
            SaveScreenshot(host, Path.Combine(outDir, "07_battle_live_polished.png"));

            // 7b. Real-time Stance Intervention Callout & Aura
            host.QaTriggerStanceForQa(StanceType.Guard);
            await WaitFramesAsync(host, 4);
            SaveScreenshot(host, Path.Combine(outDir, "07b_battle_intervention.png"));

            // 8. Post-battle breakdown panel
            host.QaSkipBattleToEnd();
            await WaitFramesAsync(host, 10);
            SaveScreenshot(host, Path.Combine(outDir, "08_result_breakdown.png"));

            // 8a. Consecutive multi-battle hygiene check (zero leaked FX or floating labels)
            host.QaExitBattleToPrep();
            await WaitFramesAsync(host, 3);
            var h1 = host.QaGetBattleHygieneStats();
            if (h1.FxCount != 0 || h1.LabelCount != 0 || h1.IsHitStopped)
                throw new InvalidOperationException($"Battle 1 leak detected: fx={h1.FxCount}, labels={h1.LabelCount}, hitStop={h1.IsHitStopped}");

            host.QaStartAndStepLiveBattle(12);
            await WaitFramesAsync(host, 3);
            host.QaSkipBattleToEnd();
            host.QaExitBattleToPrep();
            await WaitFramesAsync(host, 3);
            var h2 = host.QaGetBattleHygieneStats();
            if (h2.FxCount != 0 || h2.LabelCount != 0 || h2.IsHitStopped)
                throw new InvalidOperationException($"Battle 2 leak detected: fx={h2.FxCount}, labels={h2.LabelCount}, hitStop={h2.IsHitStopped}");
            GD.Print($"Multi-battle hygiene check PASSED (after B1: fx={h1.FxCount}, labels={h1.LabelCount}; after B2: fx={h2.FxCount}, labels={h2.LabelCount})");

            // 8b. Epilogue scorecard preview
            host.QaShowSampleEndingModal();
            await WaitFramesAsync(host, 8);
            SaveScreenshot(host, Path.Combine(outDir, "08b_campaign_ending_modal.png"));
            host.QaHideEndingModal();

            GD.Print($"Visual QA completed: screenshots saved to {outDir}");
            host.GetTree().Quit(0);
        }
        catch (Exception ex)
        {
            GD.PushError($"Visual QA failed: {ex}");
            host.GetTree().Quit(1);
        }
    }

    private static Task WaitFramesAsync(int count, Node host) => WaitFramesAsync(host, count);

    private static async Task WaitFramesAsync(Node host, int count)
    {
        for (var i = 0; i < count; i++)
        {
            await host.ToSignal(host.GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        await host.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    }

    private static void SaveScreenshot(Node host, string path)
    {
        var img = host.GetViewport().GetTexture().GetImage();
        var err = img.SavePng(path);
        GD.Print($"QA screenshot: {path} ({img.GetWidth()}x{img.GetHeight()}, err={err})");
    }
}
