using Godot;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Tomorin_Mod.Companions;
using STS2_Tomorin_Mod.Audio;

namespace STS2_Tomorin_Mod.Commands;

/// <summary>战斗内纯视觉队友入口。站位直接读取场景根节点，接口不接受位置参数。</summary>
public static class CompanionCmd
{
    public static NCompanion? Summon(Player owner, string scenePath, string? instanceId = null)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentException.ThrowIfNullOrWhiteSpace(scenePath);
        if (instanceId is not null) ArgumentException.ThrowIfNullOrWhiteSpace(instanceId);
        var ownerNode = ResolveOwner(owner);
        if (ownerNode is null) return null;
        var scene = GetPreloadedScene(owner, scenePath);
        return scene is null ? null : SummonLoaded(owner, ownerNode, scene, instanceId);
    }

    /// <summary>同一玩家和 instanceId 重复召唤返回已有对象。未指定 ID 时按 PackedScene 区分。</summary>
    public static NCompanion? Summon(Player owner, PackedScene scene, string? instanceId = null)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(scene);
        if (instanceId is not null) ArgumentException.ThrowIfNullOrWhiteSpace(instanceId);
        var ownerNode = ResolveOwner(owner);
        if (ownerNode is null) return null;
        // PackedScene 重载同样不能绕过关卡白名单或传入另一份临时加载的资源。
        if (string.IsNullOrEmpty(scene.ResourcePath) ||
            !ReferenceEquals(GetPreloadedScene(owner, scene.ResourcePath), scene))
            return null;
        return SummonLoaded(owner, ownerNode, scene, instanceId);
    }

    private static NCompanion SummonLoaded(Player owner, NCreature ownerNode, PackedScene scene, string? instanceId)
    {
        string id = instanceId ?? scene.ResourcePath;
        var existing = Find(owner, id);
        if (existing is not null) return existing;

        Node root = scene.Instantiate();
        if (root is not Node2D visual)
        {
            root.Free();
            throw new ArgumentException("队友场景根节点必须是 Node2D。", nameof(scene));
        }
        var companion = new NCompanion { Name = "Companion" };
        try
        {
            companion.Initialize(NCombatRoom.Instance!, ownerNode, visual, id);
            ownerNode.AddChild(companion);
            return companion;
        }
        catch
        {
            companion.Free();
            throw;
        }
    }

    private static CompanionDefinition? GetDefinition(Player owner, string scenePath)
    {
        var roster = (owner.Creature.CombatState?.Encounter as ICompanionEncounter)?.AllowedCompanions;
        var definition = roster?.FindScene(scenePath);
        if (definition is null)
            Log.Warn($"[Companion] 当前遭遇未配置队友场景：{scenePath}；已拒绝召唤，不执行临时加载。");
        return definition;
    }

    private static PackedScene? GetPreloadedScene(Player owner, string scenePath)
    {
        if (GetDefinition(owner, scenePath) is null) return null;
        // GetScene 自带同步加载回退，必须先确认有效缓存命中，再调用它。
        if (!PreloadManager.Cache.GetLoadedCacheAssets().Contains(scenePath))
        {
            Log.Warn($"[Companion] 队友场景尚未预加载：{scenePath}；请将名单接入遭遇 ExtraAssetPaths。");
            return null;
        }
        return PreloadManager.Cache.GetScene(scenePath);
    }

    /// <summary>仅播放当前关卡声明且已经预加载的队友语音，不走临时 GD.Load 或全局音频字典。</summary>
    public static bool TryPlayVoice(Player owner, string scenePath) => TryPlayVoice(owner, scenePath, out _);

    /// <summary>同时返回已缓存语音的时长，供同一句头顶气泡覆盖完整语音。</summary>
    public static bool TryPlayVoice(Player owner, string scenePath, out double durationSeconds)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentException.ThrowIfNullOrWhiteSpace(scenePath);
        durationSeconds = 0;
        if (ResolveOwner(owner) is null) return false;
        if (GetDefinition(owner, scenePath)?.VoicePath is not { } voicePath) return false;
        if (!PreloadManager.Cache.GetLoadedCacheAssets().Contains(voicePath))
        {
            Log.Warn($"[Companion] 队友语音尚未预加载：{voicePath}；已跳过，不执行临时加载。");
            return false;
        }
        var player = CustomAudioController.CustomSfxPlayer;
        player.Stream = PreloadManager.Cache.GetAsset<AudioStream>(voicePath);
        durationSeconds = player.Stream.GetLength();
        player.Play();
        return true;
    }

    public static NCompanion? Find(Player owner, string instanceId)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceId);
        return ResolveOwner(owner)?.GetChildren().OfType<NCompanion>()
            .FirstOrDefault(companion => companion.IsAvailable && companion.InstanceId == instanceId);
    }

    private static NCreature? ResolveOwner(Player owner)
    {
        if (TestMode.IsOn || NonInteractiveMode.IsActive ||
            !(CombatManager.Instance.IsStarting || CombatManager.Instance.IsInProgress) ||
            !owner.Creature.IsAlive || owner.Creature.CombatState is null)
            return null;
        var room = NCombatRoom.Instance;
        if (!GodotObject.IsInstanceValid(room) || room!.IsQueuedForDeletion() || !room.IsInsideTree())
            return null;
        var node = room.GetCreatureNode(owner.Creature);
        return GodotObject.IsInstanceValid(node) && !node!.IsQueuedForDeletion() && node.IsInsideTree()
            ? node : null;
    }
}
