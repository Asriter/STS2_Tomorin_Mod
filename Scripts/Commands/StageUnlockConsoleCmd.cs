using HarmonyLib;
using MegaCrit.Sts2.Core.DevConsole;
using MegaCrit.Sts2.Core.DevConsole.ConsoleCommands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Runs;
using STS2_Tomorin_Mod.Stage;

namespace STS2_Tomorin_Mod.Commands;

/// <summary>通过本体控制台解锁当前单人跑图的舞台和结局路线。</summary>
public sealed class StageUnlockConsoleCmd : AbstractConsoleCmd
{
    public override string CmdName => "tomorin_unlock_stage";
    public override string Args => "";
    public override string Description => "解锁当前单人跑图的第四层、直面未来与皆杀。";
    public override bool IsNetworked => false;

    public override CmdResult Process(Player? issuingPlayer, string[] args)
    {
        if (args.Length != 0)
            return new CmdResult(false, $"用法：{CmdName}");

        RunManager manager = RunManager.Instance;
        if (!manager.IsInProgress || manager.HasRunEnded || manager.IsCleaningUp ||
            manager.DebugOnlyGetState() is not { } run)
            return new CmdResult(false, "请在进行中的跑图内使用。");

        if (manager.IsChangingRooms)
            return new CmdResult(false, "请等当前房间切换结束后再试。");

        if (run.Players.Count != 1 || !manager.IsSingleplayerOrFakeMultiplayer)
            return new CmdResult(false, "第四层与二、三结局的调试解锁仅支持单人跑图。");

        bool unlocked = StageDebugUnlock.TryUnlock(run, out string message);
        if (unlocked && manager.DailyTime.HasValue)
        {
            // 已改路线的每日挑战作为本地调试跑图结算，不提交原挑战积分。
            AccessTools.PropertySetter(typeof(RunManager), nameof(RunManager.DailyTime)).Invoke(manager, [null]);
            message += " 本局每日挑战已转为不提交排行榜的调试跑图。";
        }
        return new CmdResult(unlocked, message);
    }
}
