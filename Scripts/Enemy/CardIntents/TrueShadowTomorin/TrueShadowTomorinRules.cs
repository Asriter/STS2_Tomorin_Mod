namespace STS2_Tomorin_Mod.Enemy.CardIntents;

public static class TrueShadowTomorinRules
{
    public const int MaxHp = 3200;
    public const int DamageWindows = 7;
    public const int MaxEffectiveCards = 6;
    public const int StepLimit = 1024;
    public static EnemyCardPlanningRules ForState(int clearedGates, int completedActions, int retainedCount = 0)
    {
        var star = ShadowTomorinCollectionCatalog.Catalog.GetRequired(ShadowTomorinCollectionCatalog.StarStoneId);
        int tier = clearedGates < 2 ? 0 : clearedGates < 4 ? 1 : 2;
        EnemySoftLockLimits[] staticLimits = [new(58, 92), new(78, 128), new(97, 172)];
        EnemySoftLockLimits[] fullLimits = [new(68, 110), new(92, 155), new(116, 210)];
        if (completedActions == 0)
            return new(staticLimits[tier], fullLimits[tier], 1, StepLimit,
                [Recipe(EnemyActionMetric.Gain, 1,
                    Exact(TrueShadowTomorinCatalog.Id("FINALE_COUNTDOWN")),
                    Exact(TrueShadowTomorinCatalog.Old("ONCE_HOME")),
                    Exact(TrueShadowTomorinCatalog.Old("CANNOT_BEING_HUMAN")),
                    Exact(TrueShadowTomorinCatalog.Id("RECOLLECTION_1")))], materialSupply: star);

        EnemyActionSlotRule heart = new(null, new[] { "CANNOT_BEING_HUMAN", "AT_FIELD", "WANT_BE_YOUR_GOD" }
            .Select(TrueShadowTomorinCatalog.Old).ToHashSet());
        EnemyActionSlotRule compose = new(EnemyCardTag.Compose);
        EnemyActionSlotRule control = new(null, new[] { "CANNOT_SING", "PAST_ECHOES", "DESPAIR_CYCLE", "DISTURBED_MEMORIES" }
            .Select(TrueShadowTomorinCatalog.Id).ToHashSet());
        EnemyActionSlotRule defensiveCompose = Exact(TrueShadowTomorinCatalog.Old("WANT_BE_YOUR_GOD"));
        EnemyActionSlotRule attack = new(EnemyCardTag.Attack);
        return new(staticLimits[tier], fullLimits[tier], 12, StepLimit,
            [Ordinary(EnemyActionMetric.Compose, 45, heart, compose, compose, attack),
             Ordinary(EnemyActionMetric.Pressure, 30, heart, control, compose, attack),
             Ordinary(EnemyActionMetric.Growth, 25, heart, defensiveCompose, heart, attack)], materialSupply: star);

        EnemyWeightedActionRecipe Ordinary(EnemyActionMetric metric, int weight, params EnemyActionSlotRule[] slots)
        {
            // 始终留出本轮末尾的攻击槽，强制前缀挤占中间普通槽。
            int count = Math.Max(1, 4 - retainedCount);
            return Recipe(metric, weight, slots.Take(count - 1).Append(slots[^1]).ToArray());
        }
    }
    private static EnemyActionSlotRule Exact(EnemyCardId id) => new(null, new HashSet<EnemyCardId> { id });
    private static EnemyWeightedActionRecipe Recipe(EnemyActionMetric metric, int weight, params EnemyActionSlotRule[] slots) =>
        new(new EnemyActionRecipe(metric, slots, EnemyCandidateConstraints.Unrestricted), weight);
}

public static class TrueShadowTomorinDeck
{
    private static readonly object Sync = new();
    public static EnemyCardDeckId DeckId { get; } = new("STS2_TOMORIN_MOD:TRUE_SHADOW_TOMORIN");
    public static void EnsureRegistered()
    {
        if (EnemyCardDeckRegistry.IsRegistered(DeckId)) return;
        lock (Sync)
        {
            if (EnemyCardDeckRegistry.IsRegistered(DeckId)) return;
            Func<BaseEnemyCard>[] initial = TrueShadowTomorinCatalog.InitialIds
                .Select(id => (Func<BaseEnemyCard>)(() => TrueShadowTomorinCatalog.Create(id))).ToArray();
            EnemyCardDeckRegistry.Register(new EnemyCardContentDirectory(DeckId, EnemyCardPhase.Phase1,
                [new EnemyCardPhaseTemplate(EnemyCardPhase.Phase1, initial, TrueShadowTomorinRules.ForState(0, 0), initial.Length)],
                TrueShadowTomorinCatalog.AllDefinitions.Keys.ToDictionary(id => id, id => (Func<BaseEnemyCard>)(() => TrueShadowTomorinCatalog.Create(id))),
                ShadowTomorinCollectionCatalog.Catalog));
        }
    }
}
