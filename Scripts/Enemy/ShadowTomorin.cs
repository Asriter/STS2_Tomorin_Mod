using BaseLib.Audio;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using STS2_Tomorin_Mod.Audio;
using STS2_Tomorin_Mod.Enemy.CardIntents;
using STS2_Tomorin_Mod.Patch;
using STS2_Tomorin_Mod.Powers;

namespace STS2_Tomorin_Mod.Enemy;

/// <summary>使用一个自循环 CardIntent 状态完成三阶段迁移的影灯首领。</summary>
public sealed class ShadowTomorin : BaseCardIntentMonsterModel
{
    public const string StateId = "SHADOW_TOMORIN_CARD_LOOP";

    public const string FutureTransitionStateId = "SHADOW_TOMORIN_FUTURE_TRANSITION";
    private bool _futureEndingTransitionEnabled;
    private bool _futureEndingTransitionCompleted;
    private MoveState? _futureTransitionState;

    /// <summary>仅完整直面未来遭遇显式启用，普通路线不受影响。</summary>
    public bool IsFutureEndingTransitionEnabled => _futureEndingTransitionEnabled;

    /// <summary>灾厄在死亡钩子之前决定是否销毁视觉；未来分支提交替换前始终保留。</summary>
    public override bool ShouldDisappearFromDoom =>
        !_futureEndingTransitionEnabled || _futureEndingTransitionCompleted;

    /// <summary>在 mutable 实例加入房间和生成状态机前配置完整结局入口。</summary>
    public void EnableFutureEndingTransition()
    {
        AssertMutable();
        if (MoveStateMachine is not null)
            throw new InvalidOperationException("未来结局入口必须在生成状态机前配置。");
        _futureEndingTransitionEnabled = true;
    }

    /// <summary>真实死亡后仅切换无意图自循环并隐藏旧血条、交互和意图，不在此启动转场。</summary>
    public void WaitForFutureEndingTransition()
    {
        if (!_futureEndingTransitionEnabled || !Creature.IsDead || _futureTransitionState is null)
            throw new InvalidOperationException("普通影灯尚未处于可等待未来转场的真实死亡状态。");
        SetMoveImmediate(_futureTransitionState, forceTransition: true);
        if (Creature.GetCreatureNode() is { } node)
        {
            node.SetIsInteractable(false, changeVisibilityImmediately: true);
            node.IntentContainer.Hide();
        }
    }

    /// <summary>替换提交后允许原版 PerformMove 移除逻辑尸体，不主动清空 CombatState。</summary>
    internal void CompleteFutureEndingTransition() => _futureEndingTransitionCompleted = true;

    /// <summary>专用敌人 Move 是唯一演出入口；死亡回调与玩家出牌期间不调用它。</summary>
    private Task PerformFutureEndingTransitionAsync(IReadOnlyList<Creature> targets) =>
        (Creature.GetPower<ShadowTomorinFutureTransitionPower>() ??
         throw new InvalidOperationException("未来转场缺少保留尸体的能力实例。")).Transition.RunAsync(Creature);

    private CardIntentMoveState? _cardState;
    private EnemyMaxDamageReceivedPower? _damageGate;
    private readonly ShadowTomorinDamageSchedule _damageSchedule = new();
    private EnemyCardPhase _nextPhaseAfterDamageSchedule;
    private int _lastDialogueRound;

    public override int MinInitialHp => ShadowTomorinBalance.MaxHp;
    public override int MaxInitialHp => ShadowTomorinBalance.MaxHp;
    public override string? CustomVisualPath =>
        "res://STS2_Tomorin_Mod/scenes/creature_visuals/enemies/ShadowTomorin.tscn";

    /// <summary>获取本场战斗从入场到死亡始终复用的唯一卡牌状态。</summary>
    public CardIntentMoveState CardState => _cardState ?? throw new InvalidOperationException(
        "影灯状态机尚未生成。");

    /// <summary>沿用普通影灯非攻击牌的施法表现，不改变卡牌结算。</summary>
    protected internal override Task BeforeCardIntentUnitExecutionAsync(
        BaseEnemyCard card, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return !card.Definition.Tags.HasFlag(EnemyCardTag.Attack) && Creature.IsAlive
            ? CreatureCmd.TriggerAnim(Creature, "Cast", 0.25f)
            : Task.CompletedTask;
    }

