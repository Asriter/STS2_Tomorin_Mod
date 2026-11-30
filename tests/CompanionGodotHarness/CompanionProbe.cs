using Godot;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using STS2_Tomorin_Mod.Commands;
using STS2_Tomorin_Mod.Companions;

/// <summary>在真实 Godot 和发布包中验证队友表现、资源缓存与回收。</summary>
public partial class CompanionProbe : Node
{
    private int _checks;
    private Player _player = null!;
    private NCreature _owner = null!;
    private NCombatRoom _room = null!;
    private FixtureEncounter _encounter = new();
    private int _fixtureId;

    /// <summary>运行全部探针检查，释放测试宿主的播放实例，再请求引擎退出。</summary>
    public override async void _Ready()
    {
        try
        {
            RegisterEditorSpineWrappers();
            _room = new NCombatRoom();
            NCombatRoom.Instance = _room;
            AddChild(_room);
            _player = new Player();
            _player.Creature.CombatState = new CombatState { Encounter = _encounter };
            _owner = new NCreature { Entity = _player.Creature, Position = new Vector2(500, 450), Scale = new Vector2(0.8f, 0.8f) };
            _room.AddChild(_owner);
            _room.CreatureNodes.Add(_owner);
            PreloadManager.Cache.SetAsset(NSpeechBubbleVfx.AssetPaths.Single(), new PackedScene());
            await Frame();
            await VerifyScenesAndSpeech();
            VerifyAnimationIsolation();
            VerifyGuards();
            await VerifyNativeSpine();
            await VerifyCleanup();
            await ReleaseTestAssets();
            GD.Print($"COMPANION_GODOT_PASS checks={_checks}");
            GetTree().Quit();
        }
        catch (Exception exception)
        {
            GD.PushError(exception.ToString());
            GetTree().Quit(1);
        }
    }

    private async Task VerifyScenesAndSpeech()
    {
        using var scene = MakeScene();
        var companion = CompanionCmd.Summon(_player, scene)!;
        Check(companion.IsAvailable, "summoned visual available");
        Check(companion.SceneRoot.Position == new Vector2(-180, 15), "authored scene offset preserved");
        Check(companion.SceneRoot.GlobalPosition.IsEqualApprox(_owner.GlobalPosition + new Vector2(-144, 12)), "owner scale applied to authored offset");
        Check(_room.CreatureNodes.Count == 1, "summon does not register combat unit");
        Check(ReferenceEquals(companion, CompanionCmd.Summon(_player, scene)), "repeat scene summon is idempotent");
        Check(ReferenceEquals(companion, CompanionCmd.Find(_player, companion.InstanceId)), "find exact instance");
        Check(CompanionCmd.Find(_player, "missing") is null, "find does not summon");
        var bubble = companion.Say(new LocString("[blue]你好[/blue]"), 0.08, DialogueSide.Right)!;
        Check(bubble.Text == "[blue]你好[/blue]" && bubble.Side == DialogueSide.Right, "localized text and direction forwarded");
        var mouth = companion.SceneRoot.GetNode<Marker2D>("TalkPos");
        Check(bubble.GlobalPosition.IsEqualApprox(mouth.GlobalPosition), "bubble ready uses actual global mouth coordinate");
        Check(bubble.MouseFilter == Control.MouseFilterEnum.Ignore && bubble.GetNode<Button>("HitTestChild").FocusMode == Control.FocusModeEnum.None,
            "bubble subtree does not intercept input or focus");
        Check(companion.SceneRoot.GetNode<Button>("AuthoredControl").MouseFilter == Control.MouseFilterEnum.Ignore, "authored controls ignore input");
        _owner.Position += new Vector2(30, -20);
        companion.SceneRoot.Scale = new Vector2(1.4f, 1.4f);
        Check(bubble.GlobalPosition.IsEqualApprox(mouth.GlobalPosition), "speech follows movement and scale");
        var replacement = companion.Say("第二句", 0.08)!;
        Check(bubble.IsQueuedForDeletion() && !bubble.Visible, "new line hides and queues old bubble");
        Check(ReferenceEquals(companion.CurrentSpeech, replacement), "current speech tracked");
        NSpeechBubbleVfx.Suppressed = true;
        Check(companion.Say("headless boundary") is null && companion.CurrentSpeech is null, "native null bubble handled");
        NSpeechBubbleVfx.Suppressed = false;
        var timed = companion.Say("timer", 0.03)!;
        await ToSignal(GetTree().CreateTimer(0.1), SceneTreeTimer.SignalName.Timeout);
        await Frame();
        Check(!GodotObject.IsInstanceValid(timed) && companion.CurrentSpeech is null, "native-owned lifetime releases reference safely");
        Throws<ArgumentOutOfRangeException>(() => companion.Say("bad", double.NaN), "invalid duration rejected");
        Throws<ArgumentException>(() => companion.Say(" "), "empty text rejected");
    }

