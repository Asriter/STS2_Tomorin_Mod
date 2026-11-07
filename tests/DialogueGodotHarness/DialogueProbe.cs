using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.Capstones;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using STS2_Tomorin_Mod.Dialogue;

/// <summary>在真实 Godot 场景树和输入分发中运行剧情界面及 Harmony 集成验收。</summary>
public partial class DialogueProbe : Control
{
    private readonly List<string> _failures = [];
    private int _checks;
    private int _underlayMouse;
    private int _underlayKeyboard;
    private int _pauseClicks;
    private Button _underlay = null!;
    private NPauseButton _pause = null!;
    private NGlobalUi _ui = null!;
    private NCombatRoom _room = null!;
    private NCapstoneContainer _capstone = null!;
    private NModalContainer _modal = null!;
    private NRunSubmenuStack _submenu = null!;
    private Creature _owner = null!;
    private NCreature _ownerNode = null!;
    private TurnDialogueOverlay _overlay = null!;
    private TestCombat _combat = null!;

    /// <summary>建立真实 Godot 控件树后执行输入、播放、清理及补丁验收。</summary>
    public override async void _Ready()
    {
        try
        {
            BuildSceneFixture();
            await NextFrames(3);
            await TestTransparentLayerAndInput();
            await TestIndependentModal();
            await TestPlaybackMenuAndSingleSkip();
            await TestQueuedBgmInstruction();
            await TestRepeatedCleanup();
            GD.Print($"TURN_DIALOGUE_GODOT_UI_PASS checks={_checks}");
            GetTree().Quit(_failures.Count == 0 ? 0 : 1);
        }
        catch (Exception exception)
        {
            _failures.Add(exception.ToString());
            foreach (string failure in _failures)
                GD.PushError(failure);
            GetTree().Quit(1);
        }
    }

    /// <summary>创建背景、全局 UI、暂停按钮、菜单和战斗角色等真实场景节点。</summary>
    private void BuildSceneFixture()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var background = new ColorRect
        {
            Name = "FixtureBackground",
            Color = new Color(0.23f, 0.41f, 0.67f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(background);

        _underlay = new Button { Name = "UnderlyingButton", Text = "Underlying", FocusMode = FocusModeEnum.All };
        _underlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _underlay.Pressed += () => _underlayMouse++;
        AddChild(_underlay);

        _ui = new NGlobalUi { Name = "GlobalUi", MouseFilter = MouseFilterEnum.Pass };
        _ui.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_ui);
        _underlay.ZIndex = 0;

        _capstone = new NCapstoneContainer { Name = "Capstone", MouseFilter = MouseFilterEnum.Stop };
        _capstone.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _capstone.Visible = false;
        _ui.AddChild(_capstone);
        _submenu = new NRunSubmenuStack { Name = "SubmenuStack", MouseFilter = MouseFilterEnum.Stop };
        _submenu.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _submenu.Visible = false;
        _capstone.AddChild(_submenu);

        _pause = new NPauseButton { Name = "Pause", Text = "Pause", Position = new Vector2(12, 12), Size = new Vector2(96, 38) };
        _pause.Pressed += () => _pauseClicks++;
        _ui.AddChild(_pause);
        _ui.TopBar = new TopBarStub { Pause = _pause };
        _ui.CapstoneContainer = _capstone;
        _ui.SubmenuStack = _submenu;
        NRun.Instance = new RunStub { GlobalUi = _ui };

        _modal = new NModalContainer { Name = "ModalContainer", ZIndex = 0 };
        _modal.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _modal.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_modal);
        NModalContainer.Instance = _modal;

