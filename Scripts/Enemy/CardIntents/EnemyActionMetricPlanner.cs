using MegaCrit.Sts2.Core.Entities.Cards;

namespace STS2_Tomorin_Mod.Enemy.CardIntents;

public delegate EnemyActionProjectionInput EnemyPlanningProjectionInputFactory(
    EnemyCardCombatState authoritativeState,
    PreparedEnemyCardAction candidate,
    EnemyProjectionInitialState candidateInitialState,
    int stepLimit);

/// <summary>
/// 保存一次行动准备所需的唯一战斗随机源与当前战斗评分投影。
/// </summary>
public sealed class EnemyPlanningContext
{
    private readonly EnemyPlanningProjectionInputFactory _createProjectionInput;

    /// <summary>
    /// 创建行动准备上下文。
    /// </summary>
    /// <param name="randomSource">只允许推进战斗 RNG 的唯一入口。</param>
    /// <param name="scoreContext">可选准备时当前战斗评分投影。</param>
    public EnemyPlanningContext(
        IEnemyCardRandomSource randomSource,
        EnemyCardScoreContext? scoreContext = null,
        Func<EnemyCardCombatState, IEnemyCardRandomSource, EnemyPreparationCycle>? createPreparationCycle = null,
        EnemyPlanningProjectionInputFactory? createProjectionInput = null)
    {
        RandomSource = randomSource ?? throw new ArgumentNullException(nameof(randomSource));
        ScoreContext = scoreContext ?? EnemyCardScoreContext.Identity;
        CreatePreparationCycle = createPreparationCycle ??
            (static (_, _) => new EnemyPreparationCycle(
                frozenPreparationCollection: null,
                delta: EnemyPreparedPreActionInventoryDelta.Empty));
        _createProjectionInput = createProjectionInput ?? CreateDefaultProjectionInput;
    }

    /// <summary>获取唯一战斗随机源。</summary>
    public IEnemyCardRandomSource RandomSource { get; }

    /// <summary>获取准备时当前战斗评分投影。</summary>
    public EnemyCardScoreContext ScoreContext { get; }

    /// <summary>获取一次准备调用只能执行一次的收藏品周期工厂。</summary>
    public Func<EnemyCardCombatState, IEnemyCardRandomSource, EnemyPreparationCycle> CreatePreparationCycle { get; }

    /// <summary>获取本次成功提交候选在提交前生成的完整纯内存投影。</summary>
    public LiveActionProjection? AcceptedProjection { get; private set; }

    internal EnemyActionProjectionInput CreateProjectionInput(
        EnemyCardCombatState state,
        PreparedEnemyCardAction action,
        EnemyProjectionInitialState initialState,
        int stepLimit) => _createProjectionInput(state, action, initialState, stepLimit) ??
                          throw new InvalidOperationException("完整投影输入工厂返回了空对象。");

    internal void ResetAcceptedProjection() => AcceptedProjection = null;

    internal void StoreAcceptedProjection(LiveActionProjection projection) =>
        AcceptedProjection = projection ?? throw new ArgumentNullException(nameof(projection));

    private static EnemyActionProjectionInput CreateDefaultProjectionInput(
        EnemyCardCombatState state,
        PreparedEnemyCardAction action,
        EnemyProjectionInitialState initialState,
        int stepLimit)
    {
        EnemyCardContentDirectory directory = EnemyCardDeckRegistry.GetContentDirectory(state.DeckId);
        int initialTemplateCount = directory.GetPhase(action.Phase).InitialSourceInstanceCount;
        return new EnemyActionProjectionInput(
            [new EnemySimulationTarget("PLANNING_TARGET", decimal.One, decimal.One)],
            stepLimit,
            initialState: initialState,
            contentDirectory: directory,
            riskContext: new EnemyActionRiskContext(action.Phase, initialTemplateCount, directory));
    }
}