    private void VerifyAnimationIsolation()
    {
        using var scene = MakeScene();
        var first = CompanionCmd.Summon(_player, scene, "first")!;
        var second = CompanionCmd.Summon(_player, scene, "second")!;
        var firstPlayer = first.SceneRoot.GetNode<AnimationPlayer>("AnimationPlayer");
        var secondPlayer = second.SceneRoot.GetNode<AnimationPlayer>("AnimationPlayer");
        Check(!first.PlayAnimation("missing"), "missing clip returns false");
        Check(first.PlayAnimation("wave", true) && firstPlayer.CurrentAnimation == "wave", "AnimationPlayer plays by name");
        Check(firstPlayer.GetAnimation("wave").LoopMode == Animation.LoopModeEnum.Linear, "explicit loop enabled");
        Check(secondPlayer.GetAnimation("wave").LoopMode == Animation.LoopModeEnum.None, "loop override does not mutate shared animation");
        firstPlayer.Advance(0.05);
        Check(first.SceneRoot.GetNode<Node2D>("Visuals").Position.Y < 0, "real AnimationPlayer changes scene property");
        first.PlayAnimation("wave", false);
        Check(firstPlayer.GetAnimation("wave").LoopMode == Animation.LoopModeEnum.None, "loop override can be disabled");
        using var animatedScene = MakeScene(animated: true);
        var spriteCompanion = CompanionCmd.Summon(_player, animatedScene, "sprite-first")!;
        var spriteOther = CompanionCmd.Summon(_player, animatedScene, "sprite-second")!;
        Check(spriteCompanion.PlayAnimation("wave", false), "AnimatedSprite2D plays by name");
        var sprite = spriteCompanion.SceneRoot.GetNode<AnimatedSprite2D>("Visuals");
        Check(sprite.Animation == "wave" && sprite.IsPlaying() && !sprite.SpriteFrames.GetAnimationLoop("wave"), "sprite loop flag applied");
        Check(spriteOther.SceneRoot.GetNode<AnimatedSprite2D>("Visuals").SpriteFrames.GetAnimationLoop("wave"), "sprite frames remain isolated");
    }

