using Godot;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Tomorin_Mod.Cards;
using STS2_Tomorin_Mod.Enemy.CardIntents;
using STS2_Tomorin_Mod.Commands;
using STS2_Tomorin_Mod.Patch;
using STS2_Tomorin_Mod.Powers;
using STS2_Tomorin_Mod.Relics;

namespace STS2_Tomorin_Mod.Enemy;

/// <summary>默认直接进入既有卡组；显式剧情入口先完成六招，玩家侧开始前再安装正式形态和伤害门。</summary>
public sealed class TrueShadowTomorin : BaseCardIntentMonsterModel
{
    public const string StateId = "TRUE_SHADOW_TOMORIN_CARD_LOOP";
    public const string FinaleStateId = "TRUE_SHADOW_TOMORIN_FINALE";
    public const int FinaleAttackDamage = 999999;
    public const int FinaleHp = 999999;
    public const string StoryDebuffAStateId = "TRUE_SHADOW_STORY_DEBUFF_A";
    public const string StoryDebuffBStateId = "TRUE_SHADOW_STORY_DEBUFF_B";
    public const string StoryDebuffCStateId = "TRUE_SHADOW_STORY_DEBUFF_C";
    public const string StoryMultiAttackStateId = "TRUE_SHADOW_STORY_MULTI_ATTACK";
    public const string StoryBufferAttackStateId = "TRUE_SHADOW_STORY_BUFFER_ATTACK";
    public const string StoryAttackAnimationStateId = "TRUE_SHADOW_STORY_ATTACK_ANIMATION";
    private CardIntentMoveState? _cardState;
    private MoveState? _finaleState;
    private EnemyMaxDamageReceivedPower? _damageGate;
    private ShadowTomorinDamageSchedule _schedule = new();
    private MoveState[] _storyStates = [];
    private Task? _normalCombatStartTask;
    private Task? _entranceTask;
    private Task? _storyRelicGrantTask;
    private bool _scheduleStarted;
    private bool _entranceCompleted;
    public bool IsStoryEntrance { get; private set; }
    public bool IsNormalCombatStarted { get; private set; }
    public bool IsAwaitingFinale { get; private set; }
    public bool IsStoryProtected => IsStoryEntrance && !IsNormalCombatStarted;
    public int StoryCompletedActionCount { get; private set; }
    public TrueShadowStoryConfig StoryConfiguration { get; private set; } = TrueShadowStoryConfig.Default;
    public IReadOnlyList<MoveState> StoryStates => Array.AsReadOnly(_storyStates);
    public bool IsEntranceCompleted => _entranceCompleted;
    public int ClearedGates => Math.Min(6, _schedule.CurrentTurnIndex);
    public CardIntentMoveState CardState => _cardState ?? throw new InvalidOperationException("真·影灯状态机尚未生成。");
    public override int MinInitialHp => TrueShadowTomorinRules.MaxHp;
    public override int MaxInitialHp => TrueShadowTomorinRules.MaxHp;
    public override string? CustomVisualPath => "res://STS2_Tomorin_Mod/scenes/creature_visuals/enemies/TrueShadowTomorin.tscn";
    public override bool ShouldDisappearFromDoom => !IsStoryProtected && !IsNormalCombatStarted;

    /// <summary>仅在入房前开启剧情，禁止已生成状态机后撤回正式战斗初始化。</summary>
    public void ConfigureStoryEntrance(TrueShadowStoryConfig? configuration = null)
    {
        AssertMutable();
        if (MoveStateMachine is not null || IsNormalCombatStarted)
            throw new InvalidOperationException("剧情入口必须在真影灯加入房间之前配置。");
        TrueShadowStoryConfig selected = configuration ?? TrueShadowStoryConfig.Default;
        selected.Validate();
        StoryConfiguration = selected;
        IsStoryEntrance = true;
    }

