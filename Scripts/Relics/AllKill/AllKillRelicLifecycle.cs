using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using STS2_Tomorin_Mod.Encounters;
using STS2_Tomorin_Mod.Patch;

namespace STS2_Tomorin_Mod.Relics.AllKill;

/// <summary>识别乐器家族，并在对应成员入场时原位损坏乐器。</summary>
internal static class AllKillRelicLifecycle
{
    /// <summary>普通和损坏乐器归于同一成员，无关遗物没有成员身份。</summary>
    internal static BandMemberKind? GetKind(RelicModel relic) => relic switch
    {
        SoyoBase or BrokenSoyoBass => BandMemberKind.Soyo,
        AnonGuitar or BrokenAnonGuitar => BandMemberKind.Anon,
        TakiDrum or BrokenTakiDrum => BandMemberKind.Taki,
        RaanaGuitar or BrokenRaanaGuitar => BandMemberKind.Raana,
        _ => null
    };

    /// <summary>由原生命令原位替换，等待本地遗物槽碎裂动画后继续开场。</summary>
    internal static async Task Break(Player owner, BandMemberKind kind)
    {
        RelicModel relic = RequireRelic(owner, kind);
        RelicModel broken = GetBroken(kind);
        if (relic.Id == broken.Id) return;

        RelicModel replacement = broken.ToMutable();
        using var transition = EndingRelicInventoryVfxPatch.RegisterTransition(owner, replacement, relic);
        await RelicCmd.Replace(relic, replacement);
        if (transition?.Playback is { } animation) await animation;
    }

    /// <summary>在已校验的单人遗物栏中取得指定成员的唯一乐器。</summary>
    private static RelicModel RequireRelic(Player owner, BandMemberKind kind) =>
        owner.Relics.Single(relic => GetKind(relic) == kind);

    /// <summary>取得各家族唯一的损坏乐器原型。</summary>
    private static RelicModel GetBroken(BandMemberKind kind) => kind switch
    {
        BandMemberKind.Soyo => ModelDb.Relic<BrokenSoyoBass>(),
        BandMemberKind.Anon => ModelDb.Relic<BrokenAnonGuitar>(),
        BandMemberKind.Taki => ModelDb.Relic<BrokenTakiDrum>(),
        BandMemberKind.Raana => ModelDb.Relic<BrokenRaanaGuitar>(),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知的皆杀乐器家族。")
    };
}