    private void VerifyGuards()
    {
        using var scene = MakeScene();
        var companion = CompanionCmd.Summon(_player, scene, "guard")!;
        NonInteractiveMode.IsActive = true;
        Check(CompanionCmd.Summon(_player, scene, "simulation") is null && !companion.PlayAnimation("wave") &&
            companion.Say("simulation") is null, "simulation skips visuals and playback");
        NonInteractiveMode.IsActive = false;
        CombatManager.Instance.IsInProgress = false;
        Check(CompanionCmd.Summon(_player, scene) is null && !companion.PlayAnimation("wave") && companion.Say("late") is null, "out of combat calls inert");
        CombatManager.Instance.IsStarting = true;
        Check(CompanionCmd.Summon(_player, scene, "starting") is not null, "combat startup supported");
        CombatManager.Instance.IsStarting = false;
        CombatManager.Instance.IsInProgress = true;
        using var invalid = new PackedScene();
        var invalidRoot = new Control();
        invalid.Pack(invalidRoot);
        invalidRoot.Free();
        RegisterFixtureScene(invalid);
        int before = _owner.GetChildCount();
        Throws<ArgumentException>(() => CompanionCmd.Summon(_player, invalid), "non Node2D scene rejected");
        using var noMouth = new PackedScene();
        var noMouthRoot = new Node2D();
        noMouth.Pack(noMouthRoot);
        noMouthRoot.Free();
        RegisterFixtureScene(noMouth);
        Throws<ArgumentException>(() => CompanionCmd.Summon(_player, noMouth), "missing mouth rejected");
        Check(_owner.GetChildCount() == before, "failed summon leaves no orphan visual");
        _player.Creature.IsAlive = false;
        Check(CompanionCmd.Summon(_player, scene) is null && !companion.IsAvailable, "dead owner guarded");
        _player.Creature.IsAlive = true;
        var oldCombat = _player.Creature.CombatState;
        _player.Creature.CombatState = new CombatState();
        Check(!companion.IsAvailable, "handle cannot be used in another combat");
        _player.Creature.CombatState = oldCombat;
    }

    private async Task VerifyNativeSpine()
    {
        string[] args = OS.GetCmdlineUserArgs();
        Check(args.Length == 1 && ProjectSettings.LoadResourcePack(args[0]), "mount actual exported mod PCK");
        await PreloadDeclaredAssets();
        VerifyPreloadContract();
        const string path = "res://STS2_Tomorin_Mod/scenes/companions/anon_companion.tscn";
        var companion = CompanionCmd.Summon(_player, path, "native")!;
        Check(companion.SceneRoot.Position == new Vector2(-180, 15), "packed scene supplies placement");
        Check(companion.PlayAnimation("idle_loop", true), "actual game MegaSprite plays native Spine idle");
        var visual = companion.SceneRoot.GetNode<Node2D>("Visuals");
        using var sprite = new MegaSprite(visual);
        using var state = sprite.GetAnimationState();
        using var track = state.GetCurrent(0);
        Check(track is not null && track.GetAnimationName() == "idle_loop" && track.IsLoop(), "native Spine track and loop verified");
        Check(!companion.PlayAnimation("definitely_missing"), "missing native animation returns false");
        VerifyGoodEndingCompanions();
    }

    // 模拟本体进入房间时的异步加载边界；生产召唤只允许读取其写入的缓存。
    private async Task PreloadDeclaredAssets()
    {
        foreach (string path in _encounter.AllowedCompanions.AssetPaths)
        {
            if (path.StartsWith("res://companion-probe/", StringComparison.Ordinal)) continue;
            if (PreloadManager.Cache.GetLoadedCacheAssets().Contains(path)) continue;
            if (NSpeechBubbleVfx.AssetPaths.Contains(path))
            {
                // 气泡美术仍使用此宿主的桩；其余依赖均从真实 PCK 加载。
                PreloadManager.Cache.SetAsset(path, new PackedScene());
                continue;
            }
            Check(ResourceLoader.LoadThreadedRequest(path) == Error.Ok, "room preload accepted " + path);
            while (ResourceLoader.LoadThreadedGetStatus(path) == ResourceLoader.ThreadLoadStatus.InProgress)
                await Frame();
            Check(ResourceLoader.LoadThreadedGetStatus(path) == ResourceLoader.ThreadLoadStatus.Loaded, "room preload completed " + path);
            PreloadManager.Cache.SetAsset(path, ResourceLoader.LoadThreadedGet(path));
        }
    }

