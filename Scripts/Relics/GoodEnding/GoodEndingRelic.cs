using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;
using STS2_Tomorin_Mod.Commands;
using STS2_Tomorin_Mod.Patch;

namespace STS2_Tomorin_Mod.Relics;

/// <summary>好结局先古遗物共用图标规则；仅在战斗中实际获得时赠送召唤牌。</summary>
public abstract class GoodEndingRelic : BaseRelicModel
{
    protected abstract string OriginalIconName { get; }
    public abstract CardModel CompanionCard { get; }
    public override RelicRarity Rarity => RelicRarity.Ancient;
    protected override string BigIconPath => $"res://STS2_Tomorin_Mod/images/relics/big/{OriginalIconName}.png";
    public override string PackedIconPath => $"res://STS2_Tomorin_Mod/images/relics/{OriginalIconName}.png";
    protected override string PackedIconOutlinePath => PackedIconPath;

    /// <summary>遗物展示与原有的发放停顿并行，之后按顺序赠送召唤牌。</summary>
    public override async Task AfterObtained()
    {
        var combat = Owner.Creature.CombatState;
        if (combat is null || !Owner.Creature.IsAlive ||
            !CombatManager.Instance.IsInProgress ||
            CombatManager.Instance.IsEnding) return;
        Task? animation = EndingRelicInventoryVfxPatch.GetPlayback(this);
        if (animation is null) Flash();
        await Task.WhenAll(StoryRewardPacer.AfterGrant(), animation ?? Task.CompletedTask);
        if (animation is null) Flash();
        await CardPileCmd.AddGeneratedCardToCombat(combat.CreateCard(CompanionCard, Owner), PileType.Hand, Owner);
        await StoryRewardPacer.AfterGrant();
    }
}
