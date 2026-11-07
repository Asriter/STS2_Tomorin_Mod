using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using STS2_Tomorin_Mod.Encounters;

namespace STS2_Tomorin_Mod.Stage;

/// <summary>命运所指的未来路线只向集齐四件乐器、且曾完成普通舞台结局的单人玩家开放。</summary>
public static class StageFutureEndingEligibility
{
    /// <summary>先检查本局条件，再读取当前存档槽的既往通关记录；联机不读取各端不同的本地进度。</summary>
    public static bool IsEligible(Player player) =>
        player.RunState.Players.Count == 1 &&
        StageEligibility.RequiredStageRelics.IsSubsetOf(player.Relics.Select(relic => relic.Id)) &&
        HasCompletedNormalEnding();

    /// <summary>直接复用本体历史存档，兼容添加此限制前已经完成的普通结局。</summary>
    public static bool HasCompletedNormalEnding()
    {
        var saves = SaveManager.Instance;
        if (saves?.IsProfileInitialized != true)
            return false;

        foreach (string name in saves.GetAllRunHistoryNames())
        {
            var result = saves.LoadRunHistory(name);
            if (result.Success && result.SaveData is { } history && IsNormalStageVictory(history))
                return true;
        }

        return false;
    }

    /// <summary>胜利记录必须实际走过舞台，且舞台最后的 Boss 为普通影灯；候选章节本身不算通关。</summary>
    public static bool IsNormalStageVictory(RunHistory history)
    {
        if (!history.Win || history.WasAbandoned)
            return false;

        int stageIndex = history.Acts.IndexOf(ModelDb.Act<Acts.Stage>().Id);
        if (stageIndex < 0 || stageIndex >= history.MapPointHistory.Count)
            return false;

        var lastBoss = history.MapPointHistory[stageIndex]
            .SelectMany(point => point.Rooms)
            .LastOrDefault(room => room.RoomType == RoomType.Boss);
        return lastBoss?.ModelId == ModelDb.Encounter<ShadowTomorinBoss>().Id;
    }
}