    /// <summary>保留原有卡组状态，仅未来入口额外注册真实死亡后的专用自循环状态。</summary>
    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        ShadowTomorinDeck.EnsureRegistered();
        _cardState = RegisterCardIntentState(CardIntentMoveState.Create(
            StateId,
            this,
            ShadowTomorinDeck.DeckId,
            ShadowTomorinBalance.MaxEffectiveCards,
            createPreparationCycle: CreatePreparationCycle,
            createPlanningProjectionInput: CreatePlanningProjectionInput,
            rules: ShadowTomorinRules.ForPhase(EnemyCardPhase.Phase1)));
        _cardState.FollowUpState = _cardState;
        if (!_futureEndingTransitionEnabled)
            return new MonsterMoveStateMachine([_cardState], _cardState);
        _futureTransitionState = new MoveState(FutureTransitionStateId, PerformFutureEndingTransitionAsync)
        {
            MustPerformOnceBeforeTransitioning = true
        };
        _futureTransitionState.FollowUpState = _futureTransitionState;
        return new MonsterMoveStateMachine([_cardState, _futureTransitionState], _cardState);
    }

    /// <summary>完整保留普通影灯初始伤害计划，仅未来入口安装隐藏尸体保留能力。</summary>
    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        if (_futureEndingTransitionEnabled)
        {
            await PowerCmd.Apply<ShadowTomorinFutureTransitionPower>(
                new ThrowingPlayerChoiceContext(), Creature, 1m, Creature, null, silent: true);
        }
        if (!Creature.HasPower<DuckAndCoverPower>())
        {
            await PowerCmd.Apply<DuckAndCoverPower>(
                new ThrowingPlayerChoiceContext(), Creature, 1m, Creature, null);
        }
        _damageGate = await BeginDamageScheduleAsync(
            ShadowTomorinBalance.Phase1DamageAllowance,
            ShadowTomorinBalance.Phase1DamageTurnCount,
            EnemyCardPhase.Phase2);
    }

    /// <summary>在第一、三、五个敌方回合开始时播放对应台词，同一轮只播放一次。</summary>
    public override async Task BeforeSideTurnStart(PlayerChoiceContext choiceContext, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        await base.BeforeSideTurnStart(choiceContext, side, participants, combatState);
        if (side != CombatSide.Enemy || !Creature.IsAlive ||
            !ReferenceEquals(Creature.CombatState, combatState) ||
            _lastDialogueRound == combatState.RoundNumber)
            return;

        string? dialogue = combatState.RoundNumber switch
        {
            1 => "start",
            3 => "pendingPhaseTwo",
            5 => "pendingPhaseThree",
            _ => null
        };
        if (dialogue is null)
            return;
        
        _lastDialogueRound = combatState.RoundNumber;
        TalkCmd.Play(new LocString("monsters", $"{Id.Entry}.moves.{dialogue}"), Creature, VfxColor.Purple);
        //播放对应语音
        switch (combatState.RoundNumber)
        {
            case 1:
                CustomAudioController.PlaySfx("Shadow-phase1-1.wav");
                break;
            case 3:
                CustomAudioController.PlaySfx("Shadow-phase1-2.wav");
                break;
            case 5:
                CustomAudioController.PlaySfx("Shadow-phase1-3.wav");
                break;
        }
    }

    /// <summary>
    /// 伤害门回调只登记下一阶段，不重置战斗、不换 MoveState，也不接触当前公开行动。
    /// </summary>
    public void RequestNextPhase(EnemyCardPhase phase)
    {
        EnemyCardPhase expected = CardState.CombatState.ActivePhase switch
        {
            EnemyCardPhase.Phase1 => EnemyCardPhase.Phase2,
            EnemyCardPhase.Phase2 => EnemyCardPhase.Phase3,
            _ => EnemyCardPhase.None
        };
        if (phase != expected)
        {
            throw new InvalidOperationException(
                $"影灯当前阶段 {CardState.CombatState.ActivePhase} 只能请求 {expected}，不能请求 {phase}。");
        }

        CardState.RequestPhase(phase);
    }

    /// <summary>只在行动完全结算后的 Idle 安全点补充下一回合额度或提交待处理阶段。</summary>
    protected internal override async Task AfterCardIntentActionSettledAsync(
        CardIntentMoveState state,
        CancellationToken cancellationToken = default)
    {
        if (!ReferenceEquals(state, CardState))
        {
            throw new InvalidOperationException("影灯收到不属于自身唯一 CardIntent 状态的结算回调。");
        }

        ShadowTomorinDamageScheduleResult scheduleResult = _damageSchedule.SettleEnemyAction();
        switch (scheduleResult)
        {
            case ShadowTomorinDamageScheduleResult.None:
                return;

            case ShadowTomorinDamageScheduleResult.NextTurn:
                _damageGate = await ExtendDamageGateForNextTurnAsync();
                return;

            case ShadowTomorinDamageScheduleResult.PhaseComplete
                when _nextPhaseAfterDamageSchedule != EnemyCardPhase.None:
                await TransitionPendingPhaseAtIdleAsync(cancellationToken);
                return;

            case ShadowTomorinDamageScheduleResult.PhaseComplete:
                if (_damageGate is not null)
                {
                    await PowerCmd.Remove(_damageGate);
                    _damageGate = null;
                }

                return;

            default:
                throw new ArgumentOutOfRangeException(nameof(scheduleResult));
        }
    }

    /// <summary>
    /// 先构造无副作用候选，再依阶段安装状态与伤害门，最后一次性替换权威牌区。
    /// </summary>
    public async Task<bool> TransitionPendingPhaseAtIdleAsync(
        CancellationToken cancellationToken = default)
    {
        EnemyCardCombatState state = CardState.CombatState;
        if (state.PendingPhase == EnemyCardPhase.None)
        {
            return false;
        }

        if (state.RuntimePhase != EnemyCardRuntimePhase.Idle ||
            state.PreparedAction is not null ||
            state.ImmediateResolutionStack.Count != 0)
        {
            return false;
        }

        cancellationToken.ThrowIfCancellationRequested();
        EnemyCardPhaseTransitionCandidate candidate = CardState.BuildPendingPhaseTransitionCandidate();
        ThrowingPlayerChoiceContext context = new();
        switch ((candidate.From, candidate.To))
        {
            case (EnemyCardPhase.Phase1, EnemyCardPhase.Phase2):
            {
                EnemyMaxDamageReceivedPower oldGate = _damageGate ??
                    throw new InvalidOperationException("P1→P2 迁移缺少仍在生效的零额度伤害门。");
                EnemyMaxDamageReceivedPower nextGate = await BeginDamageScheduleAsync(
                    ShadowTomorinBalance.Phase2DamageAllowance,
                    ShadowTomorinBalance.Phase2DamageTurnCount,
                    EnemyCardPhase.Phase3);
                await PowerCmd.Apply<ShadowTomoriFormPower>(
                    context,
                    Creature,
                    1m,
                    Creature,
                    null);
                if (!ReferenceEquals(oldGate, nextGate))
                {
                    await PowerCmd.Remove(oldGate);
                }

                _damageGate = nextGate;
                break;
            }

            case (EnemyCardPhase.Phase2, EnemyCardPhase.Phase3):
                ShadowTomoriFormPower form = Creature.GetPower<ShadowTomoriFormPower>() ??
                    throw new InvalidOperationException("P2→P3 迁移缺少影灯形态。");
                form.AddPhaseThreeEntryResources(candidate);
                EnemyMaxDamageReceivedPower phaseThreeGate = await BeginDamageScheduleAsync(
                    ShadowTomorinBalance.Phase3DamageAllowance,
                    ShadowTomorinBalance.Phase3DamageTurnCount,
                    EnemyCardPhase.None);
                if (_damageGate is not null && !ReferenceEquals(_damageGate, phaseThreeGate))
                {
                    await PowerCmd.Remove(_damageGate);
                }

                _damageGate = phaseThreeGate;
                break;

            default:
                throw new InvalidOperationException(
                    $"影灯不支持阶段迁移 {candidate.From}→{candidate.To}。");
        }

        CardState.ApplyPhaseTransition(candidate);
        return true;
    }

    /// <summary>以实际最大生命为唯一缩放源，并统一使用远离零点的中点舍入。</summary>
    public static decimal ScaleDamageAllowance(decimal baseAllowance, decimal actualMaxHp)
    {
        if (baseAllowance < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(baseAllowance));
        }

        if (actualMaxHp <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(actualMaxHp));
        }

        decimal scale = actualMaxHp / ShadowTomorinBalance.MaxHp;
        return decimal.Round(baseAllowance * scale, 0, MidpointRounding.AwayFromZero);
    }

    private async Task<EnemyMaxDamageReceivedPower> BeginDamageScheduleAsync(
        decimal baseAllowance,
        int damageTurnCount,
        EnemyCardPhase nextPhase)
    {
        decimal scaledAllowance = ScaleDamageAllowance(baseAllowance, Creature.MaxHp);
        _damageSchedule.Begin(scaledAllowance, damageTurnCount);
        _nextPhaseAfterDamageSchedule = nextPhase;
        return await ApplyCurrentTurnDamageGateAsync();
    }

    private async Task<EnemyMaxDamageReceivedPower> ExtendDamageGateForNextTurnAsync()
    {
        EnemyMaxDamageReceivedPower oldGate = _damageGate ??
            throw new InvalidOperationException("补充下一回合额度时缺少已耗尽的伤害门。");
        EnemyMaxDamageReceivedPower nextGate = await ApplyCurrentTurnDamageGateAsync();
        if (!ReferenceEquals(oldGate, nextGate))
        {
            await PowerCmd.Remove(oldGate);
        }

        return nextGate;
    }

    private async Task<EnemyMaxDamageReceivedPower> ApplyCurrentTurnDamageGateAsync()
    {
        EnemyMaxDamageReceivedPower power =
            await PowerCmd.Apply<EnemyMaxDamageReceivedPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                _damageSchedule.CurrentAllowance,
                Creature,
                null) ?? throw new InvalidOperationException("影灯伤害门应用后未返回 Power 实例。");
        power.RemoveAtEnemyTurnStartWhenDepleted = false;
        power.DamageCallBack = () =>
        {
            _damageSchedule.MarkDepleted();
            if (_damageSchedule.IsCurrentTurnFinal &&
                _nextPhaseAfterDamageSchedule != EnemyCardPhase.None)
            {
                RequestNextPhase(_nextPhaseAfterDamageSchedule);
            }
        };
        return power;
    }

    private EnemyPreparationCycle CreatePreparationCycle(
        EnemyCardCombatState state,
        IEnemyCardRandomSource randomSource)
    {
        if (state.ActivePhase == EnemyCardPhase.Phase1 ||
            !Creature.HasPower<ShadowTomoriFormPower>())
        {
            return new EnemyPreparationCycle(null, EnemyPreparedPreActionInventoryDelta.Empty);
        }

        ShadowTomoriFormPower form = Creature.GetPower<ShadowTomoriFormPower>() ??
            throw new InvalidOperationException("影灯形态标记存在但无法解析其实例。");
        return form.CreatePreparationCycle(
            state,
            randomSource,
            ShadowTomorinCollectionCatalog.WeightedDefinitions);
    }

    /// <summary>把准备与显示投影绑定到影灯及存活玩家的实时格挡和 Power 快照。</summary>
    private EnemyActionProjectionInput CreatePlanningProjectionInput(
        EnemyCardCombatState state,
        PreparedEnemyCardAction action,
        EnemyProjectionInitialState structuralState,
        int stepLimit)
    {
        static IReadOnlyDictionary<string, decimal> SnapshotPowers(
            MegaCrit.Sts2.Core.Entities.Creatures.Creature creature) =>
            creature.Powers
                .GroupBy(power => power.GetType().FullName ?? power.GetType().Name, StringComparer.Ordinal)
                .ToDictionary(
                    group => group.Key,
                    group => group.Sum(power => (decimal)power.Amount),
                    StringComparer.Ordinal);

        MegaCrit.Sts2.Core.Entities.Creatures.Creature[] players = CombatState.Players
            .Select(player => player.Creature)
            .Where(creature => creature.IsAlive)
            .ToArray();
        EnemySimulationTarget[] targets = players.Length == 0
            ? [new EnemySimulationTarget("PLANNING_TARGET", decimal.One, decimal.One)]
            : players.Select((_, index) =>
                new EnemySimulationTarget($"TARGET:{index}", decimal.One, decimal.One)).ToArray();
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, decimal>> targetPowers = players
            .Select((creature, index) => (Id: $"TARGET:{index}", Powers: SnapshotPowers(creature)))
            .ToDictionary(item => item.Id, item => item.Powers, StringComparer.Ordinal);
        EnemyProjectionInitialState liveState = new(
            structuralState.ActivePhase,
            Creature.Block,
            SnapshotPowers(Creature),
            targetPowers,
            structuralState.Cards,
            structuralState.AvailableCollections,
            structuralState.ConsumedCollections);
        EnemyCardContentDirectory directory = EnemyCardDeckRegistry.GetContentDirectory(state.DeckId);
        int initialTemplateCount = directory.GetPhase(action.Phase).InitialSourceInstanceCount;
        return new EnemyActionProjectionInput(
            targets,
            stepLimit,
            initialState: liveState,
            contentDirectory: directory,
            riskContext: new EnemyActionRiskContext(action.Phase, initialTemplateCount, directory));
    }
}