/// <summary>
/// 按指标配方从左到右抽取实例，并以事务候选实现双软锁和最后候选强制提交。
/// </summary>
public sealed class EnemyActionMetricPlanner
{
    private readonly EnemyCardPlanningRules _rules;
    private readonly EnemyCardScoreCalculator _scoreCalculator;
    private readonly EnemyPreparedResolutionPlanner _resolutionPlanner;
    private readonly EnemyActionProjectionService _projectionService = new();

    /// <summary>
    /// 创建行动指标规划器。
    /// </summary>
    /// <param name="rules">不可变指标与软锁规则。</param>
    /// <param name="scoreCalculator">一次本体直接贡献评分器。</param>
    public EnemyActionMetricPlanner(
        EnemyCardPlanningRules rules,
        EnemyCardScoreCalculator scoreCalculator)
    {
        _rules = rules ?? throw new ArgumentNullException(nameof(rules));
        _scoreCalculator = scoreCalculator ?? throw new ArgumentNullException(nameof(scoreCalculator));
        _resolutionPlanner = new(new EnemyCardMaterialResolver(rules.PreferHandForCompose, rules.MaterialSupply is not null));
    }

    /// <summary>
    /// 从权威状态准备并提交一项冻结行动；拒绝候选只保留 RNG 推进。
    /// </summary>
    /// <param name="state">五牌区唯一权威状态。</param>
    /// <param name="context">当前战斗随机源和准备时评分投影。</param>
    /// <returns>已原子写入状态的冻结行动。</returns>
    public PreparedEnemyCardAction Prepare(
        EnemyCardCombatState state,
        EnemyPlanningContext context)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);
        if (state.PreparedAction is not null || state.RuntimePhase != EnemyCardRuntimePhase.Idle)
        {
            throw new InvalidOperationException("只有 Idle 且不存在冻结行动的状态才能准备新行动。");
        }

        if (state.FrozenPreparationCollection is not null || state.FrozenPreparationDelta is not null)
        {
            throw new InvalidOperationException("当前状态已经冻结准备周期，不能再次调用准备工厂。");
        }

        if (state.CurrentCards.Count > 0)
        {
            throw new InvalidOperationException("准备新行动前当前指标牌区必须为空。");
        }

        context.ResetAcceptedProjection();

        EnemyPreparationCycle preparationCycle = context.CreatePreparationCycle(state, context.RandomSource) ??
                                                  throw new InvalidOperationException("准备周期工厂返回了空对象。");
        state.StorePreparationCycle(preparationCycle);
        List<EnemyCandidateRejection> rejections = [];
        Exception? planningFailure = null;
        CompleteOverLockCandidate? fallback = null;

        for (int attempt = 1; attempt <= _rules.MaxCandidateAttempts; attempt++)
        {
            EnemyCardPlanningStateSnapshot candidate = state.CreatePlanningSnapshot();
            EnemyActionRecipe recipe;
            RecipeFillResult fill;
            try
            {
                recipe = SelectRecipe(state.LastMetric, state.CompletedActionCount, context.RandomSource);
                fill = FillRecipe(candidate, recipe, context.RandomSource);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException and not StackOverflowException)
            {
                planningFailure ??= exception;
                rejections.Add(new EnemyCandidateRejection(
                    attempt,
                    EnemyCandidateRejectionReason.PlanningFault,
                    $"候选选择或配方抽取失败：{exception.Message}"));
                continue;
            }

            if (fill.Selected.Count == 0 && state.RetainedCards.Count == 0)
            {
                rejections.Add(new EnemyCandidateRejection(
                    attempt,
                    EnemyCandidateRejectionReason.PlanningFault,
                    $"候选 {recipe.Metric} 卡组为空：抽牌堆、弃牌堆与保留区均无可出牌。"));
                continue;
            }

            IReadOnlyList<BaseEnemyCard> selected = fill.Selected;
            EnemyCardScore staticScore = _scoreCalculator.Calculate(selected, context.ScoreContext);
            bool staticOverLock = staticScore.Attack > _rules.StaticLocks.Attack ||
                                  staticScore.Total > _rules.StaticLocks.Total;

            try
            {
                FrozenCandidate frozen = FreezeCandidate(state, candidate, selected, preparationCycle.Delta, context.RandomSource);
                EnemyProjectionInitialState projectionInitialState = frozen.InitialState;
                PreparedEnemyCardSource[] sources = frozen.Sources;
                EnemyFrozenEffectiveCardState[] effectiveStates = frozen.EffectiveStates;
                EnemySoftLockDiagnostic provisionalDiagnostic = new(
                    staticScore,
                    new EnemyActionRiskScore(decimal.Zero, decimal.Zero, decimal.Zero, decimal.Zero),
                    _rules.StaticLocks,
                    _rules.FullLocks,
                    attempt,
                    rejections,
                    EnemyCandidateCommitMode.WithinLocks,
                    projectionIsComplete: false);
                PreparedEnemyCardAction provisionalAction = new(
                    recipe.Metric,
                    state.RetainedCards,
                    selected,
                    sources,
                    provisionalDiagnostic,
                    frozen.Delta,
                    effectiveStates,
                    state.ActivePhase);
                EnemyActionProjectionInput projectionInput = context.CreateProjectionInput(
                    state,
                    provisionalAction,
                    projectionInitialState,
                    _rules.StepLimit);
                LiveActionProjection projection = _projectionService.Project(provisionalAction, projectionInput);
                if (!projection.IsComplete || projection.RiskScore is null)
                {
                    string diagnostic = projection.RiskScore is null
                        ? "完整投影没有生成风险分。"
                        : string.Join(" ", projection.Diagnostics);
                    rejections.Add(new EnemyCandidateRejection(
                        attempt,
                        EnemyCandidateRejectionReason.IncompleteProjection,
                        string.IsNullOrWhiteSpace(diagnostic) ? "完整投影未完成。" : diagnostic));
                    continue;
                }

                EnemyActionRiskScore fullScore = projection.RiskScore;
                decimal damageForLimits = EnemyActionDamageRange.Measure(
                    provisionalAction, projection, _rules.ExcludeRetainedFromLimits);
                decimal rangeDistance = _rules.DamageRange?.Distance(damageForLimits) ?? 0m;
                decimal attackForLimits = _rules.ExcludeRetainedFromLimits ? damageForLimits : fullScore.AttackRisk;
                bool fullOverLock = attackForLimits > _rules.FullLocks.Attack || rangeDistance > 0m ||
                                    fullScore.TotalRisk > _rules.FullLocks.Total;
                bool overAnyLock = staticOverLock || fullOverLock;
                EnemyCandidateCommitMode commitMode = overAnyLock
                    ? EnemyCandidateCommitMode.ForcedOverLock
                    : EnemyCandidateCommitMode.WithinLocks;
                EnemySoftLockDiagnostic finalDiagnostic = new(
                    staticScore,
                    fullScore,
                    _rules.StaticLocks,
                    _rules.FullLocks,
                    attempt,
                    rejections,
                    commitMode,
                    projectionIsComplete: true,
                    projection.Diagnostics);
                PreparedEnemyCardAction action = new(
                    recipe.Metric,
                    state.RetainedCards,
                    selected,
                    sources,
                    finalDiagnostic,
                    frozen.Delta,
                    effectiveStates,
                    state.ActivePhase);
                if (overAnyLock)
                {
                    EnemyCandidateRejection rejection = new(
                        attempt,
                        staticOverLock
                            ? EnemyCandidateRejectionReason.StaticOverLock
                            : EnemyCandidateRejectionReason.FullOverLock,
                        staticOverLock
                            ? $"候选 {recipe.Metric} 静态超锁：Attack={staticScore.Attack}, Total={staticScore.Total}。"
                            : $"候选 {recipe.Metric} 完整超锁：Attack={fullScore.AttackRisk}, Total={fullScore.TotalRisk}。");
                    if (fallback is null || rangeDistance < fallback.RangeDistance)
                    {
                        fallback = new CompleteOverLockCandidate(attempt, candidate, action, projection, rangeDistance);
                    }
                    rejections.Add(rejection);
                    continue;
                }

                state.ExtendPreparationDelta(action.PreActionInventoryDelta);
                state.CommitPreparedAction(candidate, action);
                context.StoreAcceptedProjection(projection);
                return action;
            }
            catch (Exception exception) when (exception is not OutOfMemoryException and not StackOverflowException)
            {
                planningFailure ??= exception;
                rejections.Add(new EnemyCandidateRejection(
                    attempt,
                    EnemyCandidateRejectionReason.PlanningFault,
                    $"候选 {recipe.Metric} 完整冻结或投影失败：{exception.Message}"));
            }
        }

        if (fallback is not null)
        {
            EnemySoftLockDiagnostic fallbackDiagnostic = fallback.Action.SoftLockDiagnostic;
            PreparedEnemyCardAction fallbackAction = new(
                fallback.Action.Metric,
                fallback.Action.RetainedPrefix,
                fallback.Action.MetricCards,
                fallback.Action.Sources,
                new EnemySoftLockDiagnostic(
                    fallbackDiagnostic.StaticScore,
                    fallbackDiagnostic.FullScore,
                    fallbackDiagnostic.StaticLocks,
                    fallbackDiagnostic.FullLocks,
                    _rules.MaxCandidateAttempts,
                    rejections.Where(rejection => rejection.Attempt != fallback.Attempt),
                    EnemyCandidateCommitMode.ForcedOverLock,
                    projectionIsComplete: true,
                    fallbackDiagnostic.ProjectionDiagnostics),
                fallback.Action.PreActionInventoryDelta,
                fallback.Action.EffectiveCardStates.Values,
                fallback.Action.Phase);
            state.ExtendPreparationDelta(fallbackAction.PreActionInventoryDelta);
            state.CommitPreparedAction(fallback.Candidate, fallbackAction);
            context.StoreAcceptedProjection(fallback.Projection);
            return fallbackAction;
        }

        string faultDiagnostic =
            $"候选上限内没有可提交的完整行动。{string.Join(" ", rejections.Select(rejection =>
                $"#{rejection.Attempt}/{rejection.Reason}:{rejection.Diagnostic}"))}";
        state.MarkFault(faultDiagnostic);
        throw new EnemyCandidatePlanningException(faultDiagnostic, rejections, planningFailure);
    }

    private FrozenCandidate FreezeCandidate(EnemyCardCombatState state, EnemyCardPlanningStateSnapshot candidate,
        IReadOnlyList<BaseEnemyCard> selected, EnemyPreparedPreActionInventoryDelta initialDelta,
        IEnemyCardRandomSource random)
    {
        EnemyPreparedPreActionInventoryDelta delta = initialDelta;
        EnemyPlanningReplayRandom replayRandom = new(random);
        for (int supplied = 0; supplied <= _rules.StepLimit; supplied++)
        {
            replayRandom.Rewind();
            EnemyPreparedPlanningState transaction = state.CreatePreparedPlanningState(candidate, delta);
            EnemyProjectionInitialState initial = CreateProjectionInitialState(state.ActivePhase, transaction);
            EnemyEffectiveCardLedger ledger = new();
            try
            {
                PreparedEnemyCardSource[] retained = state.RetainedCards.Select(card =>
                    _resolutionPlanner.PlanSource(card, checked(transaction.GetReplayCount(card.InstanceKey) + 1),
                        transaction, replayRandom, _rules.StepLimit, ledger)).ToArray();
                EnemyEffectiveCardLedger metricLedger = _rules.ExcludeRetainedFromLimits ? new() : ledger;
                PreparedEnemyCardSource[] sources = retained.Concat(selected.Select(card =>
                    _resolutionPlanner.PlanSource(card, checked(transaction.GetReplayCount(card.InstanceKey) + 1),
                        transaction, replayRandom, _rules.StepLimit, metricLedger))).ToArray();
                return new(delta, initial, sources, ledger.States.Values
                    .Concat(ReferenceEquals(metricLedger, ledger) ? [] : metricLedger.States.Values).ToArray());
            }
            catch (EnemyMaterialSupplyRequiredException) when (_rules.MaterialSupply is not null)
            {
                long sequence = checked(state.CollectionInventory.NextSequence + delta.AddedAvailable.Count);
                delta = new([.. delta.AddedAvailable, new EnemyCollectionInstance(_rules.MaterialSupply, sequence)]);
            }
        }
        throw new InvalidOperationException("素材补足超出本轮步骤预算，拒绝公开不完整行动。");
    }

    private sealed record FrozenCandidate(EnemyPreparedPreActionInventoryDelta Delta,
        EnemyProjectionInitialState InitialState, PreparedEnemyCardSource[] Sources,
        EnemyFrozenEffectiveCardState[] EffectiveStates);

    private sealed record CompleteOverLockCandidate(
        int Attempt,
        EnemyCardPlanningStateSnapshot Candidate,
        PreparedEnemyCardAction Action,
        LiveActionProjection Projection,
        decimal RangeDistance);

    private static EnemyProjectionInitialState CreateProjectionInitialState(
        EnemyCardPhase phase,
        EnemyPreparedPlanningState planningState)
    {
        static IEnumerable<EnemyProjectedCardZoneState> Map(
            IEnumerable<BaseEnemyCard> cards,
            EnemyCardZone zone) => cards.Select(card => new EnemyProjectedCardZoneState(
                card.InstanceKey,
                card.CardId,
                zone,
                card.SourcePhase,
                card.CarryAcrossPhase,
                card.ReplayCount));

        return new EnemyProjectionInitialState(
            phase,
            cards: Map(planningState.DrawPile, EnemyCardZone.Draw)
                .Concat(Map(planningState.CurrentCards, EnemyCardZone.Current))
                .Concat(Map(planningState.RetainedCards, EnemyCardZone.Retained))
                .Concat(Map(planningState.DiscardPile, EnemyCardZone.Discard))
                .Concat(Map(planningState.ExhaustPile, EnemyCardZone.Exhaust)),
            availableCollections: planningState.CollectionInventory.Available,
            consumedCollections: planningState.CollectionInventory.Consumed);
    }

    /// <summary>
    /// 优先使用固定开场序列；之后从排除 LastMetric 的集合中按正整数权重选择配方。
    /// </summary>
    /// <param name="lastMetric">上次已提交指标；首回合为空。</param>
    /// <param name="completedActionCount">已结算行动数；候选重试不推进开场序列。</param>
    /// <param name="randomSource">战斗随机源。</param>
    /// <returns>本候选使用的指标配方。</returns>
    private EnemyActionRecipe SelectRecipe(
        EnemyActionMetric? lastMetric,
        int completedActionCount,
        IEnemyCardRandomSource randomSource)
    {
        if (completedActionCount < _rules.OpeningMetrics.Count)
        {
            EnemyActionMetric opening = _rules.OpeningMetrics[completedActionCount];
            return _rules.WeightedRecipes.Single(recipe => recipe.Recipe.Metric == opening).Recipe;
        }

        EnemyWeightedActionRecipe[] available = _rules.WeightedRecipes
            .Where(weightedRecipe =>
                lastMetric is null || weightedRecipe.Recipe.Metric != lastMetric.Value)
            .OrderBy(weightedRecipe => weightedRecipe.Recipe.Metric)
            .ToArray();
        if (available.Length == 0)
        {
            throw new InvalidOperationException("后续回合排除 LastMetric 后没有可选行动指标。");
        }

        int selectedWeight = randomSource.NextIndex(checked(available.Sum(recipe => recipe.Weight)));
        foreach (EnemyWeightedActionRecipe weightedRecipe in available)
        {
            if (selectedWeight < weightedRecipe.Weight)
            {
                return weightedRecipe.Recipe;
            }

            selectedWeight -= weightedRecipe.Weight;
        }

        throw new InvalidOperationException("加权行动指标选择未能解析有效配方。");
    }

    /// <summary>
    /// 严格按配方左到右抽取牌，缺少匹配时从非空抽牌堆随机兜底。
    /// </summary>
    /// <param name="candidate">本候选独占的牌区事务副本。</param>
    /// <param name="recipe">固定槽位配方。</param>
    /// <param name="randomSource">战斗随机源。</param>
    /// <returns>按槽位顺序选中的互异实例。</returns>
    private static RecipeFillResult FillRecipe(
        EnemyCardPlanningStateSnapshot candidate,
        EnemyActionRecipe recipe,
        IEnemyCardRandomSource randomSource)
    {
        List<BaseEnemyCard> selected = new(recipe.Slots.Count);
        ComposeMaterialBindingState materialBindings = new(recipe.EnforceComposeMaterialBindings);
        foreach (EnemyActionSlotRule slot in recipe.Slots)
        {
            // 只有抽牌堆为空才回洗；没有任何可抽牌时省略当前槽，继续打出已抽牌。
            EnsureDrawAvailable(candidate, randomSource);
            if (candidate.DrawPile.Count == 0)
            {
                continue;
            }

            CardType? requiredMaterialType = null;
            bool hasMaterialRequest = slot.MustMatchSelectedComposeMaterial &&
                                      materialBindings.TryPeek(out requiredMaterialType);
            int[] matchingIndices = candidate.DrawPile
                .Select((card, index) => (card, index))
                .Where(pair => MatchesPreference(pair.card, slot, selected,
                    recipe.Constraints, requiredMaterialType))
                .Select(pair => pair.index).ToArray();
            // 标签、定义集合、作词数量与素材类型都是抽牌偏好。无匹配时整堆随机。
            int chosenIndex = matchingIndices.Length > 0
                ? matchingIndices[randomSource.NextIndex(matchingIndices.Length)]
                : randomSource.NextIndex(candidate.DrawPile.Count);
            BaseEnemyCard chosen = candidate.DrawPile[chosenIndex];
            candidate.DrawPile.RemoveAt(chosenIndex);
            candidate.CurrentCards.Add(chosen);
            selected.Add(chosen);
            if (hasMaterialRequest)
            {
                materialBindings.Consume();
            }
            else if (!slot.MustMatchSelectedComposeMaterial)
            {
                materialBindings.RegisterSource(chosen);
            }
        }

        // 素材是否足够由冻结结算决定；无法作词不影响其他牌执行。
        return new RecipeFillResult(Array.AsReadOnly(selected.ToArray()));
    }

    /// <summary>在随机兜底之前匹配槽位偏好；此谓词不限制随机兜底。</summary>
    private static bool MatchesPreference(
        BaseEnemyCard card,
        EnemyActionSlotRule slot,
        IReadOnlyList<BaseEnemyCard> selected,
        EnemyCandidateConstraints constraints,
        CardType? requiredMaterialType)
    {
        if (slot.AllowedDefinitionIds is not null && !slot.AllowedDefinitionIds.Contains(card.CardId))
        {
            return false;
        }
        if (slot.RequiredTag is not null && !card.Definition.Tags.HasFlag(slot.RequiredTag.Value))
        {
            return false;
        }
        if (requiredMaterialType is not null && card.CardModel.Type != requiredMaterialType)
        {
            return false;
        }
        return IsWithinConstraints(selected.Append(card), constraints);
    }
    /// <summary>验证加入一张牌后的 Compose 结构计数没有超过阶段配方上限。</summary>
    private static bool IsWithinConstraints(
        IEnumerable<BaseEnemyCard> cards,
        EnemyCandidateConstraints constraints)
    {
        BaseEnemyCard[] snapshot = cards.ToArray();
        int composeSources = snapshot.Count(IsComposeSource);
        int immediateAttackComposeSources = snapshot.Count(card =>
            IsComposeSource(card) &&
            card.CardModel.Type == CardType.Attack);
        int composeSourcesProducingImmediateAttack = snapshot.Count(card =>
            IsComposeSource(card) &&
            (card.EffectClasses & EnemyCardEffectClass.ImmediateAttackProducer) != EnemyCardEffectClass.None);
        return composeSources <= constraints.MaxComposeSources &&
               immediateAttackComposeSources <= constraints.MaxImmediateAttackComposeSources &&
               composeSourcesProducingImmediateAttack <= constraints.MaxComposeSourcesProducingImmediateAttack;
    }

    private static bool IsComposeSource(BaseEnemyCard card) =>
        card.Definition.MaterialRequests.Any(request => request.PaymentKind == EnemyMaterialPaymentKind.Compose);

    /// <summary>按来源、request、requirement 与 Count 顺序保存尚未绑定的 Compose 素材单位。</summary>
    private sealed class ComposeMaterialBindingState
    {
        private readonly bool _enabled;
        private readonly Queue<CardType> _pending = new();

        public ComposeMaterialBindingState(bool enabled)
        {
            _enabled = enabled;
        }

        public bool HasPending => _pending.Count > 0;
        public int PendingCount => _pending.Count;

        public bool TryPeek(out CardType? cardType)
        {
            if (_pending.TryPeek(out CardType required))
            {
                cardType = required;
                return true;
            }

            cardType = null;
            return false;
        }

        public void Consume() => _pending.Dequeue();

        public void RegisterSource(BaseEnemyCard source)
        {
            if (!_enabled)
            {
                return;
            }

            foreach (EnemyMaterialRequest request in source.Definition.MaterialRequests)
            {
                if (request.PaymentKind != EnemyMaterialPaymentKind.Compose)
                {
                    continue;
                }

                foreach (EnemyMaterialRequirement requirement in request.Requirements)
                {
                    CardType required = requirement.CardType ?? throw new InvalidOperationException(
                        "Compose request 的需求必须具有确定 CardType。");
                    for (int count = 0; count < requirement.Count; count++)
                    {
                        _pending.Enqueue(required);
                    }
                }
            }
        }
    }

    /// <summary>
    /// 仅当抽牌堆为空时把弃牌堆回洗；非空抽牌堆绝不为匹配标签提前回洗。
    /// </summary>
    /// <param name="candidate">候选事务副本。</param>
    /// <param name="randomSource">战斗随机源。</param>
    private static void EnsureDrawAvailable(
        EnemyCardPlanningStateSnapshot candidate,
        IEnemyCardRandomSource randomSource)
    {
        if (candidate.DrawPile.Count > 0 || candidate.DiscardPile.Count == 0)
        {
            return;
        }

        RecycleDiscard(candidate, randomSource);
    }

    private static void RecycleDiscard(
        EnemyCardPlanningStateSnapshot candidate,
        IEnemyCardRandomSource randomSource)
    {
        candidate.DrawPile.AddRange(candidate.DiscardPile);
        candidate.DiscardPile.Clear();
        for (int index = candidate.DrawPile.Count - 1; index > 0; index--)
        {
            int swapIndex = randomSource.NextIndex(index + 1);
            (candidate.DrawPile[index], candidate.DrawPile[swapIndex]) =
                (candidate.DrawPile[swapIndex], candidate.DrawPile[index]);
        }
    }

    private sealed record RecipeFillResult(IReadOnlyList<BaseEnemyCard> Selected);

}
