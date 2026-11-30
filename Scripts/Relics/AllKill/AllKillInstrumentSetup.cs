using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using STS2_Tomorin_Mod.Encounters;

namespace STS2_Tomorin_Mod.Relics.AllKill;

internal static class AllKillInstrumentSetup
{
    internal static bool TryGetMissing(
        Player player, out RelicModel[] missing, out BandMemberKind? duplicate)
    {
        var existing = new HashSet<BandMemberKind>();
        foreach (RelicModel relic in player.Relics)
        {
            if (AllKillRelicLifecycle.GetKind(relic) is { } kind && !existing.Add(kind))
            {
                missing = [];
                duplicate = kind;
                return false;
            }
        }

        missing = BandMemberSelector.FixedOrder
            .Where(kind => !existing.Contains(kind))
            .Select(GetInstrument)
            .ToArray();
        duplicate = null;
        return true;
    }

    internal static async Task ObtainMissing(Player player, IEnumerable<RelicModel> missing)
    {
        foreach (RelicModel relic in missing)
        {
            await RelicCmd.Obtain(relic.ToMutable(), player);
        }
    }

    private static RelicModel GetInstrument(BandMemberKind kind) => kind switch
    {
        BandMemberKind.Anon => ModelDb.Relic<AnonGuitar>(),
        BandMemberKind.Taki => ModelDb.Relic<TakiDrum>(),
        BandMemberKind.Soyo => ModelDb.Relic<SoyoBase>(),
        BandMemberKind.Raana => ModelDb.Relic<RaanaGuitar>(),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知的乐器家族。")
    };
}
