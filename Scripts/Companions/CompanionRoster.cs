using MegaCrit.Sts2.Core.Nodes.Vfx;

namespace STS2_Tomorin_Mod.Companions;

/// <summary>关卡脚本声明的队友资源。场景依赖（骨骼、图集、纹理）由 Godot 随 PackedScene 加载。</summary>
public sealed record CompanionDefinition
{
    public string Id { get; }
    public string ScenePath { get; }
    public string? VoicePath { get; }

    public CompanionDefinition(string id, string scenePath, string? voicePath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ValidateResourcePath(scenePath);
        if (voicePath is not null) ValidateResourcePath(voicePath);
        Id = id;
        ScenePath = scenePath;
        VoicePath = voicePath;
    }

    private static void ValidateResourcePath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!path.StartsWith("res://", StringComparison.Ordinal))
            throw new ArgumentException("队友资源必须使用完整的 res:// 路径。", nameof(path));
    }
}

/// <summary>不可变的关卡白名单及预加载清单；不保存 Godot 对象或跨房间运行状态。</summary>
public sealed class CompanionRoster
{
    private readonly Dictionary<string, CompanionDefinition> _byScene;
    public IReadOnlyList<CompanionDefinition> Definitions { get; }
    public IReadOnlyList<string> AssetPaths { get; }

    public CompanionRoster(IEnumerable<CompanionDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        var copy = definitions.ToArray();
        if (copy.Any(definition => definition is null))
            throw new ArgumentException("队友配置不能包含空项。", nameof(definitions));
        if (copy.Select(definition => definition.Id).Distinct(StringComparer.Ordinal).Count() != copy.Length ||
            copy.Select(definition => definition.ScenePath).Distinct(StringComparer.Ordinal).Count() != copy.Length)
            throw new ArgumentException("同一关卡的队友 ID 和场景路径均须唯一。", nameof(definitions));
        Definitions = Array.AsReadOnly(copy);
        _byScene = copy.ToDictionary(definition => definition.ScenePath, StringComparer.Ordinal);
        AssetPaths = Array.AsReadOnly(copy.SelectMany(definition => definition.VoicePath is { } voice
                ? new[] { definition.ScenePath, voice } : new[] { definition.ScenePath })
            .Concat(copy.Length == 0 ? [] : NSpeechBubbleVfx.AssetPaths)
            .Distinct(StringComparer.Ordinal).ToArray());
    }

    public CompanionDefinition? FindScene(string scenePath) => _byScene.GetValueOrDefault(scenePath);
}

/// <summary>由当前实际遭遇提供白名单；未实现的关卡默认不允许召唤队友。</summary>
public interface ICompanionEncounter
{
    CompanionRoster AllowedCompanions { get; }
}
