using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Tomorin_Mod.Cards;
using STS2_Tomorin_Mod.Powers;

namespace STS2_Tomorin_Mod.Relics;

/// <summary>立希的先古鼓每个个人回合令第五张牌额外打出一次，重放不推进张数。</summary>
[Pool(typeof(EventRelicPool))]
public sealed class GoodEndingTakiDrum : GoodEndingRelic
{
    private int _cardsPlayed;
    protected override string OriginalIconName => nameof(TakiDrum);
    public override CardModel CompanionCard => ModelDb.Card<AnswerAhead>();
    public override bool ShowCounter => true;
    public override int DisplayAmount => _cardsPlayed;

    /// <summary>进入新战斗时清除上场的个人回合进度。</summary>
    public override Task BeforeCombatStart() { ResetCount(); return Task.CompletedTask; }

    /// <summary>个人回合抽牌前重置，兼容额外回合且不被其他玩家的回合重置。</summary>
    public override Task BeforeHandDraw(Player player, PlayerChoiceContext ctx, ICombatState combatState)
    {
        if (player == Owner) ResetCount();
        return Task.CompletedTask;
    }

    /// <summary>在执行前记录首段，嵌套自动打出与已有重放均不会复用第五张资格。</summary>
    public override Task BeforeCardPlayed(CardPlay play)
    {
        if (play.Card.Owner == Owner && play.PlayIndex == 0)
        {
            _cardsPlayed++;
            InvokeDisplayAmountChanged();
            if (_cardsPlayed == 5) Flash();
        }
        return Task.CompletedTask;
    }

    /// <summary>只修改即将打出的第五张牌；此查询不修改计数，避免预览消耗资格。</summary>
    public override int ModifyCardPlayCount(CardModel card, Creature? target, int playCount) =>
        card.Owner == Owner && _cardsPlayed == 4 ? playCount + 1 : playCount;

    /// <summary>统一更新回合计数和遗物数字显示。</summary>
    private void ResetCount() { _cardsPlayed = 0; InvokeDisplayAmountChanged(); }
}

/// <summary>乐奈的先古吉他响应持有者所有消耗，不限制卡牌种类或消耗来源。</summary>
[Pool(typeof(EventRelicPool))]
public sealed class GoodEndingRaanaGuitar : GoodEndingRelic
{
    protected override string OriginalIconName => nameof(RaanaGuitar);
    public override CardModel CompanionCard => ModelDb.Card<AsYouWish>();
    protected override IEnumerable<DynamicVar> CanonicalVars => [new IntVar("HealAmount", 1m)];

    /// <summary>包含虚无消耗；不为其他玩家的消耗治疗持有者。</summary>
    public override async Task AfterCardExhausted(PlayerChoiceContext ctx, CardModel card, bool causedByEthereal)
    {
        if (card.Owner != Owner) return;
        Flash();
        await CreatureCmd.Heal(Owner.Creature, DynamicVars["HealAmount"].BaseValue);
    }
}

/// <summary>素世的先古贝斯每次出牌提供格挡，并跨回合累计三次出牌获得心之壁。</summary>
[Pool(typeof(EventRelicPool))]
public sealed class GoodEndingSoyoBass : GoodEndingRelic
{
    private int _cardsPlayed;
    protected override string OriginalIconName => nameof(SoyoBase);
    public override CardModel CompanionCard => ModelDb.Card<RainKeepsFalling>();
    public override bool ShowCounter => true;
    public override int DisplayAmount => _cardsPlayed;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(1m, ValueProp.Unpowered), new PowerVar<AtFieldPower>(1m)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<AtFieldPower>()];

    /// <summary>仅新战斗清零；个人回合切换保留三张牌的累计余数。</summary>
    public override Task BeforeCombatStart()
    {
        _cardsPlayed = 0;
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    /// <summary>每次实际打出（含重放、自动打出）均结算，收益仅给予遗物持有者。</summary>
    public override async Task AfterCardPlayed(PlayerChoiceContext ctx, CardPlay play)
    {
        if (play.Card.Owner != Owner) return;
        bool gainField = ++_cardsPlayed == 3;
        if (gainField) _cardsPlayed = 0;
        InvokeDisplayAmountChanged();
        Flash();
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block.BaseValue, ValueProp.Unpowered, null);
        if (gainField)
            await PowerCmd.Apply<AtFieldPower>(ctx, Owner.Creature, DynamicVars[AtFieldPower.DefaultName].BaseValue,
                Owner.Creature, null);
    }
}
