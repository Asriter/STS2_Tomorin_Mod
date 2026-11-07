using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Tomorin_Mod.Cards.Base;
using STS2_Tomorin_Mod.Commands;
using STS2_Tomorin_Mod.Powers;

namespace STS2_Tomorin_Mod.Cards;

/// <summary>先古召唤牌只清除指定追忆；视觉队友通过已存在的无实体接口呈现。</summary>
public abstract class GoodEndingCompanionCard() : BaseCardModel(0, CardType.Skill, CardRarity.Ancient, TargetType.Self, shouldShowInCardLibrary:false)
{
    protected abstract string Member { get; }
    protected abstract string PortraitName { get; }
    protected abstract Type ClearedPower { get; }
    /// <summary>向同名后续效果牌提供同一追忆映射，保持召唤牌和效果牌的清除目标一致。</summary>
    public Type RecollectionPowerType => ClearedPower;
    /// <summary>后续效果牌只查找此队友标识，不重新召唤。</summary>
    public string CompanionInstanceId => $"good-ending:{Member}";
    public override int MaxUpgradeLevel => 0;
    public override bool CanBeGeneratedInCombat => false;
    public override string PortraitPath => $"res://STS2_Tomorin_Mod/images/card_portraits/{PortraitName}.png";
    public override string CustomPortraitPath => $"res://STS2_Tomorin_Mod/images/card_portraits/big/{PortraitName}.png";
    public override string BetaPortraitPath => PortraitPath;

    /// <summary>整次出牌及其重放全部结算后移出战斗，不进入弃牌或消耗牌堆。</summary>
    protected override CardLocation GetResultLocationForCardPlay() =>
        new(Owner, PileType.None, CardPilePosition.Bottom);

    /// <summary>玩法清除不依赖视觉节点；测试与非交互模拟不加载 Godot 形象或音频。</summary>
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        foreach (var power in Owner.Creature.Powers.Where(power => power.GetType() == ClearedPower).ToList())
            await PowerCmd.Remove(power);
        if (TestMode.IsOn || NonInteractiveMode.IsActive) return;
        string scenePath = $"res://STS2_Tomorin_Mod/scenes/companions/good_ending_{Member}.tscn";
        var companion = CompanionCmd.Summon(Owner, scenePath, $"good-ending:{Member}");
        if (companion is null) return;
        companion.PlayAnimation("idle_loop", loop: true);
        CompanionCmd.TryPlayVoice(Owner, scenePath, out double voiceSeconds);
        companion.Say(new LocString("powers", $"STS2_TOMORIN_MOD-SHADOW_TOMORI_DIALOGUE_POWER.{Member}_1"),
            seconds: Math.Max(3, voiceSeconds));
    }
}

/// <summary>前方闪耀的光芒召唤爱音并移除抽牌追忆。</summary>
[Pool(typeof(TokenCardPool))]
public sealed class ShiningLightAhead : GoodEndingCompanionCard
{
    protected override string Member => "anon";
    protected override string PortraitName => "ShiningLightAhead";
    protected override Type ClearedPower => typeof(TrueShadowDrawPower);
}

/// <summary>前方的答案召唤立希并移除能量追忆。</summary>
[Pool(typeof(TokenCardPool))]
public sealed class AnswerAhead : GoodEndingCompanionCard
{
    protected override string Member => "taki";
    protected override string PortraitName => "AnswerAhead";
    protected override Type ClearedPower => typeof(TrueShadowEnergyPower);
}

/// <summary>随心所欲召唤乐奈并移除伤害追忆。</summary>
[Pool(typeof(TokenCardPool))]
public sealed class AsYouWish : GoodEndingCompanionCard
{
    protected override string Member => "raana";
    protected override string PortraitName => "AsYouWish";
    protected override Type ClearedPower => typeof(TrueShadowDamagePower);
}

/// <summary>雨一直下召唤素世并移除七张牌追忆。</summary>
[Pool(typeof(TokenCardPool))]
public sealed class RainKeepsFalling : GoodEndingCompanionCard
{
    protected override string Member => "soyo";
    protected override string PortraitName => "RainKeepsFalling";
    protected override Type ClearedPower => typeof(TrueShadowSevenCardsPower);
}
