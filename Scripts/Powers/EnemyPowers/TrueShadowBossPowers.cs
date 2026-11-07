using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using STS2_Tomorin_Mod.Enemy.CardIntents;

namespace STS2_Tomorin_Mod.Powers;

public sealed class TrueShadowCountdownPower : TrueShadowPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side != CombatSide.Enemy || !participants.Contains(Owner) || !Owner.IsAlive) return;
        await PowerCmd.Apply<TrueShadowHandLimitPower>(new ThrowingPlayerChoiceContext(),
            combatState.Players.Select(x => x.Creature).Where(x => x.IsAlive), 1, Owner, null);
        await PowerCmd.Decrement(this);
    }
}

public sealed class TrueShadowHandBlockPower : TrueShadowPower
{
    public override PowerType Type => PowerType.Buff;
    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side != CombatSide.Enemy || !participants.Contains(Owner) || !Owner.IsAlive) return;
        int count = combatState.Players.Where(p => p.Creature.IsAlive).Sum(p => p.PlayerCombatState?.Hand.Cards.Count ?? 0);
        await CreatureCmd.GainBlock(Owner, count * 10, ValueProp.Unpowered, null);
    }
}

public sealed class TrueShadowFormPower : TrueShadowPower
{
    public override PowerType Type => PowerType.Buff;
    public bool CountdownStarted { get; private set; }
    public bool TryStartCountdown()
    {
        if (CountdownStarted) return false;
        CountdownStarted = true;
        return true;
    }

    public static EnemyPreparationCycle CreatePreparationCycle(EnemyCardCombatState state, IEnemyCardRandomSource random)
    {
        EnemyCollectionDefinition star = ShadowTomorinCollectionCatalog.Catalog.GetRequired(ShadowTomorinCollectionCatalog.StarStoneId);
        var normal = ShadowTomorinCollectionCatalog.WeightedDefinitions.Where(x => x.Definition.CollectionId != star.CollectionId).ToArray();
        List<EnemyCollectionInstance> added = [];
        int normalCount = state.CollectionInventory.Available.Count(x => x.Definition.CollectionId != star.CollectionId);
        for (int i = normalCount; i < 2; i++)
        {
            int roll = random.NextIndex(normal.Sum(x => x.Weight));
            EnemyCollectionDefinition selected = normal.First(x => { if (roll < x.Weight) return true; roll -= x.Weight; return false; }).Definition;
            added.Add(new(selected, state.CollectionInventory.NextSequence + added.Count));
        }
        for (int i = state.CollectionInventory.Available.Count(x => x.Definition.CollectionId == star.CollectionId); i < 3; i++)
            added.Add(new(star, state.CollectionInventory.NextSequence + added.Count));
        return new EnemyPreparationCycle(null, new EnemyPreparedPreActionInventoryDelta(added));
    }
}
