using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using STS2_Tomorin_Mod.Encounters;
using STS2_Tomorin_Mod.Enemy.AllKill;
using STS2_Tomorin_Mod.Relics.AllKill;

namespace STS2_Tomorin_Mod.Powers.EnemyPowers.AllKill;

/// <summary>让前三位成员死亡后在原战斗和槽位中交接，并避免提前结算胜利。</summary>
public sealed class AllKillRelayPower : BasePowerModel
{
    private bool _started;
    private bool _successorAdded;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => AllKillOrderDamagePower.SharedPackedIconPath;
    public override string? CustomBigIconPath => AllKillOrderDamagePower.SharedBigIconPath;

    /// <summary>等待本场顺位中的接替者完成加入，之后由原生胜利条件接管。</summary>
    public override bool ShouldStopCombatFromEnding() => !_successorAdded && GetNext().HasValue;

    /// <summary>首次未被阻止的持有者死亡先损坏乐器，再在原 Boss 槽加入下一名成员。</summary>
    public override async Task AfterDeath(PlayerChoiceContext choiceContext, Creature target, CardModel? source,
        bool wasRemovalPrevented, float deathAnimLength)
    {
        if (wasRemovalPrevented || target != Owner || _started || GetNext() is not { } next)
            return;

        _started = true;
        var combat = CombatState;
        var current = (AllKillBandMemberMonster)Owner.Monster!;
        await AllKillRelicLifecycle.Break(BandAllKillBoss.RequireSinglePlayer(combat.Players), current.Kind);
        await CreatureCmd.Add(AllKillBossFactory.Create(next, current.RelayPosition + 1),
            combat, Owner.Side, Owner.SlotName);
        _successorAdded = true;
    }

    /// <summary>每次从当前 Encounter 的唯一顺位缓存查询下一名身份。</summary>
    private BandMemberKind? GetNext() =>
        Owner.Monster is AllKillBandMemberMonster member && Owner.CombatState?.Encounter is BandAllKillBoss encounter
            ? encounter.NextMember(member.RelayPosition)
            : null;
}
