using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Runs.History;

namespace STS2_Tomorin_Mod.Stage;

internal static class StageVictoryHistory
{
    internal static ModelId? GetFinalBoss(RunHistory history) =>
        history.Win && !history.WasAbandoned
            ? GetFinalBoss(history.Acts, history.MapPointHistory)
            : null;

    internal static ModelId? GetFinalBoss(
        IEnumerable<ModelId> acts, IReadOnlyList<IReadOnlyList<MapPointHistoryEntry>> mapPointHistory)
    {
        var stageId = ModelDb.GetId<Acts.Stage>();
        int index = 0;
        foreach (var act in acts)
        {
            if (index >= mapPointHistory.Count)
                break;

            if (act == stageId)
            {
                return mapPointHistory[index]
                    .SelectMany(point => point.Rooms)
                    .LastOrDefault(room => room.RoomType == RoomType.Boss)
                    ?.ModelId;
            }

            index++;
        }

        return null;
    }
}
