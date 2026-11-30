using BaseLib.Abstracts;
using BaseLib.Extensions;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Tomorin_Mod.Cards.Base;
using STS2_Tomorin_Mod.Relics.AllKill;

namespace STS2_Tomorin_Mod.Powers;

/// <summary>
/// 心之壁
/// 你的回合结束时，你可以保留当前心之壁层数的格挡；被攻击时，反击造成伤害；受到伤害时，心之壁减少那个数值的层数。
/// 损坏的贝斯只会在自然减半时转移实际失去的层数。
/// </summary>
public class AtFieldPower : BasePowerModel
{
    public const string DefaultName = "AtFieldPower";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool AllowNegative => false;

    public static bool ShouldDeduceAtFieldPower = true;

    protected override List<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<AtFieldPower>()
    ];

    /// <summary>
    /// 不重置格挡
    /// </summary>
    /// <param name="creature"></param>
    /// <returns></returns>
    public override bool ShouldClearBlock(Creature creature)
    {
        if (base.Owner != creature)
        {
            return true;
        }

        return false;
    }


    /// <summary>
    /// 回合开始时重置状态：受伤时是否减少层数
    /// </summary>
    /// <param name="choiceContext"></param>
    /// <param name="side"></param>
    /// <param name="combatState"></param>
    /// <returns></returns>
    public override Task BeforeSideTurnStart(PlayerChoiceContext choiceContext, CombatSide side, IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == base.Owner.Side)
        {
            ShouldDeduceAtFieldPower = true;
        }
        

        return Task.CompletedTask;
    }

    /// <summary>
    /// 保留buff层数的格挡
    /// </summary>
    /// <param name="preventer"></param>
    /// <param name="creature"></param>
    public override async Task AfterPreventingBlockClear(AbstractModel preventer, Creature creature)
    {
        if (this != preventer || creature != base.Owner)
        {
            return;
        }

        int block = creature.Block;
        if (block != 0)
        {
            if (block > Amount)
            {
                await CreatureCmd.LoseBlock(new BlockingPlayerChoiceContext(), creature, block - Amount, null);
            }
            
            // SturdyClamp

            Flash();
        }
    }

    /// <summary>
    /// 在本方回合开始时自然减半，保留原有豁免并通知损坏的贝斯。
    /// </summary>
    /// <param name="side"></param>
    /// <param name="combatState"></param>
    /// <returns></returns>
    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side == Owner.Side && !Owner.HasPower<OnceHomePower>() && !Owner.HasPower<TakiAtFieldPower>())
        {
            Creature owner = Owner;
            int before = Amount;
            var context = new ThrowingPlayerChoiceContext();
            await PowerCmd.ModifyAmount(context, this, before / 2 - before, null, null);

            if (owner.Player?.GetRelic<BrokenSoyoBass>() is { } bass)
            {
                int remaining = owner.GetPower<AtFieldPower>()?.Amount ?? 0;
                await bass.AfterNaturalAtFieldLoss(context, before - remaining);
            }
        }
    }

    /// <summary>
    /// 被攻击前反弹伤害
    /// </summary>
    /// <param name="choiceContext"></param>
    /// <param name="target"></param>
    /// <param name="amount"></param>
    /// <param name="props"></param>
    /// <param name="dealer"></param>
    /// <param name="cardSource"></param>
    public override async Task BeforeDamageReceived(PlayerChoiceContext choiceContext, Creature target, decimal amount,
        ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (target == base.Owner && dealer != null && (props.IsPoweredAttack_() || cardSource is Omnislice))
        {
            //是否伤害翻倍
            var damage = Amount * (Owner.HasPower<NameOfTearPower>() ? 1.5m : 1);
            Flash();
            var result = await CreatureCmd.Damage(choiceContext, dealer, damage, ValueProp.Unpowered | ValueProp.SkipHurtAnim, this.Owner, 
                (CardModel) null, (CardPlay)null);
        }
    }


    /// <summary>
    /// 被攻击后层数减少
    /// Unblockable，也就是主动扣血不减少层数
    /// </summary>
    /// <param name="choiceContext"></param>
    /// <param name="target"></param>
    /// <param name="result"></param>
    /// <param name="props"></param>
    /// <param name="dealer"></param>
    /// <param name="cardSource"></param>
    /// <returns></returns>
    public override async Task AfterDamageReceived(PlayerChoiceContext choiceContext, Creature target,
        DamageResult result, ValueProp props,
        Creature? dealer, CardModel? cardSource)
    {
        if (target == Owner && !props.HasFlag(ValueProp.Unblockable) && result.UnblockedDamage > 0 && ShouldDeduceAtFieldPower)
        {
            await PowerCmd.ModifyAmount(choiceContext,this, -result.UnblockedDamage, null, null);
        }
    }

    public static IHoverTip GetATFieldHoverTips()
    {
        var text = $"{MainFile.ModId}-AT_FIELD_POWER";
        LocString title = new LocString("static_hover_tips", text + ".title");
        LocString desc = new LocString("static_hover_tips", text + ".description");

        return new HoverTip(title, desc);
    }
}
