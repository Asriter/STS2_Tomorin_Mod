using Godot;

namespace STS2_Tomorin_Mod.Vfx;

/// <summary>Snapshot-only screen slash and shatter. Owns no combat state and installs no patches.</summary>
public partial class ScreenBreakFx : CanvasLayer
{
    public const string ShaderPath = "res://STS2_Tomorin_Mod/shaders/screen_break.gdshader";
    private const string SoundPath = "res://STS2_Tomorin_Mod/sound/sfx/screen_break.wav";
    public const double BlackoutSeconds = 1.0;
    private const double SlashSeconds = 0.16;
    private const double ScarSeconds = 0.50;
    private const double ShatterSeconds = 0.72;
    private const double RecoverSeconds = 0.28;

    public enum PlaybackPhase { Capturing, Slash, Scar, Shatter, Blackout, Recover, Complete }

    private static ScreenBreakFx? _active;
    public static ScreenBreakFx? Active => GodotObject.IsInstanceValid(_active) ? _active : null;
    public PlaybackPhase Phase { get; private set; } = PlaybackPhase.Capturing;
    public int CapturedFrames { get; private set; }
    public int FragmentCount => _layout?.Fragments.Count ?? 0;
    public Task Completion => _completion.Task;

    private readonly TaskCompletionSource _completion = new();
    private readonly List<(Node2D Node, Vector2 Origin, Vector2 Velocity, float Spin)> _shards = [];
    private CancellationToken _cancellationToken;
    private ulong _phaseStart;
    private bool _subscribed;
    private bool _finished;
    private bool _blackoutTimerStarted;
    private bool _waitingForBlackFrame;
    private Node? _host;
    private Viewport? _viewport;
    private Control? _previousFocus;
    private AudioStreamPlayer? _sound;
    private Control _root = null!;
    private TextureRect _picture = null!;
    private Node2D _cracks = null!;
    private Node2D _shardRoot = null!;
    private ColorRect _flash = null!;
    private ColorRect _cover = null!;
    private ShaderMaterial? _pictureMaterial;
    private ImageTexture? _snapshot;
    private ScreenBreakLayout? _layout;
    private Vector2 _size;
    private float _split;

    /// <summary>Call on the Godot main thread. Concurrent requests share the current presentation.</summary>
    public static Task PlayAsync(Node host, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled(cancellationToken);
        if (Active is { } current)
            return current.Completion;
        if (!host.IsInsideTree())
            throw new InvalidOperationException("The screen effect host must be in the scene tree.");

        var effect = new ScreenBreakFx
        {
            Name = "TomorinScreenBreakFx",
            Layer = 100,
            CustomViewport = host.GetViewport(),
            Visible = false,
            ProcessMode = ProcessModeEnum.Always,
            _host = host,
            _cancellationToken = cancellationToken
        };
        _active = effect;
        host.TreeExiting += effect.OnHostExiting;
        // A last sibling of the other root layers also receives _Input before their hotkey handlers.
        host.GetViewport().AddChild(effect);
        return effect.Completion;
    }

    public static void CancelCurrent() => Active?.Finish(cancelled: true);

    public override void _Ready()
    {
        _phaseStart = Time.GetTicksUsec();
        _viewport = GetViewport();
        _previousFocus = _viewport.GuiGetFocusOwner();
        _viewport.SizeChanged += OnViewportResized;
        RenderingServer.FramePostDraw += Capture;
        _subscribed = true;
    }

