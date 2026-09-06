namespace STS2_Tomorin_Mod.Enemy.CardIntents;

/// <summary>影灯三阶段的加权指标、抽牌偏好与伤害软范围。</summary>
public static class ShadowTomorinRules
{
    private static readonly IReadOnlyDictionary<EnemyCardPhase, EnemyCardPlanningRules> Rules =
        new Dictionary<EnemyCardPhase, EnemyCardPlanningRules>
        {
            [EnemyCardPhase.Phase1] = CreatePhase1(),
            [EnemyCardPhase.Phase2] = CreatePhase2(),
            [EnemyCardPhase.Phase3] = CreatePhase3()
        };

    public static EnemyCardPlanningRules ForPhase(EnemyCardPhase phase) =>
        Rules.TryGetValue(phase, out EnemyCardPlanningRules? rules)
            ? rules
            : throw new ArgumentOutOfRangeException(nameof(phase));

    private static EnemyCardPlanningRules CreatePhase1()
    {
        EnemyCandidateConstraints constraints = new(0, 0, 0);
        IReadOnlySet<EnemyCardId> abilityOrGain = Ids(
            "SORROWFUL_RAIN", "ADAYUME", "HEART_BEAT", "DUCK_AND_COVER", "NAME_OF_TEAR", "ONCE_HOME",
            "BUILD_AT_FIELD");
        IReadOnlySet<EnemyCardId> nonAttack = Ids(
            "SORROWFUL_RAIN", "ADAYUME", "HEART_BEAT", "DUCK_AND_COVER", "NAME_OF_TEAR", "ONCE_HOME",
            "BUILD_AT_FIELD", "WOODLOUSE");
        IReadOnlySet<EnemyCardId> attackOrGain = Ids("HAHA", "TOMORIN_PUNCH", "BUILD_AT_FIELD");
        return RulesFor(
            EnemyCardPhase.Phase1,
            new(
                Recipe(EnemyActionMetric.Gain, constraints,
                    Tag(EnemyCardTag.Ability),
                    Tag(EnemyCardTag.Ability, abilityOrGain),
                    Id(abilityOrGain)),
                55),
            new(
                Recipe(EnemyActionMetric.Fortify, constraints,
                    Tag(EnemyCardTag.Defense),
                    Tag(EnemyCardTag.Gain),
                    Id(nonAttack)),
                25),
            new(
                Recipe(EnemyActionMetric.Pressure, constraints,
                    Tag(EnemyCardTag.Attack),
                    Tag(EnemyCardTag.Attack, attackOrGain),
                    Tag(EnemyCardTag.Defense)),
                20));
    }

    private static EnemyCardPlanningRules CreatePhase2()
    {
        EnemyCandidateConstraints constraints = new(1, 1, 1);
        IReadOnlySet<EnemyCardId> compose = Ids("HITOSHIZUKU", "WANT_BE_YOUR_GOD", "HITOSHIZUKU_TOKEN");
        IReadOnlySet<EnemyCardId> attacks = Ids("TOMORIN_PUNCH", "HAHA", "HITOSHIZUKU_TOKEN");
        return RulesFor(
            EnemyCardPhase.Phase2,
            new(Recipe(EnemyActionMetric.Fortify, constraints,
                Tag(EnemyCardTag.Defense, Ids("CANNOT_BEING_HUMAN")),
                Tag(EnemyCardTag.Compose, compose), Material(),
                Tag(EnemyCardTag.Attack, attacks), Tag(EnemyCardTag.Attack, attacks)), 30),
            new(Recipe(EnemyActionMetric.Compose, constraints,
                Tag(EnemyCardTag.Compose, compose), Material(),
                Tag(EnemyCardTag.Defense, Ids("CANNOT_BEING_HUMAN")),
                Tag(EnemyCardTag.Attack, attacks), Tag(EnemyCardTag.Attack, attacks)), 45),
            new(Recipe(EnemyActionMetric.Pressure, constraints,
                Tag(EnemyCardTag.Defense, Ids("CANNOT_BEING_HUMAN")),
                Tag(EnemyCardTag.Attack, attacks),
                Tag(EnemyCardTag.Compose, compose), Material(),
                Tag(EnemyCardTag.Attack, attacks)), 25));
    }

