using Godot;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using MegaCrit.Sts2.Core.TestSupport;

namespace STS2_Tomorin_Mod.Companions;

/// <summary>玩家节点拥有的纯视觉队友；不创建 Creature、不注册战斗单位。所有接口在 Godot 主线程调用。</summary>
public sealed partial class NCompanion : Node2D
{
    private NCombatRoom _room = null!;
    private NCreature _owner = null!;
    private ICombatState? _combat;
    private Marker2D _talkPosition = null!;
    private Node? _animationTarget;
    // MegaSprite.Dispose 会释放其 BoundObject 包装；场景拥有的 SpineSprite 必须保留长期包装。
    private MegaSprite? _spineSprite;
    private bool _localizedAnimations;
    private bool _dismissed;
    private NSpeechBubbleVfx? _speech;

    public string InstanceId { get; private set; } = "";
    public Node2D SceneRoot { get; private set; } = null!;
    public NSpeechBubbleVfx? CurrentSpeech => IsLive(_speech) ? _speech : null;
    public bool IsAvailable => !_dismissed && !TestMode.IsOn && !NonInteractiveMode.IsActive &&
        IsLive(this) && IsLive(_owner) && IsLive(_room) &&
        ReferenceEquals(NCombatRoom.Instance, _room) &&
        (CombatManager.Instance.IsStarting || CombatManager.Instance.IsInProgress) &&
        _owner.Entity.IsAlive && ReferenceEquals(_owner.Entity.CombatState, _combat);

    internal void Initialize(NCombatRoom room, NCreature owner, Node2D sceneRoot, string instanceId)
    {
        _room = room;
        _owner = owner;
        _combat = owner.Entity.CombatState;
        InstanceId = instanceId;
        SceneRoot = sceneRoot;
        // 场景可指定后排：把运行时包装也放到玩家绘制之前，避免负 ZIndex 沉到战斗背景下面。
        ShowBehindParent = sceneRoot.ShowBehindParent;
        // 保留场景根节点的 Position/Scale；它们就是相对玩家脚底的站位配置。
        AddChild(sceneRoot);
        _talkPosition = sceneRoot.GetNodeOrNull<Marker2D>("TalkPos")
            ?? throw new ArgumentException("队友场景根节点必须包含 Marker2D 子节点 TalkPos。", nameof(sceneRoot));
        _animationTarget = sceneRoot.GetNodeOrNull<AnimationPlayer>("AnimationPlayer")
            ?? (Node?)sceneRoot.GetNodeOrNull<Node2D>("Visuals");
        DisableInput(this);
    }

    public override void _Ready()
    {
        // 子场景的 _Ready 可能动态创建 Control，再关闭一次命中。
        DisableInput(this);
    }

    /// <summary>按资源中的动画名播放。loop=null 保留 Godot 资源的循环配置；Spine 默认为单次。</summary>
    public bool PlayAnimation(string animationName, bool? loop = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(animationName);
        if (!IsAvailable || !GodotObject.IsInstanceValid(_animationTarget))
            return false;
        if (_animationTarget is AnimationPlayer player)
        {
            if (!player.HasAnimation(animationName)) return false;
            if (loop.HasValue)
            {
                if (!_localizedAnimations)
                {
                    // AnimationLibrary/Animation 是共享资源；循环覆盖只修改本次召唤的副本。
                    foreach (StringName libraryName in player.GetAnimationLibraryList())
                    {
                        var copy = (AnimationLibrary)player.GetAnimationLibrary(libraryName).Duplicate(true);
                        player.RemoveAnimationLibrary(libraryName);
                        player.AddAnimationLibrary(libraryName, copy);
                    }
                    _localizedAnimations = true;
                }
                player.GetAnimation(animationName).LoopMode = loop.Value
                    ? Animation.LoopModeEnum.Linear : Animation.LoopModeEnum.None;
            }
            player.Stop();
            player.Play(animationName);
            return true;
        }
        if (_animationTarget is AnimatedSprite2D animated)
        {
            if (animated.SpriteFrames is null || !animated.SpriteFrames.HasAnimation(animationName)) return false;
            if (loop.HasValue)
            {
                if (!_localizedAnimations)
                {
                    animated.SpriteFrames = (SpriteFrames)animated.SpriteFrames.Duplicate(true);
                    _localizedAnimations = true;
                }
                animated.SpriteFrames.SetAnimationLoop(animationName, loop.Value);
            }
            animated.Stop();
            animated.Play(animationName);
            return true;
        }
        if (_animationTarget!.IsClass("SpineSprite"))
        {
            var sprite = _spineSprite ??= new MegaSprite(_animationTarget);
            if (!sprite.HasAnimation(animationName)) return false;
            using var state = sprite.GetAnimationState();
            state.SetAnimation(animationName, loop ?? false, 0);
            return true;
        }
        return false;
    }