    private void Capture()
    {
        UnsubscribeCapture();
        if (_finished) return;
        if (_cancellationToken.IsCancellationRequested)
        {
            Finish(cancelled: true);
            return;
        }
        try
        {
            Viewport viewport = GetViewport();
            _size = viewport.GetVisibleRect().Size;
            using Image image = viewport.GetTexture().GetImage();
            if (_size.X <= 0 || _size.Y <= 0 || image == null || image.IsEmpty())
                throw new InvalidOperationException("The viewport has no rendered image to capture.");
            if (viewport.UseHdr2D)
            {
                image.Convert(Image.Format.Rgba8);
                image.LinearToSrgb();
            }
            _snapshot = ImageTexture.CreateFromImage(image);
            ++CapturedFrames;
            BuildPresentation();
            Visible = true;
            _root.GrabFocus();
            EnterPhase(PlaybackPhase.Slash);
        }
        catch (Exception exception)
        {
            Finish(error: exception);
        }
    }

    private void BuildPresentation()
    {
        // 独立播放器随破屏释放，避免截断角色语音。旧资源包缺少音效时仍可完成换敌。
        if (ResourceLoader.Exists(SoundPath) && GD.Load<AudioStream>(SoundPath) is { } stream)
        {
            _sound = new AudioStreamPlayer { Stream = stream, Bus = "SFX" };
            AddChild(_sound);
        }

        _layout = new ScreenBreakLayout(_size);
        _split = _size.Y * 0.008f;
        _root = new Control { Name = "InputBlocker", Size = _size, MouseFilter = Control.MouseFilterEnum.Stop, FocusMode = Control.FocusModeEnum.All };
        AddChild(_root);
        _root.AddChild(new ColorRect { Name = "BlackBackground", Size = _size, Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Ignore });

        Shader shader = GD.Load<Shader>(ShaderPath) ?? throw new InvalidOperationException($"Missing shader: {ShaderPath}");
        _pictureMaterial = new ShaderMaterial { Shader = shader };
        _pictureMaterial.SetShaderParameter("canvas_size", _size);
        _pictureMaterial.SetShaderParameter("cut_start", _layout.Start);
        _pictureMaterial.SetShaderParameter("cut_end", _layout.End);
        _pictureMaterial.SetShaderParameter("split_pixels", _split);
        _picture = new TextureRect
        {
            Name = "Snapshot", Size = _size, Texture = _snapshot, Material = _pictureMaterial,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _root.AddChild(_picture);
        _cracks = new Node2D { Name = "Cracks", Visible = false };
        _shardRoot = new Node2D { Name = "Shards", Visible = false };
        _root.AddChild(_cracks);
        _root.AddChild(_shardRoot);

        Vector2 textureSize = _snapshot!.GetSize();
        for (int i = 0; i < _layout.Fragments.Count; ++i)
        {
            ScreenBreakFragment fragment = _layout.Fragments[i];
            Vector2[] local = fragment.Vertices.Select(v => v - fragment.Center).ToArray();
            Vector2 offset = _layout.Normal * (fragment.Side * _split);
            var shard = new Node2D { Position = fragment.Center + offset };
            _shardRoot.AddChild(shard);
            shard.AddChild(new Polygon2D
            {
                Polygon = local,
                // Polygon2D expects texture-pixel UVs, even when the viewport uses logical scaling.
                UV = fragment.Vertices.Select(v => v / _size * textureSize).ToArray(),
                Texture = _snapshot
            });
            AddEdges(shard, local, fragment.Vertices);
            var crack = new Node2D { Position = shard.Position };
            _cracks.AddChild(crack);
            AddEdges(crack, local, fragment.Vertices);

            Vector2 outward = (fragment.Center - _size * 0.5f).Normalized();
            float variation = Mathf.Sin(i * 12.13f);
            Vector2 velocity = outward * (_size.Y * 0.24f) + _layout.Normal * (fragment.Side * _size.Y * 0.10f)
                + new Vector2(variation * _size.X * 0.10f, -_size.Y * (0.12f + 0.12f * Mathf.Abs(variation)));
            _shards.Add((shard, shard.Position, velocity, variation * 2.8f));
        }
        _flash = new ColorRect { Name = "Flash", Size = _size, Color = new Color(0.38f, 0.08f, 0.58f, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        _cover = new ColorRect { Name = "FadeCover", Size = _size, Color = Colors.Black, Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _root.AddChild(_flash);
        _root.AddChild(_cover);
    }

    private void AddEdges(Node2D parent, Vector2[] local, Vector2[] screen)
    {
        // Do not illuminate the outside of the window. Every visible crack is an actual shared piece edge.
        for (int i = 0; i < local.Length; ++i)
        {
            int next = (i + 1) % local.Length;
            Vector2 a = screen[i];
            Vector2 b = screen[next];
            if ((Mathf.IsZeroApprox(a.X) && Mathf.IsZeroApprox(b.X)) ||
                (Mathf.IsEqualApprox(a.X, _size.X) && Mathf.IsEqualApprox(b.X, _size.X)) ||
                (Mathf.IsZeroApprox(a.Y) && Mathf.IsZeroApprox(b.Y)) ||
                (Mathf.IsEqualApprox(a.Y, _size.Y) && Mathf.IsEqualApprox(b.Y, _size.Y))) continue;
            parent.AddChild(new Line2D { Points = [local[i], local[next]], Width = _size.Y * 0.006f, DefaultColor = new Color(0.24f, 0.04f, 0.42f, 0.20f), Antialiased = true });
            parent.AddChild(new Line2D { Points = [local[i], local[next]], Width = Math.Max(1, _size.Y * 0.001f), DefaultColor = new Color(0.42f, 0.12f, 0.64f, 0.85f), Antialiased = true });
        }
    }

    public override void _Process(double delta)
    {
        if (_finished) return;
        if (_cancellationToken.IsCancellationRequested)
        {
            Finish(cancelled: true);
            return;
        }
        try
        {
            double elapsed = (Time.GetTicksUsec() - _phaseStart) / 1_000_000.0;
            switch (Phase)
            {
                case PlaybackPhase.Capturing:
                    if (elapsed > 5) throw new TimeoutException("No rendered frame arrived for the screen effect.");
                    break;
                case PlaybackPhase.Slash:
                    _pictureMaterial!.SetShaderParameter("progress", (float)Math.Min(1, elapsed / SlashSeconds));
                    if (elapsed >= SlashSeconds) EnterPhase(PlaybackPhase.Scar);
                    break;
                case PlaybackPhase.Scar:
                    _cracks.Modulate = new Color(1, 1, 1, Mathf.SmoothStep(0, 0.65f, (float)(elapsed / ScarSeconds)));
                    if (elapsed >= ScarSeconds) EnterPhase(PlaybackPhase.Shatter);
                    break;
                case PlaybackPhase.Shatter:
                    AnimateShards((float)Math.Min(elapsed, ShatterSeconds));
                    if (elapsed >= ShatterSeconds) EnterPhase(PlaybackPhase.Blackout);
                    break;
                case PlaybackPhase.Blackout:
                    if (_blackoutTimerStarted && elapsed >= BlackoutSeconds) EnterPhase(PlaybackPhase.Recover);
                    break;
                case PlaybackPhase.Recover:
                    _cover.Color = new Color(0, 0, 0, 1 - (float)Math.Min(1, elapsed / RecoverSeconds));
                    if (elapsed >= RecoverSeconds) Finish();
                    break;
            }
        }
        catch (Exception exception)
        {
            Finish(error: exception);
        }
    }

    private void AnimateShards(float seconds)
    {
        float progress = seconds / (float)ShatterSeconds;
        foreach (var shard in _shards)
        {
            shard.Node.Position = shard.Origin + shard.Velocity * seconds + new Vector2(0, _size.Y * 1.8f * seconds * seconds);
            shard.Node.Rotation = shard.Spin * seconds;
            shard.Node.Scale = Vector2.One * (1 - 0.18f * progress);
            shard.Node.Modulate = new Color(1, 1, 1, 1 - Mathf.SmoothStep(0.50f, 1, progress));
        }
        _flash.Color = new Color(0.38f, 0.08f, 0.58f, 0.36f * Math.Max(0, 1 - seconds / 0.08f));
    }

    private void EnterPhase(PlaybackPhase phase)
    {
        Phase = phase;
        _phaseStart = Time.GetTicksUsec();
        if (phase == PlaybackPhase.Slash)
        {
            _sound?.Play();
        }
        else if (phase == PlaybackPhase.Scar)
        {
            _pictureMaterial!.SetShaderParameter("progress", 1f);
            _cracks.Visible = true;
            _cracks.Modulate = new Color(1, 1, 1, 0);
        }
        else if (phase == PlaybackPhase.Shatter)
        {
            _picture.Visible = _cracks.Visible = false;
            _shardRoot.Visible = true;
            AnimateShards(0);
        }
        else if (phase == PlaybackPhase.Blackout)
        {
            _shardRoot.Visible = false;
            _flash.Visible = false;
            // Count the full second from the first rendered all-black frame, not from shatter startup.
            _waitingForBlackFrame = true;
            RenderingServer.FramePostDraw += StartBlackoutClock;
        }
        else if (phase == PlaybackPhase.Recover)
        {
            // Only the black cover remains; fade it away to reveal the CURRENT game, not the snapshot.
            foreach (CanvasItem item in _root.GetChildren().OfType<CanvasItem>()) item.Visible = false;
            _cover.Visible = true;
        }
        GD.Print($"[ScreenBreakFx] {phase}; captures={CapturedFrames}; fragments={FragmentCount}");
    }

    public override void _Input(InputEvent inputEvent)
    {
        if (_finished) return;
        GetViewport().SetInputAsHandled();
        if (inputEvent is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape })
            Finish(cancelled: true);
    }

    private void UnsubscribeCapture()
    {
        if (!_subscribed) return;
        RenderingServer.FramePostDraw -= Capture;
        _subscribed = false;
    }

    private void OnHostExiting() => Finish(cancelled: true);
    private void OnViewportResized() => Finish(cancelled: true);

    private void StartBlackoutClock()
    {
        RenderingServer.FramePostDraw -= StartBlackoutClock;
        _waitingForBlackFrame = false;
        _phaseStart = Time.GetTicksUsec();
        _blackoutTimerStarted = true;
    }

    private void Finish(bool cancelled = false, Exception? error = null, bool exitingTree = false)
    {
        if (_finished) return;
        _finished = true;
        _sound?.Stop();
        Visible = false;
        UnsubscribeCapture();
        if (_waitingForBlackFrame)
        {
            RenderingServer.FramePostDraw -= StartBlackoutClock;
            _waitingForBlackFrame = false;
        }
        if (GodotObject.IsInstanceValid(_host)) _host!.TreeExiting -= OnHostExiting;
        if (GodotObject.IsInstanceValid(_viewport)) _viewport!.SizeChanged -= OnViewportResized;
        SetProcess(false);
        SetProcessInput(false);
        if (ReferenceEquals(_active, this)) _active = null;
        if (GodotObject.IsInstanceValid(_previousFocus) && _previousFocus!.IsInsideTree() && _previousFocus.IsVisibleInTree())
            _previousFocus.GrabFocus();
        if (!exitingTree) QueueFree();
        if (error != null)
        {
            GD.PushError($"[ScreenBreakFx] {error}");
            _completion.TrySetException(error);
        }
        else if (cancelled)
        {
            GD.Print("[ScreenBreakFx] Cancelled; overlay and input blocker released.");
            _completion.TrySetCanceled();
        }
        else
        {
            Phase = PlaybackPhase.Complete;
            GD.Print("[ScreenBreakFx] Complete; overlay and input blocker released.");
            _completion.TrySetResult();
        }
    }

    public override void _ExitTree()
    {
        Finish(cancelled: true, exitingTree: true);
        _pictureMaterial?.Dispose();
        _snapshot?.Dispose();
    }
}