    private static EnemyCardPlanningRules CreatePhase3()
    {
        EnemyCandidateConstraints constraints = new(2, 2, 1);
        IReadOnlySet<EnemyCardId> immediate = Ids("MAYOIUTA", "HITOSHIZUKU", "MAYOIUTA_TOKEN", "HITOSHIZUKU_TOKEN");
        IReadOnlySet<EnemyCardId> delayed = Ids("NAMELESS_PAPER", "WANT_BE_YOUR_GOD", "MAYOIUTA_TOKEN", "HITOSHIZUKU_TOKEN");
        IReadOnlySet<EnemyCardId> attacks = Ids(
            "SING_FULL_POWER", "WHY_PLAY_HARUHIKAGE", "TOMORIN_PUNCH", "HAHA",
            "HITOSHIZUKU_TOKEN", "MAYOIUTA_TOKEN", "SENZAIHYOUMEI_TOKEN");
        IReadOnlySet<EnemyCardId> survival = Ids("AT_FIELD", "CANNOT_BEING_HUMAN", "WOODLOUSE", "TOMORIN_PUNCH");
        return RulesFor(
            EnemyCardPhase.Phase3,
            new(Recipe(EnemyActionMetric.Burst, constraints,
                Tag(EnemyCardTag.Compose, immediate), Material(),
                Tag(EnemyCardTag.Defense, survival),
                Tag(EnemyCardTag.Compose, delayed), Material(),
                Tag(EnemyCardTag.Attack, attacks), Tag(EnemyCardTag.Attack, attacks)), 35),
            new(Recipe(EnemyActionMetric.Compose, constraints,
                Tag(EnemyCardTag.Compose, delayed), Material(),
                Tag(EnemyCardTag.Compose, immediate), Material(),
                Tag(EnemyCardTag.Defense, survival),
                Tag(EnemyCardTag.Attack, attacks), Tag(EnemyCardTag.Attack, attacks)), 40),
            new(Recipe(EnemyActionMetric.Growth, constraints,
                Tag(EnemyCardTag.Defense, survival),
                Tag(EnemyCardTag.Compose, immediate), Material(),
                Tag(EnemyCardTag.Compose, delayed), Material(),
                Tag(EnemyCardTag.Attack, attacks), Tag(EnemyCardTag.Attack, attacks)), 25));
    }

    private static EnemyCardPlanningRules RulesFor(
        EnemyCardPhase phase,
        params EnemyWeightedActionRecipe[] recipes) =>
        new(
            ShadowTomorinBalance.StaticLocks(phase),
            ShadowTomorinBalance.FullLocks(phase),
            ShadowTomorinBalance.CandidateAttempts(phase),
            ShadowTomorinBalance.ProjectionStepLimit,
            recipes,
            preferHandForCompose: phase != EnemyCardPhase.Phase1,
            excludeRetainedFromLimits: phase == EnemyCardPhase.Phase3,
            damageRange: phase switch
            {
                EnemyCardPhase.Phase2 => new(ShadowTomorinBalance.Phase2MinimumDamage, ShadowTomorinBalance.Phase2MaximumDamage),
                EnemyCardPhase.Phase3 => new(ShadowTomorinBalance.Phase3MinimumDamage, ShadowTomorinBalance.Phase3MaximumDamage),
                _ => null
            },
            openingMetrics: phase == EnemyCardPhase.Phase1
                ? [EnemyActionMetric.Gain, EnemyActionMetric.Gain]
                : []);

    private static EnemyActionRecipe Recipe(
        EnemyActionMetric metric,
        EnemyCandidateConstraints constraints,
        params EnemyActionSlotRule[] slots) =>
        new(metric, slots, constraints);

    private static EnemyActionSlotRule Tag(
        EnemyCardTag tag,
        IReadOnlySet<EnemyCardId>? allowed = null) =>
        new(tag, allowed);

    private static EnemyActionSlotRule Id(IReadOnlySet<EnemyCardId> allowed) =>
        new(null, allowed);

    private static EnemyActionSlotRule Material() =>
        new(null, ShadowTomorinCardCatalog.AllDefinitions.Values
                .Where(definition => !definition.Tags.HasFlag(EnemyCardTag.Compose) && !definition.CarryAcrossPhase)
                .Select(definition => definition.CardId).ToHashSet(),
            MustMatchSelectedComposeMaterial: true);

    private static IReadOnlySet<EnemyCardId> Ids(params string[] suffixes) =>
        suffixes.Select(ShadowTomorinCardCatalog.CardId).ToHashSet();
}
