using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2_Tomorin_Mod.Afflictions;
using static STS2_Tomorin_Mod.Enemy.AllKill.AllKillBossBalance;

namespace STS2_Tomorin_Mod.Powers.EnemyPowers.AllKill;

/// <summary>爱音存活时，从玩家起始手牌中随机挑选本回合的聚焦牌。</summary>
public sealed class AllKillAnonPower : BasePowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string CustomPackedIconPath => "res://STS2_Tomorin_Mod/images/powers/AnonEscapePower.png";
    public override string CustomBigIconPath => "res://STS2_Tomorin_Mod/images/powers/big/AnonEscapePower.png";
    protected override IEnumerable<DynamicVar> CanonicalVars => [new IntVar("FocusCards", AnonFocusCards)];

    /// <summary>起始抽牌和常规玩家回合开始效果完成后，无放回选中当前手牌。</summary>
    public override async Task AfterPlayerTurnStartLate(PlayerChoiceContext choiceContext, Player player)
    {
        if (!Owner.IsAlive || player.Creature.CombatState != Owner.CombatState ||
            player.PlayerCombatState?.Hand.Cards is not { Count: > 0 } hand)
            return;

        var focus = ModelDb.Affliction<FocusAffliction>();
        var candidates = hand.Where(focus.CanAfflict).ToArray();
        var selected = candidates.TakeRandom(Math.Min(AnonFocusCards, candidates.Length),
            player.RunState.Rng.CombatCardSelection).ToArray();
        foreach (CardModel card in selected)
            await CardCmd.Afflict<FocusAffliction>(card, 1);
    }

    /// <summary>移动现有抽牌堆顶牌，空堆时保持原状。</summary>
    internal static Task MoveDrawTopToDiscard(Player player, int count)
    {
        var cards = player.PlayerCombatState?.DrawPile.Cards.Take(count).ToArray();
        return cards is { Length: > 0 } ? CardPileCmd.Add(cards, PileType.Discard) : Task.CompletedTask;
    }
}

/// <summary>爱音第三招的临时洗牌监听，每次洗牌给予活力。</summary>
public sealed class AllKillAnonShufflePower : BasePowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string CustomPackedIconPath => "res://STS2_Tomorin_Mod/images/powers/AnonEscapeCountPower.png";
    public override string CustomBigIconPath => "res://STS2_Tomorin_Mod/images/powers/big/AnonEscapeCountPower.png";
    protected override IEnumerable<DynamicVar> CanonicalVars => [new IntVar("ShuffleVigor", AnonShuffleVigor)];

    /// <summary>在爱音存活且同场玩家完成洗牌时增加活力。</summary>
    public override Task AfterShuffle(PlayerChoiceContext choiceContext, Player shuffler) =>
        Owner.IsAlive && shuffler.Creature.CombatState == Owner.CombatState
            ? PowerCmd.Apply<VigorPower>(choiceContext, Owner, AnonShuffleVigor, Owner, null)
            : Task.CompletedTask;

    /// <summary>在下一次玩家回合的其余结算之后移除洗牌监听。</summary>
    public override Task AfterSideTurnEndLate(PlayerChoiceContext choiceContext, CombatSide side,
        IEnumerable<Creature> participants) =>
        side == CombatSide.Player && participants.Any(creature => creature.Player != null)
            ? PowerCmd.Remove(this)
            : Task.CompletedTask;
}
