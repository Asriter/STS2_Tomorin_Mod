using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.Capstones;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using STS2_Tomorin_Mod.Audio;

namespace STS2_Tomorin_Mod.Dialogue;

/// <summary>为单个剧情能力提供透明遮罩、原生气泡及低于菜单的局部表现层。</summary>
public partial class TurnDialogueOverlay : ColorRect, ITurnDialogueView
{
    private const double BubbleHoldSeconds = 999999999d;
    private readonly List<NSpeechBubbleVfx> _bubbles = [];
    private readonly List<NCreature> _animatedSpeakers = [];
    private Creature _owner = null!;
    private ICombatState? _combat;
    private NCombatRoom? _room;
    private NCreature? _ownerNode;
    private NGlobalUi? _globalUi;
    private NCapstoneContainer? _capstone;
    private NRunSubmenuStack? _submenuStack;
    private NModalContainer? _modal;
    private Node? _menuNextSibling;
    private Node? _menuPreviousSibling;
    private int _menuOriginalZ;
    private int _menuAppliedZ;
    private int _menuAppliedIndex;
    private bool _menuOrderChanged;
    private bool _menuZChanged;
    private int _modalOriginalZ;
    private int _modalAppliedZ;
    private bool _modalZChanged;
    private bool _open;
    private bool _destroyed;
    private bool _exitNotified;
    private bool _exitingTree;
    private bool _playedVoice;
    private ulong? _menuInputFrame;

    public event Action<double>? FrameAdvanced;
    public event Action? SkipRequested;
    public event Action? Exited;

    /// <summary>创建由持有者独占的透明遮罩，实际挂载延迟到首次打开。</summary>
    public static TurnDialogueOverlay Create(Creature owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        var overlay = new TurnDialogueOverlay
        {
            Name = "TurnDialogueOverlay",
            _owner = owner,
            _combat = owner.CombatState,
            Color = Colors.Transparent,
            Modulate = Colors.White,
            MouseFilter = MouseFilterEnum.Stop,
            FocusMode = FocusModeEnum.None,
            ProcessMode = ProcessModeEnum.Always,
            Visible = false
        };
        overlay.SetProcess(false);
        overlay.SetProcessInput(false);
        return overlay;
    }

    /// <summary>按需挂载到全局界面，并仅在本段播放期间订阅菜单及宿主退出事件。</summary>
    public void Open()
    {
        if (_destroyed || _exitNotified || _open)
            return;
        _globalUi = NRun.Instance?.GlobalUi;
        _room = NCombatRoom.Instance;
        _ownerNode = IsLive(_room) ? _room!.GetCreatureNode(_owner) : null;
        if (!IsLive(_globalUi) || !IsLive(_room) || !IsLive(_ownerNode) || !IsOwnerValid())
        {
            NotifyExited();
            return;
        }

        if (GetParent() is null)
            _globalUi!.AddChild(this);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _capstone = _globalUi!.CapstoneContainer;
        _submenuStack = _globalUi.SubmenuStack.Stack;
        _modal = NModalContainer.Instance;
        _capstone.Changed += OnMenusChanged;
        _submenuStack.StackModified += OnMenusChanged;
        if (IsInstanceValid(_modal))
        {
            _modal!.ChildEnteredTree += OnModalTreeChanged;
            _modal.ChildExitingTree += OnModalTreeChanged;
        }

        _room!.TreeExiting += OnHostInvalidated;
        _ownerNode!.TreeExiting += OnHostInvalidated;
        _open = true;
        int highestZ = 0;
        foreach (var child in _globalUi.GetChildren())
        {
            if (child is CanvasItem item && child != this)
                highestZ = Math.Max(highestZ, item.ZIndex);
        }

        ZIndex = Math.Clamp(highestZ + 1, 1, 4091);
        Show();
        SetProcess(true);
        SetProcessInput(true);
        RefreshLayerOrder();
    }

    /// <summary>先结束本句表现，再撤销本段临时订阅和菜单排序；重复调用不改变原版暂停状态。</summary>
    public void Close()
    {
        ClearLine();
        if (_open)
        {
            _open = false;
            if (IsInstanceValid(_capstone))
                _capstone!.Changed -= OnMenusChanged;
            if (IsInstanceValid(_submenuStack))
                _submenuStack!.StackModified -= OnMenusChanged;
            if (IsInstanceValid(_modal))
            {
                _modal!.ChildEnteredTree -= OnModalTreeChanged;
                _modal.ChildExitingTree -= OnModalTreeChanged;
            }

            if (IsInstanceValid(_room))
                _room!.TreeExiting -= OnHostInvalidated;
            if (IsInstanceValid(_ownerNode))
                _ownerNode!.TreeExiting -= OnHostInvalidated;
        }

        RestoreMenuOrder();
        RestoreModalOrder();
        _menuInputFrame = null;
        if (IsInstanceValid(this))
        {
            Hide();
            SetProcess(false);
            SetProcessInput(false);
        }
    }

