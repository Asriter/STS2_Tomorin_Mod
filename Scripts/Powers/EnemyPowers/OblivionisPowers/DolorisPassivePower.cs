using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace STS2_Tomorin_Mod.Powers;

/// <summary>
/// Doloris被动：全队每额外抽玩家人数张牌，减伤降低10个百分点，最低为0%。
/// 每位玩家的起手抽牌仅计入超过5张的部分；效果抽牌全部计入。
/// 敌方回合开始时重置。
/// </summary>
public class DolorisPassivePower : BasePowerModel
{
    private class Data
    {
        public Dictionary<Player, int> HandDrawCounts = new();
        public int ExtraDrawCount;
    }

    private const int _drawCount = 1;
    private const string _drawCountName = "DrawCount";
    private const string _damageReduceName = "DamegeReduce";
    
    public int DrawCount => Math.Max(1, _drawCount * Owner.CombatState.Players.Count);

    private decimal DamageReductionPercent =>
        Math.Max(0m, 100m - GetInternalData<Data>().ExtraDrawCount / DrawCount * 10m);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar(_drawCountName, _drawCount),
        new IntVar(_damageReduceName, 100)
    ];


    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    // 达到0%减伤后不再提示还有下一次削弱。
    public override int DisplayAmount => DamageReductionPercent == 0m
        ? 0
        : DrawCount - GetInternalData<Data>().ExtraDrawCount % DrawCount;

    protected override object InitInternalData() => new Data();

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        RefreshDisplay();
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnStart(PlayerChoiceContext choiceContext, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side == base.Owner.Side)
        {
            ResetDrawCount();
        }

        return Task.CompletedTask;
    }

    public override Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (card.Owner is not { } player || !CombatState.Players.Contains(player))
            return Task.CompletedTask;

        var data = GetInternalData<Data>();
        if (fromHandDraw)
        {
            data.HandDrawCounts.TryGetValue(player, out int handDraws);
            data.HandDrawCounts[player] = ++handDraws;
            if (handDraws > 5) data.ExtraDrawCount++;
        }
        else
        {
            data.ExtraDrawCount++;
        }

        RefreshDisplay();

        return Task.CompletedTask;
    }

    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (target != base.Owner) return 0m;
        if (dealer?.Player == null) return 0m;

        return -amount * DamageReductionPercent / 100m;
    }

    private void RefreshDisplay()
    {
        DynamicVars[_drawCountName].BaseValue = DrawCount;
        DynamicVars[_damageReduceName].BaseValue = DamageReductionPercent;
        InvokeDisplayAmountChanged();
    }

    private void ResetDrawCount()
    {
        var data = GetInternalData<Data>();
        data.HandDrawCounts.Clear();
        data.ExtraDrawCount = 0;
        RefreshDisplay();
    }
}
