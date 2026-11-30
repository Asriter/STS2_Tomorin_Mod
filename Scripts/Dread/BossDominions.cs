using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Dread;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2_Tomorin_Mod.Powers;

namespace STS2_Tomorin_Mod.Dread;

public abstract class TomorinDominion : DominionModel, ICustomModel;

public sealed class AnonDominion : TomorinDominion
{
    public override decimal ModifyHandDrawLate(Player player, decimal count) =>
        player.PlayerCombatState?.TurnNumber == 1 ? Math.Max(0m, count - 1m) : count;
}

public sealed class TakiDominion : TomorinDominion
{
    private const int Strength = 3;

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromPowerWithPowerHoverTips<StrengthPower>(Strength);

    protected override Task AfterPlayersEnteredCombat(IReadOnlyList<Player> players) =>
        PowerCmd.Apply<StrengthPower>(new ThrowingPlayerChoiceContext(),
            players.Select(player => player.Creature), Strength, null, null);

    protected override Task AfterEnemiesEnteredCombat(IEnumerable<Creature> creatures) =>
        PowerCmd.Apply<StrengthPower>(new ThrowingPlayerChoiceContext(), creatures, Strength, null, null);
}

public sealed class SoyoDominion : TomorinDominion
{
    public override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<DreadSoyoReductionPower>(DreadSoyoReductionPower.Reduction)];

    protected override Task AfterEnemiesEnteredCombat(IEnumerable<Creature> creatures) =>
        PowerCmd.Apply<DreadSoyoReductionPower>(new ThrowingPlayerChoiceContext(),
            creatures, DreadSoyoReductionPower.Reduction, null, null);
}

public sealed class RaanaDominion : TomorinDominion
{
    private const int CardsPerTurn = 8;
    private const int GoldLoss = 10;

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        var player = cardPlay.Player;
        var combat = player.Creature.CombatState;
        // The engine records this play after this hook, including auto-play and Replay.
        var played = CombatManager.Instance.History.CardPlaysStarted.Count(entry =>
            entry.CardPlay.Player == player && entry.HappenedThisTurn(combat));
        if (played != CardsPerTurn - 1)
            return Task.CompletedTask;

        if (player.Gold >= GoldLoss)
            return PlayerCmd.LoseGold(GoldLoss, player);

        // LoseGold clamps to zero. The player, saves and multiplayer packets support signed balances.
        SfxCmd.Play("event:/sfx/ui/gold/gold_1");
        var history = player.RunState.CurrentMapPointHistoryEntry?.GetEntry(player.NetId);
        if (history != null)
            history.GoldLost += GoldLoss;
        player.Gold -= GoldLoss;
        return Task.CompletedTask;
    }
}

public sealed class CrychicDominion : TomorinDominion
{
    private const int HeartWall = 5;

    public override IEnumerable<IHoverTip> ExtraHoverTips => [AtFieldPower.GetATFieldHoverTips()];

    public override Task AfterSideTurnStartLate(CombatSide side, IReadOnlyList<Creature> participants,
        ICombatState combatState) =>
        side == CombatSide.Enemy
            // Add new stacks after existing Heart Wall has halved for this turn.
            ? PowerCmd.Apply<AtFieldPower>(new ThrowingPlayerChoiceContext(),
                combatState.Enemies, HeartWall, null, null)
            : Task.CompletedTask;
}

public sealed class OblivionisDominion : TomorinDominion
{
    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<DreadDolorisPower>(DreadDolorisPower.InitialReduction),
        HoverTipFactory.FromPower<DreadTimorisPower>(DreadTimorisPower.HitsPerPlayer),
        HoverTipFactory.FromPower<DreadAmorisPower>(DreadAmorisPower.MaxDamage),
        HoverTipFactory.FromPower<DreadMortisPower>(DreadMortisPower.Reduction)
    ];

    protected override async Task AfterEnemiesEnteredCombat(IEnumerable<Creature> creatures)
    {
        var context = new ThrowingPlayerChoiceContext();
        foreach (var creature in creatures)
        {
            if (creature.CombatState is not { } combatState || !creature.CanReceivePowers)
                continue;

            switch (combatState.RunState.Rng.Niche.NextInt(4))
            {
                case 0:
                    await PowerCmd.Apply<DreadDolorisPower>(context, creature, DreadDolorisPower.InitialReduction, null, null);
                    break;
                case 1:
                    await PowerCmd.Apply<DreadTimorisPower>(context, creature, DreadTimorisPower.HitsPerPlayer, null, null);
                    break;
                case 2:
                    await PowerCmd.Apply<DreadAmorisPower>(context, creature, DreadAmorisPower.MaxDamage, null, null);
                    break;
                case 3:
                    await PowerCmd.Apply<DreadMortisPower>(context, creature, DreadMortisPower.Reduction, null, null);
                    break;
            }
        }
    }
}
