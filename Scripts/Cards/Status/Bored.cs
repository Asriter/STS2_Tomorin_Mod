using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using STS2_Tomorin_Mod.Cards.Base;

namespace STS2_Tomorin_Mod.Cards.Status;

/// <summary>损坏乐奈吉他生成的不可打出状态「无趣」。仅转换时由遗物给予临时保留。</summary>
[Pool(typeof(StatusCardPool))]
public sealed class Bored() : BaseCardModel(-1, CardType.Status, CardRarity.Status, TargetType.None, false)
{
    public override bool CanBeGeneratedInCombat => false;
    public override bool CanGetInBattleOrShop => false;
    public override int MaxUpgradeLevel => 0;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Unplayable];
    public override string PortraitPath => "res://STS2_Tomorin_Mod/images/card_portraits/TrueShadowPastEchoes.png";
    public override string CustomPortraitPath => "res://STS2_Tomorin_Mod/images/card_portraits/big/TrueShadowPastEchoes.png";
    public override string BetaPortraitPath => PortraitPath;
}
