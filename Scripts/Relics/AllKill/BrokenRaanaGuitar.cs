using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Tomorin_Mod.Cards.Status;
using static STS2_Tomorin_Mod.Enemy.AllKill.AllKillBossBalance;

namespace STS2_Tomorin_Mod.Relics.AllKill;

/// <summary>乐奈的损坏遗物，每次消耗使持有者失血，并在回合末把一张状态改为无趣。</summary>
[Pool(typeof(EventRelicPool))]
public sealed class BrokenRaanaGuitar : BaseRelicModel
{
    public override RelicRarity Rarity => RelicRarity.Event;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new IntVar("ExhaustHpLoss", BrokenRaanaExhaustHpLoss)];

    /// <summary>每张持有者的牌完成消耗后，通过原生管线结算不可格挡的失血。</summary>
    public override async Task AfterCardExhausted(PlayerChoiceContext choiceContext, CardModel card,
        bool causedByEthereal)
    {
        if (card.Owner != Owner || !Owner.Creature.IsAlive)
            return;

        Flash();
        await CreatureCmd.Damage(choiceContext, Owner.Creature, BrokenRaanaExhaustHpLoss,
            ValueProp.Unblockable | ValueProp.Unpowered, null, null);
    }

    /// <summary>在聚焦和原生回合末手牌效果结算后，选择状态变为仅本回合保留的无趣。</summary>
    public override async Task BeforeFlushLate(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner || !Owner.Creature.IsAlive || player.PlayerCombatState?.Hand is not { } hand)
            return;

        var candidate = player.RunState.Rng.CombatCardSelection.NextItem(
            hand.Cards.Where(card => card.Type == CardType.Status && card is not Bored));
        if (candidate == null)
            return;

        Flash();
        var result = await CardCmd.TransformTo<Bored>(candidate);
        result?.cardAdded.GiveSingleTurnRetain();
    }
}
