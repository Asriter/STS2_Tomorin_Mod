using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Tomorin_Mod.Cards.Base;
using STS2_Tomorin_Mod.Commands;
using STS2_Tomorin_Mod.Powers;

namespace STS2_Tomorin_Mod.Cards;

/// <summary>供外部生成的独立先古效果牌；复用召唤牌美术与追忆映射，只驱动已有队友动作。</summary>
public abstract class GoodEndingSupportCard(int cost, CardType type, TargetType target)
    : BaseCardModel(cost, type, CardRarity.Ancient, target, shouldShowInCardLibrary:false)
{
    protected abstract GoodEndingCompanionCard SummonCard { get; }
    public override int MaxUpgradeLevel => 0;
    public override bool CanBeGeneratedInCombat => false;
    public override string PortraitPath => SummonCard.PortraitPath;
    public override string CustomPortraitPath => SummonCard.CustomPortraitPath;
    public override string BetaPortraitPath => SummonCard.BetaPortraitPath;

    /// <summary>清除追忆后触发现有队友攻击；无视觉节点时玩法照常结算。</summary>
    protected sealed override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        foreach (var power in Owner.Creature.Powers
                     .Where(power => power.GetType() == SummonCard.RecollectionPowerType).ToList())
            await PowerCmd.Remove(power);
        if (!TestMode.IsOn && !NonInteractiveMode.IsActive)
            CompanionCmd.Find(Owner, SummonCard.CompanionInstanceId)?.PlayAttackAnimation();
        await PlaySupportEffect(ctx, play);
    }

    /// <summary>由具体成员实现卡牌效果，结算牌堆沿用本体技能/攻击牌与关键词规则。</summary>
    protected abstract Task PlaySupportEffect(PlayerChoiceContext ctx, CardPlay play);
}

/// <summary>爱音的可重复使用效果牌：抽牌并获得能量，正常进入弃牌堆。</summary>
[Pool(typeof(TokenCardPool))]
public sealed class ShiningLightAheadSupport() : GoodEndingSupportCard(1, CardType.Skill, TargetType.Self)
{
    protected override GoodEndingCompanionCard SummonCard => ModelDb.Card<ShiningLightAhead>();
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(3), new EnergyVar(2)];

    /// <summary>先抽牌再回能，抽牌受原生抽牌限制与手牌上限控制。</summary>
    protected override async Task PlaySupportEffect(PlayerChoiceContext ctx, CardPlay play)
    {
        await CardPileCmd.Draw(ctx, DynamicVars.Cards.BaseValue, Owner);
        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
    }
}

/// <summary>立希的一次性回能牌：零费、保留、消耗，不附加未指定的抽牌效果。</summary>
[Pool(typeof(TokenCardPool))]
public sealed class AnswerAheadSupport() : GoodEndingSupportCard(0, CardType.Skill, TargetType.Self)
{
    protected override GoodEndingCompanionCard SummonCard => ModelDb.Card<AnswerAhead>();
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(10)];

    /// <summary>使用原生能量命令，允许超过回合自然能量上限。</summary>
    protected override Task PlaySupportEffect(PlayerChoiceContext ctx, CardPlay play) =>
        PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
}

/// <summary>乐奈每个 X+2 次独立等概率选择六种效果，可重复抽中同一项。</summary>
[Pool(typeof(TokenCardPool))]
public sealed class AsYouWishSupport() : GoodEndingSupportCard(0, CardType.Attack, TargetType.AnyEnemy)
{
    protected override GoodEndingCompanionCard SummonCard => ModelDb.Card<AsYouWish>();
    protected override bool HasEnergyCostX => true;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(24m, ValueProp.Move), new HealVar(12m), new PowerVar<StrengthPower>(5m),
        new PowerVar<DexterityPower>(5m), new PowerVar<AtFieldPower>(12m),
        new BlockVar(20m, ValueProp.Move), new IntVar("ExtraRolls", 2m)
    ];
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [HoverTipFactory.FromPower<StrengthPower>(), HoverTipFactory.FromPower<DexterityPower>(),
        HoverTipFactory.FromPower<AtFieldPower>()];

    /// <summary>使用原生捕获且经 X 修正的费用；重放沿用本次费用，每次独立重掷效果。</summary>
    protected override async Task PlaySupportEffect(PlayerChoiceContext ctx, CardPlay play)
    {
        int rolls = ResolveEnergyXValue() + DynamicVars["ExtraRolls"].IntValue;
        for (int i = 0; i < rolls; i++)
        {
            switch (Owner.RunState.Rng.CombatCardGeneration.NextInt(6))
            {
                case 0:
                    // 同一目标死亡后不重定向；其他随机收益仍正常结算。
                    if (play.Target is { IsAlive: true } target)
                        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play)
                            .Targeting(target).Execute(ctx);
                    break;
                case 1: await CreatureCmd.Heal(Owner.Creature, DynamicVars.Heal.BaseValue); break;
                case 2:
                    await PowerCmd.Apply<StrengthPower>(ctx, Owner.Creature, DynamicVars[nameof(StrengthPower)].BaseValue,
                        Owner.Creature, this);
                    break;
                case 3:
                    await PowerCmd.Apply<DexterityPower>(ctx, Owner.Creature, DynamicVars[nameof(DexterityPower)].BaseValue,
                        Owner.Creature, this);
                    break;
                case 4:
                    await PowerCmd.Apply<AtFieldPower>(ctx, Owner.Creature, DynamicVars[AtFieldPower.DefaultName].BaseValue,
                        Owner.Creature, this);
                    break;
                case 5:
                    await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block.BaseValue, ValueProp.Move, play);
                    break;
            }
        }
    }
}

/// <summary>素世的零费消耗技能：抽牌后向选定敌人施加缠绕、虚弱、易伤。</summary>
[Pool(typeof(TokenCardPool))]
public sealed class RainKeepsFallingSupport() : GoodEndingSupportCard(0, CardType.Skill, TargetType.AnyEnemy)
{
    protected override GoodEndingCompanionCard SummonCard => ModelDb.Card<RainKeepsFalling>();
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [new CardsVar(5), new PowerVar<ConstrictPower>(100m), new PowerVar<WeakPower>(10m), new PowerVar<VulnerablePower>(10m)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [HoverTipFactory.FromPower<ConstrictPower>(), HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<VulnerablePower>()];

    /// <summary>按描述先抽牌；目标已死亡时保留抽牌收益，不改选其他敌人。</summary>
    protected override async Task PlaySupportEffect(PlayerChoiceContext ctx, CardPlay play)
    {
        await CardPileCmd.Draw(ctx, DynamicVars.Cards.BaseValue, Owner);
        if (play.Target is not { IsAlive: true } target) return;
        await PowerCmd.Apply<ConstrictPower>(ctx, target, DynamicVars[nameof(ConstrictPower)].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<WeakPower>(ctx, target, DynamicVars[nameof(WeakPower)].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<VulnerablePower>(ctx, target, DynamicVars[nameof(VulnerablePower)].BaseValue, Owner.Creature, this);
    }
}