    /// <summary>现有 Spine 队友攻击一次后排入循环待机，不创建新队友或等待战斗队列。</summary>
    public bool PlayAttackAnimation()
    {
        if (!IsAvailable || !GodotObject.IsInstanceValid(_animationTarget)) return false;
        if (!_animationTarget!.IsClass("SpineSprite")) return PlayAnimation("attack", loop: false);
        var sprite = _spineSprite ??= new MegaSprite(_animationTarget);
        if (!sprite.HasAnimation("attack") || !sprite.HasAnimation("idle_loop")) return false;
        using var state = sprite.GetAnimationState();
        state.SetAnimation("attack", loop: false, trackId: 0);
        state.AddAnimation("idle_loop", delay: 0f, loop: true, trackId: 0);
        return true;
    }

    /// <summary>弹出本体气泡；替换上句，不暂停战斗、不占用动作队列。返回 null 表示当前无可用视觉。</summary>
    public NSpeechBubbleVfx? Say(string text, double seconds = 3, DialogueSide side = DialogueSide.Left,
        VfxColor color = VfxColor.White)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        if (!double.IsFinite(seconds) || seconds <= 0)
            throw new ArgumentOutOfRangeException(nameof(seconds), "显示时长必须是正有限值。");
        if (!Enum.IsDefined(side)) throw new ArgumentOutOfRangeException(nameof(side));
        if (!IsAvailable || !IsLive(_talkPosition)) return null;
        var loadedAssets = PreloadManager.Cache.GetLoadedCacheAssets();
        if (NSpeechBubbleVfx.AssetPaths.Any(path => !loadedAssets.Contains(path)))
        {
            Log.Warn("[Companion] 对话气泡尚未预加载，已跳过本句，避免临时加载。");
            return null;
        }
        ClearSpeech();
        _speech = NSpeechBubbleVfx.Create(text, side, _talkPosition.GlobalPosition, seconds, color);
        if (_speech is not null)
        {
            DisableInput(_speech);
            // 原生气泡入树时设置 GlobalPosition。挂到嘴部锚点后，后续移动与缩放自动继承。
            _talkPosition.AddChild(_speech);
            DisableInput(_speech);
        }
        return _speech;
    }

    public NSpeechBubbleVfx? Say(LocString text, double seconds = 3, DialogueSide side = DialogueSide.Left,
        VfxColor color = VfxColor.White)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Say(text.GetFormattedText(), seconds, side, color);
    }

    public void ClearSpeech()
    {
        if (GodotObject.IsInstanceValid(_speech))
        {
            _speech!.Hide();
            if (!_speech.IsQueuedForDeletion()) _speech.QueueFree();
        }
        _speech = null;
    }

    /// <summary>立即隐藏并幂等释放。玩家／房间销毁时也会随父节点一起释放。</summary>
    public void Dismiss()
    {
        if (_dismissed) return;
        _dismissed = true;
        ClearSpeech();
        Hide();
        if (!IsQueuedForDeletion()) QueueFree();
    }

    public override void _ExitTree()
    {
        _dismissed = true;
        ClearSpeech();
    }

    private static bool IsLive(Node? node) => GodotObject.IsInstanceValid(node) &&
        !node!.IsQueuedForDeletion() && node.IsInsideTree();

    private static void DisableInput(Node node)
    {
        node.SetProcessInput(false);
        node.SetProcessUnhandledInput(false);
        node.SetProcessUnhandledKeyInput(false);
        if (node is Control control)
        {
            control.MouseFilter = Control.MouseFilterEnum.Ignore;
            control.FocusMode = Control.FocusModeEnum.None;
        }
        foreach (Node child in node.GetChildren()) DisableInput(child);
    }
}
