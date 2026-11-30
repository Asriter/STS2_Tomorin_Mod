using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using STS2_Tomorin_Mod.Encounters;
using STS2_Tomorin_Mod.Events;
using StageAct = STS2_Tomorin_Mod.Acts.Stage;

namespace STS2_Tomorin_Mod.Stage;

internal static class StageDebugUnlock
{
    private static readonly PropertyInfo ActsProperty = AccessTools.Property(typeof(RunState), nameof(RunState.Acts));

    internal static bool IsEnabled(IRunState runState) =>
        StageRunProgressModifier.Find(runState)?.IsDebugUnlockEnabled == true;

    internal static bool TryUnlock(RunState runState, out string message)
    {
        if (runState.Players.Count != 1)
        {
            message = "本局舞台调试解锁仅支持单人游戏。";
            return false;
        }

        if (!EnsureStageCandidate(runState))
        {
            message = "当前路线没有可衔接的荣耀章节和第四层。";
            return false;
        }

        StageRunProgressModifier? progress = StageRunProgressModifier.Find(runState);
        if (progress is null)
        {
            progress = (StageRunProgressModifier)ModelDb.Modifier<StageRunProgressModifier>().ToMutable();
            runState.AddModifierDebug(progress);
        }

        if (!progress.IsDebugUnlockEnabled)
        {
            progress.IsDebugUnlockEnabled = true;
            RefreshCurrentFateGuidance(runState);
        }

        message = "本局已解锁第四层、直面未来和皆杀路线。";
        return true;
    }

    private static bool EnsureStageCandidate(RunState runState)
    {
        if (runState.Act is StageAct)
        {
            return true;
        }

        List<ActModel> acts = runState.Acts.ToList();
        int gloryIndex = acts.FindIndex(runState.CurrentActIndex, act => act is Glory);
        if (gloryIndex < 0)
        {
            return false;
        }

        int stageIndex = acts.FindIndex(act => act is StageAct);
        if (stageIndex >= 0)
        {
            return stageIndex == gloryIndex + 1 && stageIndex == acts.FindLastIndex(act => act is StageAct);
        }

        // 舞台其他房间由固定地图解析，补入章节时只初始化原版需要的先古与首领。
        var stage = ModelDb.Act<StageAct>().ToMutable();
        stage.SetRooms(new RoomSet
        {
            Ancient = ModelDb.AncientEvent<GiraffeAncient>(),
            Boss = ModelDb.Encounter<ShadowTomorinBoss>()
        });
        acts.Insert(gloryIndex + 1, stage);
        ActsProperty.SetValue(runState, acts);
        return true;
    }

    private static void RefreshCurrentFateGuidance(RunState runState)
    {
        if (ReferenceEquals(RunManager.Instance.DebugOnlyGetState(), runState) &&
            runState.CurrentRoom is EventRoom { CanonicalEvent: FateGuidance } room &&
            room.LocalMutableEvent is FateGuidance fate)
        {
            fate.RefreshDebugOptions();
        }
    }
}
