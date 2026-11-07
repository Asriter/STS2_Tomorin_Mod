namespace STS2_Tomorin_Mod.Dialogue;

/// <summary>统一文本缺失和格式化失败的提示，不让可诊断的文本问题中断剧情。</summary>
public static class DialogueTextResolver
{
    public const string MissingText = "文本缺失！！！！";

    /// <summary>解析本地化文本；错误日志同时记录具体能力、计数、阵营和文本标识。</summary>
    public static string Resolve(DialogueTextId id, DialoguePlaybackContext context,
        Func<DialogueTextId, string?> lookup, Action<string> reportError)
    {
        try
        {
            string? text = lookup(id);
            if (text is not null)
                return text;
            reportError(FormatError(id, context, "找不到本地化文本"));
        }
        catch (Exception exception)
        {
            reportError(FormatError(id, context, exception.Message));
        }
        return MissingText;
    }

    /// <summary>生成能定位到脚本边界和本地化键的错误信息。</summary>
    private static string FormatError(DialogueTextId id, DialoguePlaybackContext context, string reason)
    {
        return $"[TurnDialogue] Power={context.PowerId}, TurnIndex={context.TurnIndex}, Side={context.Side}, " +
            $"Table={id.Table}, Key={id.Key}: {reason}";
    }
}
