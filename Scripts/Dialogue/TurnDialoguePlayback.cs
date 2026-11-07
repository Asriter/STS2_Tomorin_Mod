namespace STS2_Tomorin_Mod.Dialogue;

/// <summary>以表现帧和逐句完成信号推进一个能力的队列，不等待媒体自然结束。</summary>
public sealed class TurnDialoguePlayback
{
    private readonly ITurnDialogueView _view;
    private TaskCompletionSource<bool>? _currentLineCompletion;
    private double _secondsRemaining;
    private bool _cancelled;

    public bool IsPlaying { get; private set; }

    /// <summary>绑定当前能力专属的呈现对象，不创建全局会话。</summary>
    public TurnDialoguePlayback(ITurnDialogueView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        _view = view;
    }

    /// <summary>按声明顺序执行指令，仅台词需要等待；取消或宿主退出时停止后续指令。</summary>
    public async Task<bool> PlayQueueAsync(IReadOnlyList<DialogueInstruction> instructions,
        DialoguePlaybackContext context, CancellationToken cancellationToken)
    {
        if (_cancelled || cancellationToken.IsCancellationRequested)
            return false;
        if (instructions.Count == 0)
            return true;
        if (IsPlaying)
            throw new InvalidOperationException("同一个剧情能力不能重入自己的播放队列。");

        IsPlaying = true;
        _view.FrameAdvanced += AdvanceFrame;
        _view.SkipRequested += RequestSkip;
        _view.Exited += Cancel;
        using var registration = cancellationToken.Register(Cancel);
        try
        {
            if (_cancelled)
                return false;
            _view.Open();
            foreach (var instruction in instructions)
            {
                if (_cancelled)
                    return false;
                switch (instruction)
                {
                    case DialogueLineDefinition line:
                        if (!await PlayLineAsync(line, context))
                            return false;
                        break;
                    case DialogueBgmInstruction bgm:
                        _view.SwitchBgm(bgm.BgmId, context);
                        break;
                    default:
                        throw new InvalidOperationException($"不支持的剧情指令：{instruction?.GetType().Name ?? "null"}");
                }
            }
            return !_cancelled;
        }
        finally
        {
            _view.FrameAdvanced -= AdvanceFrame;
            _view.SkipRequested -= RequestSkip;
            _view.Exited -= Cancel;
            _view.ClearLine();
            _view.Close();
            IsPlaying = false;
        }
    }

    /// <summary>先释放本地表现，再唤醒等待者，保证移除后没有残留遮罩或声音。</summary>
    public void Cancel()
    {
        if (_cancelled)
            return;
        _cancelled = true;
        var completion = _currentLineCompletion;
        _currentLineCompletion = null;
        try
        {
            _view.ClearLine();
            _view.Close();
            _view.Destroy();
        }
        finally
        {
            IsPlaying = false;
            completion?.TrySetResult(false);
        }
    }

    /// <summary>为当前句创建独立信号；零持续时间也遵循相同的清理路径。</summary>
    private async Task<bool> PlayLineAsync(DialogueLineDefinition line, DialoguePlaybackContext context)
    {
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _currentLineCompletion = completion;
        _secondsRemaining = line.PauseSeconds;
        try
        {
            _view.Present(line, context);
            if (_secondsRemaining <= 0)
                FinishCurrentLine();
            return await completion.Task;
        }
        finally
        {
            if (ReferenceEquals(_currentLineCompletion, completion))
            {
                _currentLineCompletion = null;
                _view.ClearLine();
            }
        }
    }

    /// <summary>使用实际表现帧时长计时，菜单状态和媒体长度不参与推进判断。</summary>
    private void AdvanceFrame(double delta)
    {
        if (_currentLineCompletion is null || !double.IsFinite(delta) || delta < 0)
            return;
        _secondsRemaining -= delta;
        if (_secondsRemaining <= 0)
            FinishCurrentLine();
    }

    /// <summary>当前次点击只结束已经存在的本句信号，不携带跨句快进标记。</summary>
    private void RequestSkip()
    {
        FinishCurrentLine();
    }

    /// <summary>先清除本句表现再完成信号，旧句的定时或点击不能误结束新句。</summary>
    private void FinishCurrentLine()
    {
        var completion = _currentLineCompletion;
        if (completion is null)
            return;
        _currentLineCompletion = null;
        try
        {
            _view.ClearLine();
        }
        finally
        {
            completion.TrySetResult(true);
        }
    }
}