        _room = new NCombatRoom { Name = "CombatRoom", MouseFilter = MouseFilterEnum.Ignore };
        _room.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_room);
        NCombatRoom.Instance = _room;
        _combat = new TestCombat();
        _owner = new Creature { CombatState = _combat };
        _combat.Creatures.Add(_owner);
        _ownerNode = new NCreature { Name = "Owner", Entity = _owner, MouseFilter = MouseFilterEnum.Ignore };
        _ownerNode.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _room.AddChild(_ownerNode);
        _room.CreatureNodes.Add(_ownerNode);
        _combat.Players.Add(new PlayerStub(_owner));
        _overlay = TurnDialogueOverlay.Create(_owner);
    }

    /// <summary>验证独立原生确认框通过真实树事件提升绘制层且同次关闭输入不跳句。</summary>
    private async Task TestIndependentModal()
    {
        var overlay = TurnDialogueOverlay.Create(_owner);
        overlay.Open();
        int skips = 0;
        int skipsBeforeInput = skips;
        Action countSkip = () => skips++;
        overlay.SkipRequested += countSkip;
        var dialog = new Button { Text = "Confirm", Position = new Vector2(250, 170), Size = new Vector2(220, 70) };
        int confirmations = 0;
        int confirmationsBeforeInput = confirmations;
        dialog.Pressed += () =>
        {
            confirmations++;
            _modal.OpenModal = null;
            dialog.QueueFree();
        };
        _modal.OpenModal = dialog;
        _modal.AddChild(dialog);
        await NextFrames(2);
        Check(_modal.ZIndex > overlay.ZIndex, "独立确认框没有通过真实树事件提升到剧情层之上。");
        PushClick(dialog.GetGlobalRect().GetCenter());
        Check(confirmations > confirmationsBeforeInput, "独立确认框未收到真实 Godot 鼠标操作。");
        Check(skips == skipsBeforeInput, "独立确认框关闭时的同次输入触发了剧情快进。");
        overlay.SkipRequested -= countSkip;
        overlay.Close();
        overlay.Destroy();
        await NextFrames(2);
    }

    /// <summary>验证透明遮罩不改变背景像素并实际截获底层鼠标和键盘操作。</summary>
    private async Task TestTransparentLayerAndInput()
    {
        Image baseline = GetViewport().GetTexture().GetImage();
        Color before = baseline.GetPixel(160, 120);
        _overlay.Open();
        await NextFrames(2);
        Color after = GetViewport().GetTexture().GetImage().GetPixel(160, 120);
        Check(before.IsEqualApprox(after), "透明剧情层改变了背景像素。");

        int pressesBeforeKey = _underlayMouse;
        _underlay.GrabFocus();
        PushKey(Key.Enter);
        Check(_underlayMouse == pressesBeforeKey, "剧情遮罩开启时键盘激活了底层按钮。");
        int underlayMouseBeforeClick = _underlayMouse;
        PushClick(new Vector2(180, 100));
        Check(_underlayMouse == underlayMouseBeforeClick, "剧情遮罩开启时鼠标点击落到了底层按钮。");

        int skips = 0;
        Action countSkip = () => skips++;
        _overlay.SkipRequested += countSkip;
        int pauseClicksBefore = _pauseClicks;
        int skipsBeforePause = skips;
        PushClick(_pause.GetGlobalRect().GetCenter());
        Check(_pauseClicks > pauseClicksBefore, "暂停按钮的实际区域没有让出鼠标命中。");
        Check(skips == skipsBeforePause, "点击暂停按钮误触发了剧情快进。");
        int skipsBeforeTopBar = skips;
        PushClick(new Vector2(150, 22));
        Check(skips > skipsBeforeTopBar, "暂停按钮以外的顶栏区域未被剧情遮罩拦截。");
        _overlay.SkipRequested -= countSkip;
        _overlay.Close();
    }

    /// <summary>验证菜单层级、同帧菜单关闭输入、菜单期间计时和逐句快进语义。</summary>
    private async Task TestPlaybackMenuAndSingleSkip()
    {
        _overlay = TurnDialogueOverlay.Create(_owner);
        var menuButton = new Button { Text = "Close menu", Position = new Vector2(220, 120), Size = new Vector2(180, 54) };
        _submenu.AddChild(menuButton);
        _submenu.Visible = true;
        _capstone.Visible = true;
        _capstone.CurrentCapstoneScreen = _submenu;
        _modal.MouseFilter = MouseFilterEnum.Ignore;

        var playback = new TurnDialoguePlayback(_overlay);
        DialogueLineDefinition first = Line("missing-first", 0.16);
        DialogueLineDefinition second = Line("missing-second", 3600.0);
        DialogueLineDefinition third = Line("missing-third", 3600.0);
        DialogueLineDefinition[] lines = [first, second, third];
        int bubblesBeforePlayback = NSpeechBubbleVfx.Created.Count;
        int completedLinesDuringMenu = lines.Length - 1;
        Action countSkip = () => _overlaySkipCount++;
        _overlay.SkipRequested += countSkip;
        Task<bool> queue = playback.PlayQueueAsync(lines, Context(), CancellationToken.None);
        await NextFrames(2);
        Check(_overlay.GetParent() == _ui, "播放时剧情层未挂入真实全局 UI 树。");
        Check(_overlay.GetIndex() < _capstone.GetIndex(), "原生子菜单没有排在剧情层上方。");

        for (int frame = 0; frame < 120 && NSpeechBubbleVfx.Created.Count - bubblesBeforePlayback < completedLinesDuringMenu; frame++)
            await NextFrames(1);
        Check(NSpeechBubbleVfx.Created.Any(bubble => GodotObject.IsInstanceValid(bubble) &&
                bubble.Text == DialogueTextResolver.MissingText && bubble.IsInsideTree()),
            "缺失文本没有通过生产 Resolver 显示兜底文本，或菜单打开期间表现帧未继续推进。");
        Check(Log.Errors.Any(message => message.Contains("missing-first", StringComparison.Ordinal)),
            "缺失文本没有通过生产 Resolver 记录具体键名。");
        int shownDuringMenu = NSpeechBubbleVfx.Created.Count;
        Check(shownDuringMenu - bubblesBeforePlayback >= completedLinesDuringMenu,
            $"菜单保持打开期间表现帧没有完成第一句并呈现下一句（气泡数 {shownDuringMenu - bubblesBeforePlayback}）。");

        int skipBeforeMenu = _overlaySkipCount;
        menuButton.Pressed += () =>
        {
            _capstone.CurrentCapstoneScreen = null;
            _capstone.NotifyChanged();
            _submenu.Visible = false;
        };
        PushClick(menuButton.GetGlobalRect().GetCenter());
        Check(_overlaySkipCount == skipBeforeMenu, "菜单操作或同次关闭菜单的输入触发了快进。");
        _submenu.NotifyModified();
        await NextFrames(2);

        int presented = NSpeechBubbleVfx.Created.Count;
        PushClick(new Vector2(360, 320));
        await NextFrames(2);
        Check(NSpeechBubbleVfx.Created.Count > presented, "一次遮罩点击没有推进到下一句。");
        Check(!queue.IsCompleted,
            "一次遮罩点击跨过多句或结束了当前句之后的队列。");
        int finalLineCount = NSpeechBubbleVfx.Created.Count;
        await NextFrames(2);
        PushClick(new Vector2(360, 320));
        bool completed = await AwaitTask(queue, 30);
        Check(completed && NSpeechBubbleVfx.Created.Count == finalLineCount,
            "最后一次点击没有只结束当前末句并完成播放队列。");
        _overlay.SkipRequested -= countSkip;
        Check(_overlay.GetParent() == _ui && !_overlay.Visible, "队列完成后可复用剧情层未隐藏或提前销毁。");

    }

    /// <summary>在实际 Overlay 上按队列切歌，失败后继续台词且不产生额外气泡或媒体请求。</summary>
    private async Task TestQueuedBgmInstruction()
    {
        var overlay = TurnDialogueOverlay.Create(_owner);
        var playback = new TurnDialoguePlayback(overlay);
        int bubbles = NSpeechBubbleVfx.Created.Count;
        int voices = STS2_Tomorin_Mod.Audio.CustomAudioController.PlayCount;
        int animations = _ownerNode.AnimationTriggerCount;
        var requests = STS2_Tomorin_Mod.Audio.CustomAudioController.BgmRequests;
        int before = requests.Count;
        Task<bool> queue = playback.PlayQueueAsync([
            Line("before-bgm", 3600),
            new DialogueBgmInstruction("phase-two"),
            new DialogueBgmInstruction("missing"),
            new DialogueBgmInstruction("broken"),
            Line("after-bgm", 3600)], Context(), CancellationToken.None);
        Check(requests.Count == before, "前句尚未结束就提前切换了 BGM。");
        PushClick(new Vector2(360, 320));
        await NextFrames(3);
        Check(requests.Skip(before).SequenceEqual(new[] { "phase-two", "missing", "broken" }),
            "队列未依序执行全部独立 BGM 指令。");
        Check(NSpeechBubbleVfx.Created.Count == bubbles + 2 && !queue.IsCompleted,
            "切歌指令创建了额外台词，或没有继续等待后一句。");
        Check(STS2_Tomorin_Mod.Audio.CustomAudioController.PlayCount == voices &&
              _ownerNode.AnimationTriggerCount == animations,
            "独立切歌指令触发了语音或动作。");
        Check(Log.Warnings.Any(message => message.Contains("missing")) &&
              Log.Warnings.Any(message => message.Contains("broken")),
            "切歌失败未记录具体曲目警告。");
        PushClick(new Vector2(360, 320));
        Check(await AwaitTask(queue, 30), "切歌后的台词不能正常结束队列。");
        playback.Cancel();
        Check(STS2_Tomorin_Mod.Audio.CustomAudioController.CurrentBgm == "phase-two",
            "对话结束或加载失败改变了最后成功播放的音乐。");
        await NextFrames(2);
    }

    /// <summary>重复清理与销毁并检查临时 Godot 信号连接均已配对移除。</summary>
    private async Task TestRepeatedCleanup()
    {
        int capAdded = _capstone.AddedCount;
        int subAdded = _submenu.AddedCount;
        int capRemoved = _capstone.RemovedCount;
        int subRemoved = _submenu.RemovedCount;
        int modalEntered = _modal.GetSignalConnectionList(Node.SignalName.ChildEnteredTree).Count;
        int modalExiting = _modal.GetSignalConnectionList(Node.SignalName.ChildExitingTree).Count;
        var overlay = TurnDialogueOverlay.Create(_owner);
        overlay.Open();
        Check(_capstone.AddedCount > capAdded && _submenu.AddedCount > subAdded,
            "打开剧情层没有恰好订阅菜单变化事件。");
        overlay.ClearLine();
        overlay.ClearLine();
        overlay.Close();
        overlay.Close();
        Check(_capstone.RemovedCount > capRemoved && _submenu.RemovedCount > subRemoved,
            "重复关闭后仍有菜单变化事件订阅残留。");
        Check(_modal.GetSignalConnectionList(Node.SignalName.ChildEnteredTree).Count == modalEntered &&
              _modal.GetSignalConnectionList(Node.SignalName.ChildExitingTree).Count == modalExiting,
            "重复关闭后仍有确认框树事件订阅残留。");
        overlay.Destroy();
        overlay.Destroy();
        await NextFrames(2);
        Check(!GodotObject.IsInstanceValid(overlay), "重复 Destroy 后剧情层节点仍残留于场景树。");
    }

    /// <summary>生成测试台词定义，不依赖任何生产剧情配置数值。</summary>
    private static DialogueLineDefinition Line(string key, double pause)
        => new(DialogueSpeaker.Self, new DialogueTextId("dialogue-test", key), null, pause, null);

    /// <summary>生成测试播放上下文供 Resolver 输出可定位诊断。</summary>
    private static DialoguePlaybackContext Context()
        => new("probe-power", 0, CombatSide.Player);

    /// <summary>将鼠标按下和释放事件送入真实 Godot Viewport 输入管线。</summary>
    private void PushClick(Vector2 point)
    {
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point,
            ButtonIndex = MouseButton.Left,
            Pressed = true
        }, true);
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point,
            ButtonIndex = MouseButton.Left,
            Pressed = false
        }, true);
    }

    /// <summary>将回车键事件送入真实 Godot 输入管线。</summary>
    private void PushKey(Key key)
        => GetViewport().PushInput(new InputEventKey { Keycode = key, Pressed = true }, true);

    /// <summary>等待若干真实场景处理帧，使布局、输入和 QueueFree 信号完成。</summary>
    private async Task NextFrames(int count)
    {
        for (int i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>以有限帧数等待播放任务，防止失败探针永久挂起。</summary>
    private async Task<bool> AwaitTask(Task<bool> task, int frameLimit)
    {
        for (int i = 0; i < frameLimit && !task.IsCompleted; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        return task.IsCompleted && await task;
    }

    /// <summary>记录断言数量和失败原因供命令行退出码及日志报告。</summary>
    private void Check(bool condition, string message)
    {
        _checks++;
        if (!condition)
            _failures.Add(message);
    }

    /// <summary>返回本段期间收到的快进请求总数。</summary>
    private int _overlaySkipCount;

    /// <summary>提供生产对话接口所需的最小战斗状态集合。</summary>
    private sealed class TestCombat : ICombatState
    {
        public List<PlayerStub> Players { get; } = [];
        public List<Creature> Creatures { get; } = [];
    }
}
