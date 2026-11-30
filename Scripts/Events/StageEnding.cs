using BaseLib.Abstracts;
using BaseLib.Utils.NodeFactories;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using STS2_Tomorin_Mod.Encounters;
using STS2_Tomorin_Mod.Stage;

namespace STS2_Tomorin_Mod.Events;

/// <summary>第四层通关电影；选项只由电影完成信号触发，沿用原版结局的本地结算及联机通知。</summary>
public sealed class StageEnding : CustomEventModel, ISceneConversions
{
    public const string ScenePath = "res://scenes/events/custom/sts2_tomorin_mod-stage_ending.tscn";
    public const string VideoPath = "res://STS2_Tomorin_Mod/videos/stage_ending.ogv";
    public const string AllKillVideoPath = "res://STS2_Tomorin_Mod/videos/stage_ending_all_kill.ogv";
    public override EventLayoutType LayoutType => EventLayoutType.Custom;
    public override bool IsAllowed(IRunState runState) => false;
    public override LocString InitialDescription => new("events", "STS2_TOMORIN_MOD-STAGE_ENDING.pages.INITIAL.description");

    internal string ResolveVideoPath()
    {
        if (Owner is not { } owner)
            return VideoPath;

        var runState = owner.RunState;
        var boss = StageVictoryHistory.GetFinalBoss(runState.Acts.Select(act => act.Id), runState.MapPointHistory);
        return boss == ModelDb.GetId<BandAllKillBoss>() ? AllKillVideoPath : VideoPath;
    }

    public void RegisterSceneConversions()
    {
        _ = new StageEndingNodeFactory();
        NodeFactory.RegisterSceneType<NStageEnding>(ScenePath);
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
        [new EventOption(this, FinishEnding, "PROCEED", false, false).ThatWontSaveToChoiceHistory()];

    private async Task FinishEnding()
    {
        if (LocalContext.IsMe(Owner))
            await RunManager.Instance.WinRun();
        SetEventState(InitialDescription, []);
    }
}
