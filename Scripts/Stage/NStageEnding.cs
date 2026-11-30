using Godot;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Audio;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Runs;
using STS2_Tomorin_Mod.Audio;
using STS2_Tomorin_Mod.Events;

namespace STS2_Tomorin_Mod.Stage;

/// <summary>完整播放电影，保留末帧并在真实时间 0.5 秒内渐黑，再交回原版结算。</summary>
public partial class NStageEnding : Control, ICustomEventNode
{
    public const double FadeSeconds = 0.5;
    private VideoStreamPlayer _video = null!;
    private TextureRect _lastFrame = null!;
    private ColorRect _black = null!;
    private string _videoPath = StageEnding.VideoPath;
    private ulong _fadeStartedAt;
    private bool _initialized, _started, _finishing, _completed;
    private readonly List<(Control Node, bool WasVisible)> _hiddenHud = [];

    public IScreenContext CurrentScreenContext => this;
    public Control DefaultFocusedControl => this;
    public event Action? Completed;

    public void Initialize(EventModel eventModel)
    {
        if (eventModel is not StageEnding ending)
            throw new ArgumentException("Stage ending scene requires StageEnding.", nameof(eventModel));
        _videoPath = ending.ResolveVideoPath();
        _initialized = true;
        Completed += () => RunManager.Instance.EventSynchronizer.ChooseLocalOption(0);
    }

    public override void _Ready()
    {
        _video = GetNode<VideoStreamPlayer>("Aspect/Video");
        _lastFrame = GetNode<TextureRect>("Aspect/LastFrame");
        _black = GetNode<ColorRect>("Black");
        _video.Finished += OnVideoFinished;
        if (NRun.Instance?.GlobalUi is { } ui)
        {
            foreach (Control node in new Control[] { ui.TopBar, ui.RelicInventory, ui.MultiplayerPlayerContainer })
            {
                _hiddenHud.Add((node, node.Visible));
                node.Hide();
            }
        }
    }

    public override void _Process(double delta)
    {
        // 等房间淡入结束再开始，避免开头被转场遮住；读档恢复也走同一入口。
        if (_initialized && !_started && IsVisibleInTree() && NGame.Instance?.Transition?.InTransition != true)
            Play();
        if (_finishing && !_completed)
        {
            // 使用单调时钟，避免结束信号所在帧的旧 delta 或游戏倍速缩短渐黑。
            float opacity = Mathf.Clamp((float)((Time.GetTicksUsec() - _fadeStartedAt) / (FadeSeconds * 1_000_000)), 0f, 1f);
            _black.Color = new Color(0f, 0f, 0f, opacity);
            if (opacity >= 1f) Complete();
        }
    }

    public void Play()
    {
        if (_started) return;
        _started = true;
        CustomAudioController.StopMusic();
        NRunMusicController.Instance?.StopMusic();
        if (_video.Stream?.ResourcePath != _videoPath)
            _video.Stream = GD.Load<VideoStream>(_videoPath);
        if (_video.Stream == null)
        {
            Log.Error($"[StageEnding] Ending video missing at {_videoPath}; continuing to victory settlement.");
            OnVideoFinished();
            return;
        }
        _video.Play();
    }

    private void OnVideoFinished()
    {
        if (_finishing || !IsInsideTree()) return;
        _finishing = true;
        _fadeStartedAt = Time.GetTicksUsec();
        // 播放器已停止更新，直接持有末帧纹理，避免同步 GPU 回读造成停顿。
        if (_video.GetVideoTexture() is { } texture)
        {
            _lastFrame.Texture = texture;
            _lastFrame.Show();
        }
        _video.Hide();
    }

    private void Complete()
    {
        if (_completed || !IsInsideTree()) return;
        _completed = true;
        Completed?.Invoke();
    }

    public override void _Input(InputEvent @event)
    {
        if (!_completed) GetViewport().SetInputAsHandled();
    }

    public override void _ExitTree()
    {
        _completed = true;
        _video.Finished -= OnVideoFinished;
        _video.Stop();
        Completed = null;
        foreach (var (node, wasVisible) in _hiddenHud)
            if (GodotObject.IsInstanceValid(node)) node.Visible = wasVisible;
        _hiddenHud.Clear();
    }
}
