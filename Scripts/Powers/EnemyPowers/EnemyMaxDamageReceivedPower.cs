using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace STS2_Tomorin_Mod.Powers;

public class EnemyMaxDamageReceivedPower : BasePowerModel
{
    private class Data
    {
        public decimal damageReceivedThisPhase;
        public bool resolvingDoom;
    }

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool ShouldScaleInMultiplayer => true;

    public override int DisplayAmount => (int)RemainingAllowance;

    /// <summary>伤害额度耗尽后是否保持 Taki 既有的敌方回合开始自动移除行为。</summary>
    public bool RemoveAtEnemyTurnStartWhenDepleted { get; set; } = true;

    /// <summary>当前阶段尚可承受的非负伤害额度。</summary>
    public decimal RemainingAllowance =>
        Math.Max(0m, Amount - GetInternalData<Data>().damageReceivedThisPhase);
    
    //转阶段的回调
    public Action? DamageCallBack { get; set; }

    protected override object InitInternalData()
    {
        return new Data();
    }

    public override decimal ModifyHpLostBeforeOstyLate(Creature target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, DamagePreviewTiming timing)
    {
        if (target != base.Owner)
        {
            return amount;
        }
        if (amount == 0m)
        {
            return amount;
        }
        return LimitDamageToRemainingAllowance(amount, RemainingAllowance);
    }

    public override Task AfterModifyingHpLostBeforeOsty()
    {
        Flash();
        return Task.CompletedTask;
    }

    public override Task AfterDamageReceived(PlayerChoiceContext choiceContext, Creature target, DamageResult result, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (target != base.Owner)
        {
            return Task.CompletedTask;
        }
        if (result.WasFullyBlocked || result.UnblockedDamage <= 0 || RemainingAllowance <= 0m)
        {
            return Task.CompletedTask;
        }
        GetInternalData<Data>().damageReceivedThisPhase += (decimal)result.UnblockedDamage;
        InvokeDisplayAmountChanged();
        
        //如果伤害归零，则触发回调
        if (GetInternalData<Data>().damageReceivedThisPhase >= Amount) 
        {
            DamageCallBack?.Invoke();
        }
        
        return Task.CompletedTask;
    }

    // 与原版灾厄保持相同的回合结束时点；敌方此时已经完成全部行动。
    public override Task BeforeSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side,
        IEnumerable<Creature> participants) => side == CombatSide.Enemy
        ? ResolveDoomAtTurnEndAsync(side, participants)
        : Task.CompletedTask;

    public override Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side,
        IEnumerable<Creature> participants) => side == CombatSide.Player
        ? ResolveDoomAtTurnEndAsync(side, participants)
        : Task.CompletedTask;

    private async Task ResolveDoomAtTurnEndAsync(CombatSide side, IEnumerable<Creature> participants)
    {
        Data data = GetInternalData<Data>();
        if (data.resolvingDoom || side != Owner.Side || !participants.Contains(Owner) ||
            CombatManager.Instance.IsOverOrEnding || !Owner.IsAlive ||
            Owner.CombatState is not { } combatState || !combatState.ContainsCreature(Owner) ||
            !ReferenceEquals(Owner.GetPower<EnemyMaxDamageReceivedPower>(), this))
        {
            return;
        }

        DoomPower? doom = Owner.GetPower<DoomPower>();
        decimal remaining = RemainingAllowance;
        if (doom is null || doom.Amount <= 0 || doom.Amount < remaining)
        {
            return;
        }

        data.resolvingDoom = true;
        try
        {
            if (remaining > 0m)
            {
                // 先占用额度，防止生命变化钩子重入。固定扣血不经过减伤或伤害记账钩子。
                data.damageReceivedThisPhase += remaining;
                await CreatureCmd.SetCurrentHp(Owner, Math.Max(0m, Owner.CurrentHp - remaining));
                InvokeDisplayAmountChanged();
                Flash();
            }

            // 致死结算可能已经移除所有 Power；重新取得当前灾厄，避免重复移除旧实例。
            await PowerCmd.Remove<DoomPower>(Owner);

            // 回调观察到的生命、额度和灾厄必须已完成结算；零额度不重复通知。
            if (remaining > 0m && Owner.IsAlive &&
                ReferenceEquals(Owner.GetPower<EnemyMaxDamageReceivedPower>(), this))
            {
                DamageCallBack?.Invoke();
            }
        }
        finally
        {
            data.resolvingDoom = false;
        }
    }

    /// <summary>
    /// 敌人回合开始时，如果到达伤害上限则移除该buff
    /// </summary>
    /// <param name="choiceContext"></param>
    /// <param name="side"></param>
    /// <param name="combatState"></param>
    /// <returns></returns>
    public override Task BeforeSideTurnStart(PlayerChoiceContext choiceContext, CombatSide side, IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (RemoveAtEnemyTurnStartWhenDepleted &&
            side != CombatSide.Player &&
            RemainingAllowance <= 0m)
        {
            PowerCmd.Remove(this);
        }
        return Task.CompletedTask;
    }

    /// <summary>把一次非负入站伤害截断到当前非负额度，供伤害钩子与领域测试共享。</summary>
    public static decimal LimitDamageToRemainingAllowance(decimal amount, decimal remainingAllowance)
    {
        if (amount < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(amount));
        }

        return Math.Min(amount, Math.Max(0m, remainingAllowance));
    }
}
