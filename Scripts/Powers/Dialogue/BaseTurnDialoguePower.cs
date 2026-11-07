using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Tomorin_Mod.Commands;
using STS2_Tomorin_Mod.Dialogue;

namespace STS2_Tomorin_Mod.Powers.Dialogue;

/// <summary>承载单次战斗剧情的隐藏能力，按获得后的阵营切换次数调度自身脚本。</summary>
public abstract class BaseTurnDialoguePower : BasePowerModel
{
    private int _turnIndex;
    private CombatSide _lastSide;
    private IReadOnlyList<DialogueTurnBlock>? _script;
    private HashSet<int>? _remainingBlockIndices;
    private CancellationTokenSource? _lifetime;
    private TurnDialoguePlayback? _playback;
    private Creature? _dialogueOwner;
    private ICombatState? _dialogueCombat;
    private bool _initialized;
    private bool _removed;

    protected abstract IReadOnlyList<DialogueTurnBlock> DialogueScript { get; }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    protected override bool IsVisibleInternal => false;
    public override bool ShouldPlayVfx => false;
    public bool IsPlaying => !_removed && _playback?.IsPlaying == true;

    /// <summary>获得时独立初始化，并在正常施加命令链内等待初始剧情。</summary>
    public override async Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        if (_initialized || _removed)
            return;
        _initialized = true;
        _dialogueOwner = Owner;
        _dialogueCombat = Owner.CombatState;
        if (!DialoguePowerCmd.IsSupportedCombat(_dialogueCombat))
        {
            await PowerCmd.Remove(this);
            return;
        }

        _turnIndex = 0;
        _lastSide = _dialogueCombat!.CurrentSide;
        _script = DialogueScript.ToArray();
        _remainingBlockIndices = Enumerable.Range(0, _script.Count).ToHashSet();
        _lifetime = new CancellationTokenSource();
        _dialogueOwner.Died += OnOwnerDied;
        _dialogueCombat.CreaturesChanged += OnCreaturesChanged;
        CombatManager.Instance.CombatEnded += OnCombatEnded;
        try
        {
            await PlayCurrentIndexAsync();
        }
        catch
        {
            StopLocalPlayback();
            throw;
        }
    }

    /// <summary>只有真实阵营切换才递增局部计数，同阵营额外回合不重播。</summary>
    public override async Task BeforeSideTurnStart(PlayerChoiceContext choiceContext, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (!_initialized || _removed || !ReferenceEquals(combatState, _dialogueCombat) ||
            !DialoguePowerCmd.IsSupportedCombat(combatState) || side == _lastSide)
            return;
        _lastSide = side;
        _turnIndex++;
        try
        {
            await PlayCurrentIndexAsync();
        }
        catch
        {
            StopLocalPlayback();
            throw;
        }
    }

    /// <summary>外部或自动移除只做本地清理，不反向等待正在阻塞的调度任务。</summary>
    public override Task AfterRemoved(Creature oldOwner)
    {
        StopLocalPlayback();
        return Task.CompletedTask;
    }

    /// <summary>在回合钩子以外的战斗结束路径也释放本能力的资源。</summary>
    public override Task AfterCombatEnd(CombatRoom room)
    {
        StopLocalPlayback();
        return Task.CompletedTask;
    }

    /// <summary>延迟创建实际呈现端；行为测试可替换为可控的本地视图。</summary>
    protected virtual ITurnDialogueView CreateDialogueView()
    {
        return TurnDialogueOverlay.Create(Owner);
    }

    /// <summary>供原生房间退出或保存退出入口清理尚未创建遮罩的等待中能力。</summary>
    internal void CancelForCombatExit()
    {
        StopLocalPlayback();
    }

    /// <summary>按声明顺序播放当前边界的剩余块，全部处理完后正常移除能力。</summary>
    private async Task PlayCurrentIndexAsync()
    {
        if (_removed || _script is null || _remainingBlockIndices is null)
            return;
        var indices = Enumerable.Range(0, _script.Count)
            .Where(index => _remainingBlockIndices.Contains(index) &&
                _script[index].TurnIndex == _turnIndex &&
                (_script[index].Side is null || _script[index].Side == _lastSide))
            .ToArray();
        var instructions = indices.SelectMany(index => _script[index].Instructions).ToArray();
        if (instructions.Length > 0)
        {
            _playback ??= new TurnDialoguePlayback(CreateDialogueView());
            bool completed = await _playback.PlayQueueAsync(instructions,
                new DialoguePlaybackContext(GetType().FullName ?? GetType().Name, _turnIndex, _lastSide),
                _lifetime!.Token);
            if (_removed || !completed)
            {
                StopLocalPlayback();
                return;
            }
        }

        foreach (int index in indices)
            _remainingBlockIndices.Remove(index);
        if (!_removed && _remainingBlockIndices.Count == 0)
            await PowerCmd.Remove(this);
    }

    /// <summary>持有者死亡时取消本能力，避免等待没有后继表现帧的节点。</summary>
    private void OnOwnerDied(Creature creature)
    {
        StopLocalPlayback();
    }

    /// <summary>持有者离开原战斗时停止等待，不影响其他能力或共享播放器的生命周期。</summary>
    private void OnCreaturesChanged(ICombatState combatState)
    {
        if (_dialogueOwner is null || !combatState.Creatures.Contains(_dialogueOwner))
            StopLocalPlayback();
    }

    /// <summary>接收原生战斗结束事件，使尚在等待中的台词也能及时清理。</summary>
    private void OnCombatEnded(CombatRoom room)
    {
        StopLocalPlayback();
    }

    /// <summary>先撤回本能力的订阅和表现，再释放等待信号；多条退出路径可以重复调用。</summary>
    private void StopLocalPlayback()
    {
        if (_removed)
            return;
        _removed = true;
        if (_dialogueOwner is not null)
            _dialogueOwner.Died -= OnOwnerDied;
        if (_dialogueCombat is not null)
            _dialogueCombat.CreaturesChanged -= OnCreaturesChanged;
        CombatManager.Instance.CombatEnded -= OnCombatEnded;
        _playback?.Cancel();
        _lifetime?.Cancel();
        _lifetime?.Dispose();
        _lifetime = null;
    }
}
