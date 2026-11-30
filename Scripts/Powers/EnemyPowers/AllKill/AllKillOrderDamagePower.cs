using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Tomorin_Mod.Enemy.AllKill;

namespace STS2_Tomorin_Mod.Powers.EnemyPowers.AllKill;

/// <summary>把登场顺位倍率加入该 Boss 的原生攻击伤害和意图计算。</summary>
public sealed class AllKillOrderDamagePower : BasePowerModel
{
    internal const string SharedPackedIconPath = "res://STS2_Tomorin_Mod/images/powers/TomoriFormPower.png";
    internal const string SharedBigIconPath = "res://STS2_Tomorin_Mod/images/powers/big/TomoriFormPower.png";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => SharedPackedIconPath;
    public override string? CustomBigIconPath => SharedBigIconPath;

    /// <summary>只乘算持有者的原生攻击，使每段命中和意图沿用统一取整。</summary>
    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        dealer == Owner && props.IsPoweredAttack() && Owner.Monster is AllKillBandMemberMonster member
            ? AllKillBossBalance.DamageMultiplier(member.RelayPosition)
            : 1m;
}