    /// <summary>为每个可变怪物创建独立运行状态，禁止多个战斗共享额度计划、任务或剧情状态引用。</summary>
    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _cardState = null;
        _finaleState = null;
        _damageGate = null;
        _schedule = new ShadowTomorinDamageSchedule();
        _storyStates = [];
        _normalCombatStartTask = null;
        _entranceTask = null;
        _storyRelicGrantTask = null;
        _scheduleStarted = false;
        _entranceCompleted = false;
        IsNormalCombatStarted = false;
        IsAwaitingFinale = false;
        StoryCompletedActionCount = 0;
    }

    /// <summary>正式规划仍只读取既有卡组完成数；剧情完成数不得参与固定开场规则。</summary>
    protected internal override EnemyCardPlanningRules? GetCardIntentPlanningRules(CardIntentMoveState state) =>
        TrueShadowTomorinRules.ForState(ClearedGates, state.CombatState.CompletedActionCount, state.CombatState.RetainedCards.Count);

    /// <summary>注册原卡组及六个独立剧情状态；首招必须实际执行一次，防止转场后的原生准备将其跳过。</summary>
    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        TrueShadowTomorinDeck.EnsureRegistered();
        _cardState = RegisterCardIntentState(CardIntentMoveState.Create(StateId, this, TrueShadowTomorinDeck.DeckId,
            TrueShadowTomorinRules.MaxEffectiveCards, createPreparationCycle: TrueShadowFormPower.CreatePreparationCycle,
            createPlanningProjectionInput: CreatePlanningProjectionInput, rules: TrueShadowTomorinRules.ForState(0, 0)));
        _cardState.FollowUpState = _cardState;
        _finaleState = new MoveState(FinaleStateId, FinaleAttackAsync, new SingleAttackIntent(FinaleAttackDamage));
        _finaleState.FollowUpState = _finaleState;
        if (!IsStoryEntrance)
            return new MonsterMoveStateMachine([_cardState, _finaleState], _cardState);
        TrueShadowStoryConfig config = StoryConfiguration;
        _storyStates =
        [
            new MoveState(StoryDebuffAStateId, StoryDebuffAAsync, new DebuffIntent()),
            new MoveState(StoryDebuffBStateId, StoryDebuffBAsync, new DebuffIntent()),
            new MoveState(StoryDebuffCStateId, StoryDebuffCAsync, new DebuffIntent()),
            new MoveState(StoryMultiAttackStateId, StoryMultiAttackAsync, new MultiAttackIntent(decimal.ToInt32(config.MultiAttackDamage), config.MultiAttackHitCount)),
            new MoveState(StoryBufferAttackStateId, StoryBufferAttackAsync, new SingleAttackIntent(decimal.ToInt32(config.BufferAttackDamage))),
            new MoveState(StoryAttackAnimationStateId, StoryAttackAnimationAsync, new BuffIntent())
        ];
        for (int index = 0; index < _storyStates.Length; index++)
        {
            _storyStates[index].MustPerformOnceBeforeTransitioning = true;
            _storyStates[index].FollowUpState = index + 1 < _storyStates.Length ? _storyStates[index + 1] : _cardState;
        }
        return new MonsterMoveStateMachine([.. _storyStates, _cardState, _finaleState], _storyStates[0]);
    }

    /// <summary>直接模式保留入房正式开场；剧情模式不安装形态、不准备卡牌、不消耗正式额度。</summary>
    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        if (!IsStoryEntrance)
            await BeginNormalCombatAsync();
        else if (NCombatRoom.Instance?.GetCreatureNode(Creature) is { } node)
            node.Visuals.Visible = false;
    }

    /// <summary>第六次敌方演出完成后，在下一次玩家回合开始时进入正式战斗。</summary>
    public override async Task BeforeSideTurnStart(PlayerChoiceContext choiceContext, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (!IsStoryProtected || !Creature.IsAlive || _storyStates.Length == 0 ||
            side != CombatSide.Player || !ReferenceEquals(Creature.CombatState, combatState)) return;
        if (StoryCompletedActionCount == _storyStates.Length)
            await BeginNormalCombatAsync();
    }

    /// <summary>演出第六个玩家回合在回合开始效果结算后、进入出牌阶段前发放遗物和召唤牌。</summary>
    public override Task AfterAutoPrePlayPhaseEnteredLate(PlayerChoiceContext choiceContext, Player player)
    {
        if (!IsStoryProtected || !Creature.IsAlive || !player.Creature.IsAlive || StoryCompletedActionCount != 5 ||
            !ReferenceEquals(Creature.CombatState, player.Creature.CombatState)) return Task.CompletedTask;

        return _storyRelicGrantTask ??= GrantStoryRelicsAsync(choiceContext);
    }

    /// <summary>先为所有存活玩家安装限制，再逐件等待获得、闪光与对应召唤牌入手。</summary>
    private async Task GrantStoryRelicsAsync(PlayerChoiceContext choiceContext)
    {
        foreach (var player in CombatState.Players.Where(player => player.Creature.IsAlive))
        {
            int requiredCards = GoodEndingCompanionTurnLockPower.RequiredCardsMask(player);
            if (requiredCards == 0) continue;
            var turnLock = await PowerCmd.Apply<GoodEndingCompanionTurnLockPower>(
                choiceContext, player.Creature, requiredCards, Creature, null, silent: true)
                ?? throw new InvalidOperationException("先古遗物发放前未能安装结束回合限制。");
            turnLock.ReserveCompanionCardSlots();
        }
        await GrantBandRelicAsync<GoodEndingAnonGuitar>();
        await GrantBandRelicAsync<GoodEndingTakiDrum>();
        await GrantBandRelicAsync<GoodEndingRaanaGuitar>();
        await GrantBandRelicAsync<GoodEndingSoyoBass>();
    }

    private async Task GrantBandRelicAsync<TRelic>() where TRelic : GoodEndingRelic
    {
        foreach (var player in CombatState.Players)
        {
            if (!player.Creature.IsAlive || player.Relics.OfType<TRelic>().Any()) continue;
            RelicModel relic = ModelDb.Relic<TRelic>().ToMutable();
            using var transition = EndingRelicInventoryVfxPatch.RegisterTransition(player, relic);
            await RelicCmd.Obtain(relic, player);
        }
    }

    private async Task RemoveBandRelicsAsync<TRelic>() where TRelic : RelicModel
    {
        foreach (var player in CombatState.Players)
        foreach (var relic in player.Relics.OfType<TRelic>().ToArray())
            await RelicCmd.Remove(relic);
    }

    /// <summary>共享一次正式开场任务；成功安装形态和第一道伤害门之后才解除剧情免伤和灾厄免疫。</summary>
    public Task BeginNormalCombatAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (IsNormalCombatStarted) return Task.CompletedTask;
        if (_normalCombatStartTask is null || _normalCombatStartTask.IsFaulted || _normalCombatStartTask.IsCanceled)
            _normalCombatStartTask = BeginNormalCombatCoreAsync();
        return _normalCombatStartTask;
    }

    /// <summary>按可重试里程碑初始化原卡组形态与额度，任何命令失败时继续保持剧情保护。</summary>
    private async Task BeginNormalCombatCoreAsync()
    {
        if (Creature.GetPower<TrueShadowFormPower>() is null)
            _ = await PowerCmd.Apply<TrueShadowFormPower>(new ThrowingPlayerChoiceContext(), Creature, 1, Creature, null)
                ?? throw new InvalidOperationException("真影灯正式开场未能安装形态能力。");
        if (!_scheduleStarted)
        {
            _schedule.Begin(Creature.MaxHp, TrueShadowTomorinRules.DamageWindows);
            _scheduleStarted = true;
        }
        if (_damageGate is null) _damageGate = await ApplyGate();
        IsNormalCombatStarted = true;
        if (IsStoryEntrance) SetMoveImmediate(CardState, true);
    }

    /// <summary>剧情期对本实例所有正常生命损失免伤，保留可选中和普通减益接收能力。</summary>
    public override decimal ModifyHpLostAfterOstyLate(Creature target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, DamagePreviewTiming timing) =>
        (IsStoryProtected || IsAwaitingFinale) && ReferenceEquals(target, Creature) && amount > 0m ? 0m : amount;

    /// <summary>截断剧情期本实例的灾厄首次施加及正向加层；其他 Power 和负向变化保持原生规则。</summary>
    public override bool TryModifyPowerAmountReceived(PowerModel canonicalPower, Creature target, decimal amount,
        Creature? applier, out decimal modifiedAmount)
    {
        bool prevent = (IsStoryProtected || IsAwaitingFinale) && ReferenceEquals(target, Creature) && canonicalPower is DoomPower && amount > 0m;
        modifiedAmount = prevent ? 0m : amount;
        return prevent;
    }

    /// <summary>正式战斗最后致死改为终曲；先古诗超绊通过原生强制击杀完成真正死亡。</summary>
    public override bool ShouldDie(Creature creature) =>
        !ReferenceEquals(creature, Creature) || (!IsStoryProtected && !IsNormalCombatStarted);

    /// <summary>阻止死亡后立即恢复有效生命；终曲只赠卡一次，多段攻击或再次 Kill 不会重复触发。</summary>
    public override async Task AfterPreventingDeath(Creature creature)
    {
        if (!ReferenceEquals(creature, Creature)) return;
        if (IsStoryProtected)
            await CreatureCmd.SetCurrentHp(creature, Math.Max(creature.CurrentHp, 1));
        else if (IsNormalCombatStarted)
        {
            await CreatureCmd.SetMaxAndCurrentHp(Creature, FinaleHp);
            if (IsAwaitingFinale) return;
            IsAwaitingFinale = true;
            Creature.HpDisplay = HpDisplay.InfiniteWithoutNumbers;
            await PowerCmd.Remove<DoomPower>(Creature);
            if (_damageGate is not null) await PowerCmd.Remove(_damageGate);
            _damageGate = null;
            MoveState finale = _finaleState ?? throw new InvalidOperationException("真影灯终曲状态尚未生成。");
            CardState.FollowUpState = finale;
            SetMoveImmediate(finale, true);
            foreach (var player in CombatState.Players.Where(player => player.Creature.IsAlive && player.PlayerCombatState is not null))
            {
                CardModel card = CombatState.CreateCard<UtakotobaAncient>(player);
                await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, player);
            }
        }
    }

    private Task FinaleAttackAsync(IReadOnlyList<Creature> targets) =>
        DamageCmd.Attack(FinaleAttackDamage).FromMonster(this).Execute(null);

    /// <summary>演出第一招移除爱音和立希的普通遗物。</summary>
    private async Task StoryDebuffAAsync(IReadOnlyList<Creature> targets)
    {
        await RemoveBandRelicsAsync<AnonGuitar>();
        await RemoveBandRelicsAsync<TakiDrum>();
        
        await PowerCmd.Apply<TrueShadowDrawPower>(new ThrowingPlayerChoiceContext(), targets, 5, Creature, null);
        await PowerCmd.Apply<TrueShadowEnergyPower>(new ThrowingPlayerChoiceContext(), targets, 3, Creature, null);
        
        CompleteStoryAction(0);
    }

    /// <summary>演出第二招移除乐奈的普通遗物。</summary>
    private async Task StoryDebuffBAsync(IReadOnlyList<Creature> targets)
    {
        await RemoveBandRelicsAsync<RaanaGuitar>();
        await PowerCmd.Apply<TrueShadowDamagePower>(new ThrowingPlayerChoiceContext(), targets, 9, Creature, null);
        
        CompleteStoryAction(1);
    }

    /// <summary>开始攻击前清空玩家四个战斗牌区和当前全部增益，保留永久卡组与减益。</summary>
    private async Task StoryDebuffCAsync(IReadOnlyList<Creature> targets)
    {
        await PowerCmd.Apply<TrueShadowSevenCardsPower>(new ThrowingPlayerChoiceContext(), targets, 1, Creature, null);
        
        await RemoveBandRelicsAsync<SoyoBase>();
        foreach (var player in CombatState.Players)
        {
            if (player.PlayerCombatState is { } state)
            {
                CardModel[] cards = state.DrawPile.Cards.Concat(state.DiscardPile.Cards)
                    .Concat(state.ExhaustPile.Cards).Concat(state.Hand.Cards).ToArray();
                await CardPileCmd.RemoveFromCombat(cards);
            }
            foreach (PowerModel power in player.Creature.Powers
                         .Where(power => power.TypeForCurrentAmount == PowerType.Buff).ToArray())
                await PowerCmd.Remove(power);
        }
        CompleteStoryAction(2);
    }

    /// <summary>安装持续保命，以固定节奏完整结算原生多段攻击；每刀动画立即触发，不等待轨道完成。</summary>
    private async Task StoryMultiAttackAsync(IReadOnlyList<Creature> targets)
    {
        var context = new ThrowingPlayerChoiceContext();
        List<StoryLockHpPower> protections = [];
        foreach (Creature target in targets.Where(target => target.IsPlayer && target.IsAlive))
        {
            StoryLockHpPower power = await PowerCmd.Apply<StoryLockHpPower>(context, target, 1, Creature, null)
                ?? throw new InvalidOperationException("剧情多段攻击未能获得保命能力。");
            power.ConfigureMinimumHp(StoryConfiguration.MinimumHp);
            protections.Add(power);
        }
        var pacer = new StorySlashPacer();
        int slashIndex = 0;
        try
        {
            await DamageCmd.Attack(StoryConfiguration.MultiAttackDamage).WithHitCount(StoryConfiguration.MultiAttackHitCount)
                .FromMonster(this).WithNoAttackerAnim().BeforeDamage(async () =>
                {
                    await pacer.BeforeHit();
                    foreach (StoryLockHpPower power in protections) power.PrepareStorySlash(Creature, slashIndex);
                    slashIndex++;
                    await CreatureCmd.TriggerAnim(Creature, "Attack", 0f);
                }).Execute(null);
        }
        finally
        {
            foreach (StoryLockHpPower power in protections) power.EndStorySlashes();
        }
        CompleteStoryAction(3);
    }

    /// <summary>先追加原版缓冲再实际执行原生单段攻击；已有缓冲与命中结算按本体规则处理。</summary>
    private async Task StoryBufferAttackAsync(IReadOnlyList<Creature> targets)
    {
        var context = new ThrowingPlayerChoiceContext();
        foreach (Creature target in targets.Where(target => target.IsPlayer && target.IsAlive))
            _ = await PowerCmd.Apply<BufferPower>(context, target, StoryConfiguration.BufferStacks, Creature, null)
                ?? throw new InvalidOperationException("剧情单段攻击未能获得原版缓冲。");
        await DamageCmd.Attack(StoryConfiguration.BufferAttackDamage).FromMonster(this).Execute(null);
        CompleteStoryAction(4);
    }

    /// <summary>正式开场前恢复永久卡组的战斗副本，加入四张先古支援牌后一同洗牌。</summary>
    private async Task StoryAttackAnimationAsync(IReadOnlyList<Creature> targets)
    {
        await CreatureCmd.TriggerAnim(Creature, "Attack", 0f);
        var context = new ThrowingPlayerChoiceContext();
        foreach (var player in CombatState.Players)
        {
            if (player.PlayerCombatState is null || player.Creature.IsDead) continue;
            CardModel[] cards =
            [
                .. player.Deck.Cards.Select(original =>
                {
                    CardModel copy = CombatState.CloneCard(original);
                    copy.DeckVersion = original;
                    return copy;
                })
            ];
            await CardPileCmd.Add(cards, PileType.Draw);
            await GrantStorySupportCardAsync<ShiningLightAheadSupport, GoodEndingAnonGuitar>(player);
            await GrantStorySupportCardAsync<AnswerAheadSupport, GoodEndingTakiDrum>(player);
            await GrantStorySupportCardAsync<AsYouWishSupport, GoodEndingRaanaGuitar>(player);
            await GrantStorySupportCardAsync<RainKeepsFallingSupport, GoodEndingSoyoBass>(player);
            await CardPileCmd.Shuffle(context, player);
        }
        CompleteStoryAction(5);
    }

    /// <summary>每张先古支援牌由对应遗物触发原版生效特效，入堆后再停顿半秒。</summary>
    private async Task GrantStorySupportCardAsync<TCard, TRelic>(Player player)
        where TCard : CardModel where TRelic : GoodEndingRelic
    {
        player.GetRelic<TRelic>()?.Flash();
        await CardPileCmd.Add(CombatState.CreateCard<TCard>(player), PileType.Draw);
        await StoryRewardPacer.AfterGrant();
    }

    /// <summary>仅成功完成的独立剧情招式可按顺序推进计数，重复或越序执行不能污染正式卡组。</summary>
    private void CompleteStoryAction(int expectedIndex)
    {
        if (!IsStoryProtected || StoryCompletedActionCount != expectedIndex)
            throw new InvalidOperationException("真影灯剧情行动发生重复或越序结算。");
        StoryCompletedActionCount++;
    }

    /// <summary>绑定独立骨骼的原生动画触发；Start 非循环播放 entrance，完成后接循环 idle-1。</summary>
    public override CreatureAnimator GenerateAnimator(MegaSprite controller)
    {
        AnimState idle = new("idle-1", true);
        AnimState entrance = new("entrance") { NextState = idle };
        CreatureAnimator animator = new(idle, controller);
        animator.AddAnyState("Idle", idle);
        animator.AddAnyState("Start", entrance);
        animator.AddAnyState("Cast", new AnimState("cast") { NextState = idle });
        animator.AddAnyState("Attack", new AnimState("attack") { NextState = idle });
        animator.AddAnyState("Hit", new AnimState("hurt") { NextState = idle });
        animator.AddAnyState("Dead", new AnimState("die"));
        return animator;
    }

    /// <summary>幂等等待本次原生入场真实完成；取消或资源错误不得冒充完成，也不以固定时长替代轨道信息。</summary>
    public Task PlayEntranceAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_entranceCompleted) return Task.CompletedTask;
        if (_entranceTask is null || _entranceTask.IsFaulted || _entranceTask.IsCanceled)
            _entranceTask = PlayEntranceCoreAsync(cancellationToken);
        return _entranceTask;
    }

    /// <summary>在 Godot 主线程订阅实际 entrance 完成信号并逐帧等待，任何退出都解除订阅。</summary>
    private async Task PlayEntranceCoreAsync(CancellationToken cancellationToken)
    {
        var node = NCombatRoom.Instance?.GetCreatureNode(Creature)
            ?? throw new InvalidOperationException("真影灯入场缺少战斗视觉节点。");
        MegaSprite sprite = node.Visuals.SpineBody
            ?? throw new InvalidOperationException("真影灯入场场景未加载独立 Spine 骨骼。");
        if (!sprite.HasAnimation("entrance") || !sprite.HasAnimation("idle-1"))
            throw new InvalidOperationException("真影灯资源缺少 entrance 或 idle-1，不能完成剧情入场。");
        bool completed = false;
        bool interrupted = false;
        Callable onCompleted = Callable.From<GodotObject, GodotObject, GodotObject>((_, _, nativeTrack) =>
        {
            using MegaTrackEntry track = new(nativeTrack);
            if (track.GetAnimationName() == "entrance" && !track.IsLoop()) completed = true;
        });
        Callable onInterrupted = Callable.From<GodotObject, GodotObject, GodotObject>((_, _, nativeTrack) =>
        {
            using MegaTrackEntry track = new(nativeTrack);
            if (track.GetAnimationName() == "entrance") interrupted = true;
        });
        sprite.ConnectAnimationCompleted(onCompleted);
        sprite.ConnectAnimationInterrupted(onInterrupted);
        try
        {
            await CreatureCmd.TriggerAnim(Creature, "Start", 0f);
            node.Visuals.Visible = true;
            using (MegaTrackEntry? track = sprite.GetAnimationState().GetCurrent(0))
            {
                if (track is null || track.GetAnimationName() != "entrance" || track.IsLoop())
                    throw new InvalidOperationException("真影灯 Start 未绑定原生非循环 entrance 轨道。");
            }
            while (!completed)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!GodotObject.IsInstanceValid(node) || !node.IsInsideTree() || Creature.CombatState is null)
                    throw new OperationCanceledException("真影灯入场期间已退出战斗。", cancellationToken);
                if (interrupted) throw new InvalidOperationException("真影灯 entrance 在真实完成前被其他动画中断。");
                await node.ToSignal(node.GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            cancellationToken.ThrowIfCancellationRequested();
            _entranceCompleted = true;
        }
        finally
        {
            if (GodotObject.IsInstanceValid(sprite.BoundObject))
            {
                sprite.DisconnectAnimationCompleted(onCompleted);
                sprite.DisconnectAnimationInterrupted(onInterrupted);
            }
        }
    }

    /// <summary>正式卡组非攻击单元执行前沿用原版施法表现，不参与剧情动作计数。</summary>
    protected internal override Task BeforeCardIntentUnitExecutionAsync(BaseEnemyCard card, CancellationToken cancellationToken = default) =>
        !card.Definition.Tags.HasFlag(EnemyCardTag.Attack) && Creature.IsAlive
            ? CreatureCmd.TriggerAnim(Creature, "Cast", 0.25f) : Task.CompletedTask;

    /// <summary>仅在正式卡组完整行动回到 Idle 后推进耗尽额度和既有阶段能力。</summary>
    protected internal override async Task AfterCardIntentActionSettledAsync(CardIntentMoveState state, CancellationToken cancellationToken = default)
    {
        if (!ReferenceEquals(state, CardState)) throw new InvalidOperationException("锁血推进收到其他敌人的卡牌状态。");
        if (IsAwaitingFinale) return;
        var result = _schedule.SettleEnemyAction();
        if (result == ShadowTomorinDamageScheduleResult.None) return;
        if (result == ShadowTomorinDamageScheduleResult.PhaseComplete)
        {
            if (_damageGate is not null) await PowerCmd.Remove(_damageGate);
            _damageGate = null;
            return;
        }
        var old = _damageGate;
        _damageGate = await ApplyGate();
        if (old is not null && !ReferenceEquals(old, _damageGate)) await PowerCmd.Remove(old);
        var ctx = new ThrowingPlayerChoiceContext();
        if (ClearedGates == 2)
            await PowerCmd.Apply<TrueShadowLockedHandPower>(ctx, CombatState.Players.Select(p => p.Creature).Where(p => p.IsAlive), 1, Creature, null);
        if (ClearedGates == 4)
            await PowerCmd.Apply<TrueShadowHandBlockPower>(ctx, Creature, 1, Creature, null);
    }
    /// <summary>安装当前计划对应的正式额度；关闭通用敌人回合自动移除并绑定 Idle 推进通知。</summary>
    private async Task<EnemyMaxDamageReceivedPower> ApplyGate()
    {
        var gate = await PowerCmd.Apply<EnemyMaxDamageReceivedPower>(new ThrowingPlayerChoiceContext(), Creature,
            _schedule.CurrentAllowance, Creature, null) ?? throw new InvalidOperationException("真·影灯未获得伤害门。");
        gate.RemoveAtEnemyTurnStartWhenDepleted = false;
        gate.DamageCallBack = _schedule.MarkDepleted;
        return gate;
    }
    /// <summary>从当前实体快照构建原卡组投影输入，不写入剧情计数或正式完成行动数。</summary>
    private EnemyActionProjectionInput CreatePlanningProjectionInput(
        EnemyCardCombatState state,
        PreparedEnemyCardAction action,
        EnemyProjectionInitialState structuralState,
        int stepLimit)
    {
        // 汇总同名能力并附加既有真影灯资源标记，供正式卡组投影使用。
        static IReadOnlyDictionary<string, decimal> SnapshotPowers(
            MegaCrit.Sts2.Core.Entities.Creatures.Creature creature)
        {
            Dictionary<string, decimal> result = creature.Powers
                .GroupBy(power => power.GetType().FullName ?? power.GetType().Name, StringComparer.Ordinal)
                .ToDictionary(
                    group => group.Key,
                    group => group.Sum(power => (decimal)power.Amount),
                    StringComparer.Ordinal);
            if (creature.GetPower<TrueShadowFormPower>()?.CountdownStarted == true)
                result[TrueShadowEffects.CountdownStarted] = 1;
            if (creature.Player?.PlayerCombatState is { } playerState)
            {
                result[TrueShadowEffects.MuteCards] = playerState.AllCards.Count(card => card is Cards.TrueShadowMute && card.Pile?.Type != MegaCrit.Sts2.Core.Entities.Cards.PileType.Exhaust);
                result[TrueShadowEffects.EchoCards] = playerState.AllCards.Count(card => card is Cards.TrueShadowEcho && card.Pile?.Type != MegaCrit.Sts2.Core.Entities.Cards.PileType.Exhaust);
            }
            return result;
        }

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