    /// <summary>核对召唤与语音只取用本房间已预加载的真实资源。</summary>
    private void VerifyPreloadContract()
    {
        var roster = _encounter.AllowedCompanions;
        var definition = CompanionCatalog.GoodEnding.Definitions[0];
        var loaded = PreloadManager.Cache.GetScene(definition.ScenePath);
        int reads = PreloadManager.Cache.CacheReadCount;
        _encounter.AllowedCompanions = new CompanionRoster([]);
        Check(CompanionCmd.Summon(_player, definition.ScenePath) is null &&
            CompanionCmd.Summon(_player, loaded) is null, "cached resources do not bypass per-room allowlist");
        Check(PreloadManager.Cache.CacheReadCount == reads, "unauthorized summon never reaches loading fallback");
        _encounter.AllowedCompanions = roster;
        PreloadManager.Cache.Remove(definition.ScenePath);
        Check(CompanionCmd.Summon(_player, definition.ScenePath) is null && CompanionCmd.Summon(_player, loaded) is null,
            "declared but uncached resources rejected by both overloads");
        Check(PreloadManager.Cache.CacheReadCount == reads, "preload miss never calls GetScene");
        PreloadManager.Cache.SetAsset(definition.ScenePath, loaded);
        using var temporary = new PackedScene();
        temporary.TakeOverPath(definition.ScenePath);
        Check(CompanionCmd.Summon(_player, temporary) is null, "caller cannot substitute a separate PackedScene for cached resource");
        loaded.TakeOverPath(definition.ScenePath);
        var summoned = CompanionCmd.Summon(_player, loaded, "preload-contract")!;
        Check(summoned is not null, "preloaded PackedScene accepted after room authorization");
        string speechPath = NSpeechBubbleVfx.AssetPaths.Single();
        var speechAsset = PreloadManager.Cache.GetScene(speechPath);
        PreloadManager.Cache.Remove(speechPath);
        Check(summoned!.Say("missing speech resource") is null, "speech cache miss never falls back to loading");
        PreloadManager.Cache.SetAsset(speechPath, speechAsset);
        summoned!.Dismiss();
        var voice = PreloadManager.Cache.GetAsset<AudioStream>(definition.VoicePath!);
        Check(CompanionCmd.TryPlayVoice(_player, definition.ScenePath) &&
            ReferenceEquals(STS2_Tomorin_Mod.Audio.CustomAudioController.CustomSfxPlayer.Stream, voice),
            "summon voice reuses exact preloaded audio object");
        PreloadManager.Cache.Remove(definition.VoicePath!);
        Check(!CompanionCmd.TryPlayVoice(_player, definition.ScenePath, out double missingVoiceSeconds) &&
            missingVoiceSeconds == 0, "missing voice skipped without temporary loading or stale duration");
        PreloadManager.Cache.SetAsset(definition.VoicePath!, voice);
        var combat = (CombatState)_player.Creature.CombatState!;
        combat.Encounter = new MegaCrit.Sts2.Core.Models.EncounterModel();
        Check(CompanionCmd.Summon(_player, definition.ScenePath) is null, "ordinary room cannot reuse previous room authorization");
        combat.Encounter = _encounter;
        Check(PreloadManager.Cache.FallbackLoadCount == 0, "no synchronous cache miss during summon or voice");
    }

