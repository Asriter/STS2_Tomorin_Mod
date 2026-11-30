using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using STS2_Tomorin_Mod.Encounters;
using STS2_Tomorin_Mod.Enemy.AllKill;
using STS2_Tomorin_Mod.Relics.AllKill;

namespace STS2_Tomorin_Mod.Powers.EnemyPowers.AllKill;

/// <summary>在末位成员死亡时完成最后一件乐器替换，沿用本体胜利结算。</summary>
public sealed class AllKillFinalRelicPower : BasePowerModel
{
    private bool _broken;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => AllKillOrderDamagePower.SharedPackedIconPath;
    public override string? CustomBigIconPath => AllKillOrderDamagePower.SharedBigIconPath;

    /// <summary>在未阻止的真实死亡中恰好一次原位损坏末位乐器。</summary>
    public override async Task AfterDeath(PlayerChoiceContext choiceContext, Creature target, CardModel? source,
        bool wasRemovalPrevented, float deathAnimLength)
    {
        if (_broken || wasRemovalPrevented || target != Owner || Owner.Monster is not AllKillBandMemberMonster member)
            return;

        _broken = true;
        await AllKillRelicLifecycle.Break(BandAllKillBoss.RequireSinglePlayer(CombatState.Players), member.Kind);
    }
}