    /// <summary>同时为实际说话者创建原生气泡，语音只播放一次，动作只请求原生触发。</summary>
    public void Present(DialogueLineDefinition line, DialoguePlaybackContext context)
    {
        ClearLine();
        if (!_open || !IsOwnerValid())
        {
            NotifyExited();
            return;
        }

        string text = DialogueTextResolver.Resolve(line.TextId, context,
            id => LocString.GetIfExists(id.Table, id.Key)?.GetFormattedText(),
            message => Log.Error(message));
        var speakers = line.Speaker == DialogueSpeaker.Self
            ? new[] { _owner }
            : _combat!.Players.Select(player => player.Creature)
                .Where(speaker => speaker.IsAlive && ReferenceEquals(speaker.CombatState, _combat))
                .Distinct().ToArray();
        foreach (var speaker in speakers)
        {
            var node = _room!.GetCreatureNode(speaker);
            if (!IsLive(node))
                continue;
            var bubble = NSpeechBubbleVfx.Create(text, speaker, BubbleHoldSeconds);
            if (bubble is not null)
            {
                IgnoreBubbleInput(bubble);
                bubble.ZIndex = 1;
                bubble.ProcessMode = ProcessModeEnum.Always;
                // 原生气泡在入树时用全局坐标定位，必须直接挂到已入树的剧情层。
                AddChild(bubble);
                _bubbles.Add(bubble);
            }

            if (!string.IsNullOrWhiteSpace(line.AnimationTrigger))
            {
                node!.SetAnimationTrigger(line.AnimationTrigger);
                _animatedSpeakers.Add(node);
            }
        }

        if (!string.IsNullOrWhiteSpace(line.VoiceId))
        {
            try
            {
                _playedVoice = CustomAudioController.TryPlaySfx(line.VoiceId);
            }
            catch (Exception exception)
            {
                Log.Warn($"[TurnDialogue] 可选语音 {line.VoiceId} 无法播放：{exception.Message}");
            }
        }
    }

    /// <summary>执行独立 BGM 指令；失败只记录日志，队列继续执行下一条指令。</summary>
    public void SwitchBgm(string bgmId, DialoguePlaybackContext context)
    {
        if (!_open || !IsOwnerValid())
        {
            NotifyExited();
            return;
        }

        if (string.IsNullOrWhiteSpace(bgmId))
        {
            CustomAudioController.StopMusic();
            return;
        }

        try
        {
            if (!CustomAudioController.TryPlayEncounterMusic(bgmId))
                Log.Warn(
                    $"[TurnDialogue] Power={context.PowerId} TurnIndex={context.TurnIndex} Side={context.Side} 无法切换 BGM：{bgmId}");
        }
        catch (Exception exception)
        {
            Log.Warn(
                $"[TurnDialogue] Power={context.PowerId} TurnIndex={context.TurnIndex} Side={context.Side} 无法切换 BGM：{bgmId}；{exception.Message}");
        }
    }

    /// <summary>同步隐藏并释放本句气泡，只停止本句发起的声音，并向触发过动作的角色请求待机。</summary>
    public void ClearLine()
    {
        foreach (var bubble in _bubbles)
        {
            if (!IsInstanceValid(bubble))
                continue;
            bubble.Hide();
            if (!bubble.IsQueuedForDeletion())
                bubble.QueueFree();
        }

        _bubbles.Clear();
        if (_playedVoice)
        {
            _playedVoice = false;
            CustomAudioController.CustomSfxPlayer.Stop();
        }

        foreach (var speaker in _animatedSpeakers)
        {
            if (IsLive(speaker))
                speaker.SetAnimationTrigger("Idle");
        }

        _animatedSpeakers.Clear();
    }

    /// <summary>幂等销毁当前能力拥有的界面，不释放共享音效播放器。</summary>
    public void Destroy()
    {
        if (_destroyed)
            return;
        _destroyed = true;
        Close();
        if (IsInstanceValid(this) && !IsQueuedForDeletion())
            QueueFree();
    }