    /// <summary>从实际发布包加载四名队友及语音，复用生产召唤接口验证原生待机轨道。</summary>
    private void VerifyGoodEndingCompanions()
    {
        var positions = new HashSet<Vector2>();
        foreach (var (member, voice) in new[] { ("anon", "a-1.wav"), ("taki", "taki-1.wav"),
                     ("raana", "r-1.mp3"), ("soyo", "s-1.wav") })
        {
            string path = $"res://STS2_Tomorin_Mod/scenes/companions/good_ending_{member}.tscn";
            var ally = CompanionCmd.Summon(_player, path, $"good-ending:{member}")!;
            Check(ally is not null && ally.SceneRoot.GetNodeOrNull<Marker2D>("TalkPos") is not null,
                $"{member} packed scene summons with speech anchor");
            Check(positions.Add(ally!.SceneRoot.Position), $"{member} has distinct scene-configured placement");
            Check(ally.PlayAnimation("idle_loop", true), $"{member} native idle exists");
            using var sprite = new MegaSprite(ally.SceneRoot.GetNode<Node2D>("Visuals"));
            using (var idleState = sprite.GetAnimationState())
            {
                using var track = idleState.GetCurrent(0);
                Check(track is not null && track.GetAnimationName() == "idle_loop" && track.IsLoop(),
                    $"{member} actual native idle track loops");
            }
            Check(ReferenceEquals(ally, CompanionCmd.Summon(_player, path, $"good-ending:{member}")),
                $"{member} repeated summoning reuses companion");
            Check(ally.PlayAttackAnimation(), $"{member} existing companion accepts attack request");
            using (var attackState = sprite.GetAnimationState())
            {
                Check(attackState.GetCurrentAnimationName() == "attack", $"{member} native attack starts immediately");
                Check(attackState.GetQueuedAnimationNames().Contains("idle_loop"), $"{member} attack queues idle return");
            }
            Check(ReferenceEquals(ally, CompanionCmd.Find(_player, $"good-ending:{member}")),
                $"{member} attack retains the existing companion");
            Check(ally.PlayAttackAnimation() && ally.PlayAnimation("idle_loop", true),
                $"{member} animation wrapper survives repeated attack and idle requests");
            Check(GD.Load<AudioStream>($"res://STS2_Tomorin_Mod/sound/sfx/mygo/{voice}") is not null,
                $"{member} packed voice loads");
            Check(CompanionCmd.TryPlayVoice(_player, path, out double voiceSeconds) && voiceSeconds > 0,
                $"{member} cached voice playback reports its full duration");
            var bubble = ally.Say(new LocString($"{member} summon dialogue"), Math.Max(3, voiceSeconds));
            Check(bubble is not null && bubble.Seconds >= voiceSeconds && bubble.Seconds >= 3,
                $"{member} speech remains visible throughout summon voice");
            Check(bubble!.GetParent() == ally.SceneRoot.GetNode<Marker2D>("TalkPos"),
                $"{member} summon speech attaches to its own head anchor");
            ally.Dismiss();
        }
    }

