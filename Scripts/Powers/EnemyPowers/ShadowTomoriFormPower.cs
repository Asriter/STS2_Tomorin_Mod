using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using STS2_Tomorin_Mod.Enemy;
using STS2_Tomorin_Mod.Enemy.CardIntents;

namespace STS2_Tomorin_Mod.Powers;

/// <summary>P2/P3 每次准备周期冻结一件加权收藏品的状态标记。</summary>
public sealed class ShadowTomoriFormPower : BasePowerModel
{
    private decimal? _phaseTwoStartingHeartWall;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string CustomPackedIconPath =>
        "res://STS2_Tomorin_Mod/images/powers/TomoriFormPower.png";
    public override string? CustomBigIconPath =>
        "res://STS2_Tomorin_Mod/images/powers/big/TomoriFormPower.png";

    public override Task BeforeSideTurnStart(PlayerChoiceContext choiceContext, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side == CombatSide.Enemy)
        {
            _phaseTwoStartingHeartWall = Owner.Monster is ShadowTomorin shadow &&
                shadow.CardState.CombatState.ActivePhase == EnemyCardPhase.Phase2 && participants.Contains(Owner)
                ? Owner.GetPower<AtFieldPower>()?.Amount ?? 0m
                : null;
        }
        return Task.CompletedTask;
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Enemy || _phaseTwoStartingHeartWall is not decimal before)
            return;
        _phaseTwoStartingHeartWall = null;
        if (!Owner.IsAlive)
            return;
        decimal topUp = RequiredHeartWallTopUp(before, Owner.GetPower<AtFieldPower>()?.Amount ?? 0m);
        if (topUp > 0m)
            await PowerCmd.Apply<AtFieldPower>(choiceContext, Owner, topUp, Owner, null);
    }

    /// <summary>即使类型兜底或素材不足，本轮心之壁净增长仍至少为十层。</summary>
    public static decimal RequiredHeartWallTopUp(decimal before, decimal after) =>
        Math.Max(0m, ShadowTomorinBalance.Phase2MinimumHeartWallGain - (after - before));

    /// <summary>P3 入场时由影灯形态向迁移候选库存追加星石。</summary>
    public void AddPhaseThreeEntryResources(EnemyCardPhaseTransitionCandidate candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        if (candidate is not { From: EnemyCardPhase.Phase2, To: EnemyCardPhase.Phase3 })
        {
            return;
        }

        EnemyCollectionDefinition starStone = ShadowTomorinCollectionCatalog.Catalog.GetRequired(
            ShadowTomorinCollectionCatalog.StarStoneId);
        for (int count = 0; count < ShadowTomorinBalance.Phase3EntryStarStoneCount; count++)
        {
            candidate.CandidateState.CollectionInventory.Append(starStone);
        }
    }

    public EnemyPreparationCycle CreatePreparationCycle(
        EnemyCardCombatState state,
        IEnemyCardRandomSource randomSource,
        IReadOnlyList<(EnemyCollectionDefinition Definition, int Weight)> weightedCollections)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(randomSource);
        ArgumentNullException.ThrowIfNull(weightedCollections);
        if (weightedCollections.Count == 0 ||
            weightedCollections.Any(item => item.Definition is null || item.Weight <= 0))
        {
            throw new ArgumentException("影灯准备收藏品权重必须全部为正且至少包含一项。", nameof(weightedCollections));
        }

        int totalWeight = checked(weightedCollections.Sum(item => item.Weight));
        int roll = randomSource.NextIndex(totalWeight);
        EnemyCollectionDefinition selected = weightedCollections.First(item =>
        {
            if (roll < item.Weight)
            {
                return true;
            }

            roll -= item.Weight;
            return false;
        }).Definition;
        EnemyCollectionInstance reserved = new(selected, state.CollectionInventory.NextSequence);
        return new EnemyPreparationCycle(
            reserved,
            new EnemyPreparedPreActionInventoryDelta([reserved]));
    }
}