    /// <summary>菜单打开时仍转发表现帧，并在持有者或战斗宿主失效时先清理再通知取消。</summary>
    public override void _Process(double delta)
    {
        if (!_open)
            return;
        if (!IsOwnerValid() || !IsLive(_globalUi) || !IsLive(_ownerNode))
        {
            NotifyExited();
            return;
        }

        RefreshLayerOrder();
        FrameAdvanced?.Invoke(delta);
    }

    /// <summary>只给实际可用的原生暂停按钮矩形让出鼠标命中，不放行整个顶栏。</summary>
    public override bool _HasPoint(Vector2 point)
    {
        if (!_open || !new Rect2(Vector2.Zero, Size).HasPoint(point))
            return false;
        var pause = _globalUi?.TopBar.Pause;
        if (!IsMenuOpen() && IsLive(pause) && pause!.IsVisibleInTree() && pause.IsEnabled &&
            pause.CanProcess() && pause.MouseFilter != MouseFilterEnum.Ignore)
        {
            Vector2 canvasPoint = GetGlobalTransformWithCanvas() * point;
            Vector2 pausePoint = pause.GetGlobalTransformWithCanvas().AffineInverse() * canvasPoint;
            if (new Rect2(Vector2.Zero, pause.Size).HasPoint(pausePoint))
                return false;
        }

        return true;
    }

