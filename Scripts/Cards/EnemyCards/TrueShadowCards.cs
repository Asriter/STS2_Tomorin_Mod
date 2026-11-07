using BaseLib.Utils;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using STS2_Tomorin_Mod.Cards.Base;

namespace STS2_Tomorin_Mod.Cards;

/// <summary>敌人专用展示模型；复用现有美术，不进入玩家奖励池。实际敌人效果由目录定义。</summary>
public abstract class TrueShadowDisplayCard(int cost, CardType type)
    : BaseCardModel(cost, type, CardRarity.Token, TargetType.None, false)
{
    public override bool CanGetInBattleOrShop => false;
    public override string BetaPortraitPath => PortraitPath;
    protected override Task OnPlay(PlayerChoiceContext ctx, CardPlay play) => Task.CompletedTask;
}

[Pool(typeof(TokenCardPool))]
public sealed class TrueShadowFinaleCountdown() : TrueShadowDisplayCard(0, CardType.Power);
[Pool(typeof(TokenCardPool))]
public sealed class TrueShadowCannotSing() : TrueShadowDisplayCard(1, CardType.Attack);
[Pool(typeof(TokenCardPool))]
public sealed class TrueShadowPastEchoes() : TrueShadowDisplayCard(1, CardType.Attack);
[Pool(typeof(TokenCardPool))]
public sealed class TrueShadowDespairCycle() : TrueShadowDisplayCard(1, CardType.Attack);
[Pool(typeof(TokenCardPool))]
public sealed class TrueShadowDisturbedMemories() : TrueShadowDisplayCard(1, CardType.Skill);
[Pool(typeof(TokenCardPool))]
public sealed class TrueShadowRecollection1() : TrueShadowDisplayCard(0, CardType.Skill);
[Pool(typeof(TokenCardPool))]
public sealed class TrueShadowRecollection2() : TrueShadowDisplayCard(0, CardType.Skill);
[Pool(typeof(TokenCardPool))]
public sealed class TrueShadowRecollection3() : TrueShadowDisplayCard(0, CardType.Skill);
[Pool(typeof(TokenCardPool))]
public sealed class TrueShadowRecollection4() : TrueShadowDisplayCard(0, CardType.Skill);
[Pool(typeof(TokenCardPool))]
public sealed class TrueShadowHaruhikage() : TrueShadowDisplayCard(0, CardType.Skill);
[Pool(typeof(TokenCardPool))]
public sealed class TrueShadowNeverLetGo() : TrueShadowDisplayCard(0, CardType.Attack);

[Pool(typeof(StatusCardPool))]
public sealed class TrueShadowMute() : BaseCardModel(1, CardType.Status, CardRarity.Status, TargetType.None, false)
{
    public override bool CanGetInBattleOrShop => false;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Exhaust];
    public override string PortraitPath => "res://STS2_Tomorin_Mod/images/card_portraits/TrueShadowCannotSing.png";
    public override string CustomPortraitPath => "res://STS2_Tomorin_Mod/images/card_portraits/big/TrueShadowCannotSing.png";
    public override string BetaPortraitPath => PortraitPath;
    protected override Task OnPlay(PlayerChoiceContext ctx, CardPlay play) => Task.CompletedTask;
}

[Pool(typeof(StatusCardPool))]
public sealed class TrueShadowEcho() : BaseCardModel(-1, CardType.Status, CardRarity.Status, TargetType.None, false)
{
    public override bool CanGetInBattleOrShop => false;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Unplayable, CardKeyword.Ethereal];
    public override string PortraitPath => "res://STS2_Tomorin_Mod/images/card_portraits/TrueShadowPastEchoes.png";
    public override string CustomPortraitPath => "res://STS2_Tomorin_Mod/images/card_portraits/big/TrueShadowPastEchoes.png";
    public override string BetaPortraitPath => PortraitPath;
    protected override Task OnPlay(PlayerChoiceContext ctx, CardPlay play) => Task.CompletedTask;
}
