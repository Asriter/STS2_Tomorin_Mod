using MegaCrit.Sts2.Core.Combat;

namespace STS2_Tomorin_Mod.Dialogue;

/// <summary>指定台词由能力持有者或当前战斗中的有效玩家说出。</summary>
public enum DialogueSpeaker
{
    Self,
    AllPlayers
}

/// <summary>记录本地化表及文本键，缺失内容由呈现层报告而不是终止剧情。</summary>
public sealed record DialogueTextId(string Table, string Key);

/// <summary>由剧情能力按回合边界和声明顺序调度的独立指令。</summary>
public abstract record DialogueInstruction;

/// <summary>轮到本指令时立即切换 BGM，不显示台词或等待音乐结束。</summary>
public sealed record DialogueBgmInstruction : DialogueInstruction
{
    public string BgmId { get; }

    /// <summary>编号对应 sound/music/{BgmId}.mp3，不含路径或扩展名。</summary>
    public DialogueBgmInstruction(string BgmId)
    {
        this.BgmId = BgmId;
    }
}

/// <summary>保存一句台词的不可变配置；展示时长不依赖语音或动作长度。</summary>
public sealed record DialogueLineDefinition : DialogueInstruction
{
    public DialogueSpeaker Speaker { get; }
    public DialogueTextId TextId { get; }
    public string? VoiceId { get; }
    public double PauseSeconds { get; }
    public string? AnimationTrigger { get; }

    /// <summary>创建台词并拒绝不能用于表现帧计时的时长。</summary>
    public DialogueLineDefinition(DialogueSpeaker Speaker, DialogueTextId TextId, string? VoiceId,
        double PauseSeconds, string? AnimationTrigger)
    {
        ArgumentNullException.ThrowIfNull(TextId);
        if (!double.IsFinite(PauseSeconds) || PauseSeconds < 0)
            throw new ArgumentOutOfRangeException(nameof(PauseSeconds), "台词展示时长必须是非负有限值。");
        if (!Enum.IsDefined(Speaker))
            throw new ArgumentOutOfRangeException(nameof(Speaker));

        this.Speaker = Speaker;
        this.TextId = TextId;
        this.VoiceId = VoiceId;
        this.PauseSeconds = PauseSeconds;
        this.AnimationTrigger = AnimationTrigger;
    }
}

/// <summary>描述一次局部回合计数上的有序指令块，可选限制播放阵营。</summary>
public sealed record DialogueTurnBlock
{
    public int TurnIndex { get; }
    public CombatSide? Side { get; }
    public IReadOnlyList<DialogueInstruction> Instructions { get; }
    /// <summary>仅供已有台词查询使用；实际执行以 Instructions 的完整顺序为准。</summary>
    public IReadOnlyList<DialogueLineDefinition> Lines { get; }

    /// <summary>仅按获得后的阵营交换次数调度，无需配置或预知初始阵营。</summary>
    public DialogueTurnBlock(int TurnIndex, IReadOnlyList<DialogueLineDefinition> Lines)
        : this(TurnIndex, null, Lines)
    {
    }

    /// <summary>保留原有台词构造及目标类型推断，交由完整指令队列调度。</summary>
    public DialogueTurnBlock(int TurnIndex, CombatSide? Side, IReadOnlyList<DialogueLineDefinition> Lines)
        : this(TurnIndex, Side, (IReadOnlyList<DialogueInstruction>)Lines)
    {
    }

    /// <summary>按声明顺序混排台词与切歌等独立指令。</summary>
    public DialogueTurnBlock(int TurnIndex, IReadOnlyList<DialogueInstruction> Instructions)
        : this(TurnIndex, null, Instructions)
    {
    }

    /// <summary>复制输入集合；显式阵营仅作可选过滤，保留既有脚本接入兼容性。</summary>
    public DialogueTurnBlock(int TurnIndex, CombatSide? Side, IReadOnlyList<DialogueInstruction> Instructions)
    {
        ArgumentNullException.ThrowIfNull(Instructions);
        if (TurnIndex < 0)
            throw new ArgumentOutOfRangeException(nameof(TurnIndex));
        if (Side is not (null or CombatSide.Player or CombatSide.Enemy))
            throw new ArgumentOutOfRangeException(nameof(Side));
        if (Instructions.Any(instruction => instruction is null))
            throw new ArgumentException("剧情块不能包含空指令。", nameof(Instructions));

        this.TurnIndex = TurnIndex;
        this.Side = Side;
        this.Instructions = Array.AsReadOnly(Instructions.ToArray());
        this.Lines = Array.AsReadOnly(Instructions.OfType<DialogueLineDefinition>().ToArray());
    }
}

/// <summary>向呈现层提供缺失文本日志所需的能力和调度位置。</summary>
public sealed record DialoguePlaybackContext(string PowerId, int TurnIndex, CombatSide Side);

/// <summary>单个能力持有的呈现端口，使实际播放与可控行为测试共用同一调度逻辑。</summary>
public interface ITurnDialogueView
{
    event Action<double>? FrameAdvanced;
    event Action? SkipRequested;
    event Action? Exited;

    /// <summary>显示当前段的遮罩并接入本地表现帧和输入。</summary>
    void Open();

    /// <summary>隐藏当前段并撤销临时输入处理，保留后续段落可复用的宿主。</summary>
    void Close();

    /// <summary>同时呈现本句文本及可选媒体，不启动另一条媒体等待链。</summary>
    void Present(DialogueLineDefinition line, DialoguePlaybackContext context);

    /// <summary>执行队列中的独立切歌指令，不创建台词表现或额外等待。</summary>
    void SwitchBgm(string bgmId, DialoguePlaybackContext context);

    /// <summary>结束当前句的气泡、声音和原生动作请求。</summary>
    void ClearLine();

    /// <summary>销毁当前能力持有的节点和事件订阅。</summary>
    void Destroy();
}