    // 独立 Spine 编辑器将 Spine 编译为内建类，NuGet GodotSharp 没有生成它们的强类型包装。
    // 仅测试宿主补上基类包装映射；对象、资源、动画状态和所有调用仍是原生 Spine。
    // 游戏使用自己的初始化流程，不需要此测试适配器。
    private static void RegisterEditorSpineWrappers()
    {
        var constructors = typeof(GodotObject).Assembly.GetType("Godot.Constructors")!;
        var field = constructors.GetField("BuiltInMethodConstructors", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
        var map = (Dictionary<string, Func<nint, GodotObject>>)field.GetValue(null)!;
        foreach (StringName name in ClassDB.GetClassList())
        {
            string typeName = name.ToString();
            if (!typeName.StartsWith("Spine", StringComparison.Ordinal) || map.ContainsKey(typeName)) continue;
            string baseName = ClassDB.IsParentClass(name, "Node2D") ? "Node2D"
                : ClassDB.IsParentClass(name, "Resource") ? "Resource"
                : ClassDB.IsParentClass(name, "RefCounted") ? "RefCounted" : "Object";
            map[typeName] = map[baseName];
        }
    }

    private async Task VerifyCleanup()
    {
        using var scene = MakeScene();
        var companion = CompanionCmd.Summon(_player, scene, "cleanup")!;
        var speech = companion.Say("cleanup")!;
        companion.Dismiss();
        companion.Dismiss();
        Check(!companion.IsAvailable && !companion.Visible && speech.IsQueuedForDeletion(), "dismiss is immediate and idempotent");
        Check(CompanionCmd.Find(_player, "cleanup") is null, "queued companion excluded from lookup");
        var resummoned = CompanionCmd.Summon(_player, scene, "cleanup")!;
        Check(!ReferenceEquals(companion, resummoned), "can resummon in same frame");
        _room.QueueFree();
        await Frame();
        await Frame();
        Check(!GodotObject.IsInstanceValid(resummoned), "room exit frees owned companion subtree");
        NCombatRoom.Instance = null;
        Check(CompanionCmd.Summon(_player, scene) is null, "no room does not create orphan");
    }

    /// <summary>停播后等待原生混音和主线程处理播放清理，再释放测试缓存。</summary>
    private async Task ReleaseTestAssets()
    {
        STS2_Tomorin_Mod.Audio.CustomAudioController.Reset();
        await Frame();
        const ulong timeoutUsec = 3_000_000;
        ulong previousMixBoundary = Time.GetTicksUsec();
        ulong deadline = previousMixBoundary + timeoutUsec;

        // 两次新的混音开始证明第一次停播后的混音已经完成。
        for (int mix = 0; mix < 2; mix++)
        {
            ulong sampledAt;
            do
            {
                await Frame();
                sampledAt = Time.GetTicksUsec();
                if (sampledAt >= deadline)
                    throw new InvalidOperationException("Test audio mixer did not advance after stopping playback.");
            }
            while (AudioServer.GetTimeSinceLastMix() >= (sampledAt - previousMixBoundary) / 1_000_000.0);
            previousMixBoundary = Time.GetTicksUsec();
        }

        await Frame();
        PreloadManager.Cache.Clear();
        await Frame();
    }

    private PackedScene MakeScene(bool animated = false)
    {
        var root = new Node2D { Name = "FixtureCompanion", Position = new Vector2(-180, 15) };
        root.AddChild(new Marker2D { Name = "TalkPos", Position = new Vector2(25, -120) });
        root.AddChild(new Button { Name = "AuthoredControl" });
        if (animated)
        {
            var frames = new SpriteFrames();
            frames.AddAnimation("wave");
            frames.AddFrame("wave", new GradientTexture2D { Width = 4, Height = 4 });
            root.AddChild(new AnimatedSprite2D { Name = "Visuals", SpriteFrames = frames });
        }
        else
        {
            root.AddChild(new Node2D { Name = "Visuals" });
            var animation = new Animation { Length = 0.1f };
            int track = animation.AddTrack(Animation.TrackType.Value);
            animation.TrackSetPath(track, "Visuals:position:y");
            animation.TrackInsertKey(track, 0, 0f);
            animation.TrackInsertKey(track, 0.1, -20f);
            var library = new AnimationLibrary();
            library.AddAnimation("wave", animation);
            var player = new AnimationPlayer { Name = "AnimationPlayer" };
            player.AddAnimationLibrary("", library);
            root.AddChild(player);
        }
        foreach (Node child in root.GetChildren()) child.Owner = root;
        var scene = new PackedScene();
        if (scene.Pack(root) != Error.Ok) throw new Exception("Failed to pack test scene");
        root.Free();
        RegisterFixtureScene(scene);
        return scene;
    }

    private void RegisterFixtureScene(PackedScene scene)
    {
        string id = "fixture-" + ++_fixtureId;
        scene.TakeOverPath($"res://companion-probe/{id}.tscn");
        _encounter.Allow(new CompanionDefinition(id, scene.ResourcePath));
        PreloadManager.Cache.SetAsset(scene.ResourcePath, scene);
    }

    private sealed class FixtureEncounter : MegaCrit.Sts2.Core.Models.EncounterModel, ICompanionEncounter
    {
        public CompanionRoster AllowedCompanions { get; set; } = new(CompanionCatalog.GoodEnding.Definitions
            .Append(new CompanionDefinition("demo", "res://STS2_Tomorin_Mod/scenes/companions/anon_companion.tscn")));
        public void Allow(CompanionDefinition definition) =>
            AllowedCompanions = new CompanionRoster(AllowedCompanions.Definitions.Append(definition));
    }

    private async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    private void Check(bool condition, string name)
    {
        ++_checks;
        if (!condition) throw new Exception("FAILED: " + name);
    }
    private void Throws<T>(Action action, string name) where T : Exception
    {
        try { action(); }
        catch (T) { Check(true, name); return; }
        Check(false, name);
    }
}
