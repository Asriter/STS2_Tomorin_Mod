using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Models;
using STS2_Tomorin_Mod.Encounters;
using STS2_Tomorin_Mod.Enemy.Ememies;

namespace STS2_Tomorin_Mod.Enemy.AllKill;

/// <summary>按稳定成员身份取得车轮战模型和复用的原 Boss 视觉。</summary>
internal static class AllKillBossFactory
{
    /// <summary>取得各独立成员的原型，供战斗预加载和工厂克隆。</summary>
    internal static AllKillBandMemberMonster GetCanonical(BandMemberKind kind) => kind switch
    {
        BandMemberKind.Soyo => ModelDb.Monster<AllKillSoyo>(),
        BandMemberKind.Anon => ModelDb.Monster<AllKillAnon>(),
        BandMemberKind.Taki => ModelDb.Monster<AllKillTaki>(),
        BandMemberKind.Raana => ModelDb.Monster<AllKillRaana>(),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知的皆杀成员身份。")
    };

    /// <summary>取得可提供原骨骼、动画和声音配置的普通 Boss 原型。</summary>
    internal static CustomMonsterModel GetOriginal(BandMemberKind kind) => kind switch
    {
        BandMemberKind.Soyo => ModelDb.Monster<Soyo>(),
        BandMemberKind.Anon => ModelDb.Monster<Anon>(),
        BandMemberKind.Taki => ModelDb.Monster<Taki>(),
        BandMemberKind.Raana => ModelDb.Monster<Raana>(),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知的皆杀成员身份。")
    };

    /// <summary>在创建 Creature 前设置顺位，使本体按该顺位计算初始生命。</summary>
    internal static AllKillBandMemberMonster Create(BandMemberKind kind, int position)
    {
        var monster = (AllKillBandMemberMonster)GetCanonical(kind).ToMutable();
        monster.SetRelayPosition(position);
        return monster;
    }
}
