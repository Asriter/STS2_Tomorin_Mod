using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.GameOverScreen;
using MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen;
using MegaCrit.Sts2.Core.Runs;
using STS2_Tomorin_Mod.Encounters;
using STS2_Tomorin_Mod.Stage;

namespace STS2_Tomorin_Mod.Patch;

internal static class StageEndingText
{
    internal static (string Title, string Description)? Resolve(ModelId? boss)
    {
        string? route = boss switch
        {
            null => null,
            _ when boss == ModelDb.GetId<ShadowTomorinBoss>() => "NORMAL",
            _ when boss == ModelDb.GetId<TrueShadowTomorinBoss>() => "FUTURE",
            _ when boss == ModelDb.GetId<BandAllKillBoss>() => "ALL_KILL",
            _ => null,
        };
        if (route == null)
            return null;

        const string table = "game_over_screen";
        string key = $"STS2_TOMORIN_MOD-STAGE_ENDING.{route}";
        var title = LocString.GetIfExists(table, $"{key}.title");
        var description = LocString.GetIfExists(table, $"{key}.description");
        return title != null && description != null
            ? (title.GetRawText(), description.GetFormattedText())
            : null;
    }

    // 通过实际节点调用原版自动缩放，避开项目中同名的 MegaRichTextLabel 编辑器脚本。
    internal static void SetLabelText(RichTextLabel label, string text) =>
        AccessTools.Method(label.GetType(), "SetTextAutoSize").Invoke(label, [text]);
}

[HarmonyPatch(typeof(NGameOverScreen), "InitializeBannerAndQuote")]
internal static class StageEndingGameOverTextPatch
{
    [HarmonyPostfix]
    private static void Postfix(
        RunHistory ____history, RunState ____runState, NCommonBanner ____banner, RichTextLabel ____victoryDamageLabel)
    {
        if (!____history.Win || ____history.WasAbandoned)
            return;

        // 原版在不写历史记录的对局中使用只有 Win 字段的临时 RunHistory。
        var boss = ____history.Acts.Count == 0
            ? StageVictoryHistory.GetFinalBoss(____runState.Acts.Select(act => act.Id), ____runState.MapPointHistory)
            : StageVictoryHistory.GetFinalBoss(____history);
        if (StageEndingText.Resolve(boss) is not { } text)
            return;

        ____banner.label.SetTextAutoSize(text.Title);
        StageEndingText.SetLabelText(____victoryDamageLabel, $"{text.Description}\n\n{____victoryDamageLabel.Text}");
    }
}

[HarmonyPatch(typeof(NRunHistory), "LoadDeathQuote")]
internal static class StageEndingRunHistoryTextPatch
{
    [HarmonyPostfix]
    private static void Postfix(RunHistory history, RichTextLabel ____deathQuoteLabel)
    {
        if (StageEndingText.Resolve(StageVictoryHistory.GetFinalBoss(history)) is { } text)
            StageEndingText.SetLabelText(____deathQuoteLabel, $"{text.Title}\n{text.Description}");
    }
}