    /// <summary>先消费当前鼠标事件再请求快进，菜单操作及关闭菜单的同次输入不触发快进。</summary>
    public override void _GuiInput(InputEvent inputEvent)
    {
        if (!_open)
            return;
        AcceptEvent();
        if (IsMenuOpen() || _menuInputFrame == Engine.GetProcessFrames())
            return;
        if (inputEvent is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
            SkipRequested?.Invoke();
    }

    /// <summary>菜单关闭时消费键盘及手柄战斗浏览输入，保留原版暂停与返回动作。</summary>
    public override void _Input(InputEvent inputEvent)
    {
        if (!_open)
            return;
        if (IsMenuOpen())
        {
            _menuInputFrame = Engine.GetProcessFrames();
            return;
        }

        if (inputEvent.IsAction(MegaInput.pauseAndBack) || inputEvent.IsAction(MegaInput.back))
            return;
        if (inputEvent is InputEventKey or InputEventJoypadButton or InputEventJoypadMotion or InputEventAction)
            GetViewport().SetInputAsHandled();
    }

    /// <summary>外部移出场景树时先清理自身表现与订阅，再通知播放者释放等待。</summary>
    public override void _ExitTree()
    {
        _exitingTree = true;
        if (_destroyed)
            Close();
        else
            NotifyExited();
    }

    /// <summary>递归关闭气泡场景全部控件的鼠标命中，使点击落到透明遮罩。</summary>
    private static void IgnoreBubbleInput(Node node)
    {
        if (node is Control control)
        {
            control.MouseFilter = MouseFilterEnum.Ignore;
            control.FocusMode = FocusModeEnum.None;
        }

        foreach (var child in node.GetChildren())
            IgnoreBubbleInput(child);
    }

    /// <summary>识别原生菜单及其设置、确认等子页面，不把普通浏览界面当作菜单。</summary>
    private bool IsMenuOpen()
    {
        return IsCapstoneMenuOpen() || IsInstanceValid(_modal) && _modal!.OpenModal is not null;
    }

    /// <summary>单独识别子菜单栈，避免仅有独立确认框时把普通浏览容器一起提升。</summary>
    private bool IsCapstoneMenuOpen()
    {
        return IsInstanceValid(_capstone) && IsInstanceValid(_globalUi) &&
               ReferenceEquals(_capstone!.CurrentCapstoneScreen, _globalUi!.SubmenuStack);
    }

    /// <summary>菜单或子页面变化时立即更新树顺序，并阻止同帧菜单输入误跳剧情。</summary>
    private void OnMenusChanged()
    {
        _menuInputFrame = Engine.GetProcessFrames();
        RefreshLayerOrder();
    }

    /// <summary>原生确认框入树时立即更新绘制层，确认框操作的同帧输入不触发剧情快进。</summary>
    private void OnModalTreeChanged(Node node)
    {
        OnMenusChanged();
    }

    /// <summary>同时维护绘制与命中顺序，只临时提升原生菜单容器，不放行普通战斗浏览界面。</summary>
    private void RefreshLayerOrder()
    {
        if (!_open || !IsLive(_globalUi) || GetParent() != _globalUi)
            return;
        RefreshModalOrder();
        bool menuOpen = IsCapstoneMenuOpen();
        if (!menuOpen)
            RestoreMenuOrder();
        int last = _globalUi!.GetChildCount() - 1;
        if (!menuOpen || _capstone!.GetParent() != _globalUi)
        {
            if (GetIndex() != last)
                _globalUi.MoveChild(this, last);
            return;
        }

        if (!_menuZChanged)
        {
            _menuOriginalZ = _capstone.ZIndex;
            _menuAppliedZ = ZIndex + 2;
            _capstone.ZIndex = _menuAppliedZ;
            _menuZChanged = true;
        }

        if (GetIndex() != last - 1 || _capstone.GetIndex() != last)
        {
            if (!_menuOrderChanged)
            {
                var siblings = _globalUi.GetChildren().Where(child => child != this).ToArray();
                int index = Array.IndexOf(siblings, _capstone);
                _menuPreviousSibling = index > 0 ? siblings[index - 1] : null;
                _menuNextSibling = index + 1 < siblings.Length ? siblings[index + 1] : null;
                _menuOrderChanged = true;
            }

            _globalUi.MoveChild(this, last);
            _globalUi.MoveChild(_capstone, last);
            _menuAppliedIndex = _capstone.GetIndex();
        }
    }

    /// <summary>只撤销仍保持本对象写入值的菜单排序，保留原生或并行代码的后续修改。</summary>
    private void RestoreMenuOrder()
    {
        if (IsInstanceValid(_capstone))
        {
            if (_menuZChanged && _capstone!.ZIndex == _menuAppliedZ)
                _capstone.ZIndex = _menuOriginalZ;
            if (_menuOrderChanged && !_exitingTree && IsLive(_globalUi) &&
                _capstone!.GetParent() == _globalUi && _capstone.GetIndex() == _menuAppliedIndex)
            {
                int current = _capstone.GetIndex();
                if (IsInstanceValid(_menuNextSibling) && _menuNextSibling!.GetParent() == _globalUi)
                {
                    int next = _menuNextSibling.GetIndex();
                    _globalUi!.MoveChild(_capstone, next - (current < next ? 1 : 0));
                }
                else if (IsInstanceValid(_menuPreviousSibling) && _menuPreviousSibling!.GetParent() == _globalUi)
                {
                    int previous = _menuPreviousSibling.GetIndex();
                    _globalUi!.MoveChild(_capstone, previous + (current > previous ? 1 : 0));
                }
            }
        }

        _menuOrderChanged = false;
        _menuZChanged = false;
        _menuNextSibling = null;
        _menuPreviousSibling = null;
    }

    /// <summary>独立确认框原生树顺序已位于运行场景之后，仅临时修正其绘制层。</summary>
    private void RefreshModalOrder()
    {
        if (!IsInstanceValid(_modal) || _modal!.OpenModal is null)
        {
            RestoreModalOrder();
            return;
        }

        if (_modalZChanged)
            return;
        _modalOriginalZ = _modal.ZIndex;
        _modalAppliedZ = Math.Max(_modalOriginalZ, ZIndex + 4);
        _modal.ZIndex = _modalAppliedZ;
        _modalZChanged = true;
    }

    /// <summary>只还原本对象仍持有的确认框绘制值，不覆盖其他代码的后续调整。</summary>
    private void RestoreModalOrder()
    {
        if (_modalZChanged && IsInstanceValid(_modal) && _modal!.ZIndex == _modalAppliedZ)
            _modal.ZIndex = _modalOriginalZ;
        _modalZChanged = false;
    }

    /// <summary>判断持有者仍属于原战斗并保有有效场景节点，避免新战斗复用旧遮罩。</summary>
    private bool IsOwnerValid()
    {
        return (CombatManager.Instance.IsInProgress || CombatManager.Instance.IsStarting) &&
               _owner.IsAlive && _combat is not null && ReferenceEquals(_owner.CombatState, _combat) &&
               _combat.Creatures.Contains(_owner) && IsLive(_room) && ReferenceEquals(NCombatRoom.Instance, _room);
    }

    /// <summary>确认节点尚未排队删除且仍在场景树中。</summary>
    private static bool IsLive(Node? node)
    {
        return IsInstanceValid(node) && !node!.IsQueuedForDeletion() && node.IsInsideTree();
    }

    /// <summary>持有者或房间节点退出时统一进入局部取消路径。</summary>
    private void OnHostInvalidated()
    {
        NotifyExited();
    }

    /// <summary>先撤掉界面、声音与订阅，再且仅通知一次外部退出。</summary>
    private void NotifyExited()
    {
        if (_exitNotified || _destroyed)
            return;
        _exitNotified = true;
        Close();
        Exited?.Invoke();
    }
}