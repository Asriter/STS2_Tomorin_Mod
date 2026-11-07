extern alias Game;
global using MegaSprite = Game::MegaCrit.Sts2.Core.Bindings.MegaSpine.MegaSprite;
using Godot;

namespace MegaCrit.Sts2.Core.Bindings.MegaSpine { internal static class BindingNamespaceMarker { } }
namespace MegaCrit.Sts2.Core.Combat
{
    public interface ICombatState { MegaCrit.Sts2.Core.Models.EncounterModel? Encounter { get; } }
    public sealed class CombatState : ICombatState { public MegaCrit.Sts2.Core.Models.EncounterModel? Encounter { get; set; } }
    public sealed class CombatManager
    {
        public static CombatManager Instance { get; } = new();
        public bool IsStarting { get; set; }
        public bool IsInProgress { get; set; } = true;
    }
}
namespace MegaCrit.Sts2.Core.Entities.Creatures
{
    public sealed class Creature
    {
        public bool IsAlive { get; set; } = true;
        public MegaCrit.Sts2.Core.Combat.ICombatState? CombatState { get; set; }
    }
}
namespace MegaCrit.Sts2.Core.Entities.Players
{
    public sealed class Player
    {
        public MegaCrit.Sts2.Core.Entities.Creatures.Creature Creature { get; } = new();
    }
}
namespace MegaCrit.Sts2.Core.Helpers { public static class NonInteractiveMode { public static bool IsActive { get; set; } } }
namespace MegaCrit.Sts2.Core.Models { public class EncounterModel { } }
namespace MegaCrit.Sts2.Core.Logging
{
    public static class Log
    {
        public static List<string> Warnings { get; } = [];
        public static void Warn(string message) => Warnings.Add(message);
    }
}
namespace MegaCrit.Sts2.Core.Assets
{
    public static class PreloadManager { public static AssetCache Cache { get; } = new(); }
    public sealed class AssetCache
    {
        private readonly Dictionary<string, Resource> _assets = [];
        public int CacheReadCount { get; private set; }
        public int FallbackLoadCount { get; private set; }
        public void SetAsset(string path, Resource resource) => _assets[path] = resource;
        public void Remove(string path) => _assets.Remove(path);
        public void Clear()
        {
            foreach (var resource in _assets.Values.Distinct())
                if (GodotObject.IsInstanceValid(resource)) resource.Dispose();
            _assets.Clear();
        }
        public IReadOnlySet<string> GetLoadedCacheAssets() => _assets.Where(pair => GodotObject.IsInstanceValid(pair.Value))
            .Select(pair => pair.Key).ToHashSet(StringComparer.Ordinal);
        public T GetAsset<T>(string path) where T : Resource
        {
            ++CacheReadCount;
            if (_assets.TryGetValue(path, out var resource) && GodotObject.IsInstanceValid(resource)) return (T)resource;
            ++FallbackLoadCount;
            throw new InvalidOperationException("Unexpected synchronous cache fallback: " + path);
        }
        public PackedScene GetScene(string path) => GetAsset<PackedScene>(path);
    }
}
namespace STS2_Tomorin_Mod.Audio
{
    public static class CustomAudioController
    {
        private static AudioStreamPlayer? _player;
        public static AudioStreamPlayer CustomSfxPlayer
        {
            get
            {
                if (!GodotObject.IsInstanceValid(_player))
                {
                    _player = new AudioStreamPlayer();
                    ((SceneTree)Engine.GetMainLoop()).Root.AddChild(_player);
                }
                return _player!;
            }
        }
        public static void Reset()
        {
            if (GodotObject.IsInstanceValid(_player))
            {
                _player!.Stop();
                _player.Stream = null;
                _player.QueueFree();
            }
            _player = null;
        }
    }
}
namespace MegaCrit.Sts2.Core.TestSupport { public static class TestMode { public static bool IsOn { get; set; } } }
namespace MegaCrit.Sts2.Core.Localization
{
    public sealed class LocString(string value) { public string GetFormattedText() => value; }
}
namespace MegaCrit.Sts2.Core.Nodes.Combat
{
    public partial class NCreature : Control
    {
        public MegaCrit.Sts2.Core.Entities.Creatures.Creature Entity { get; set; } = null!;
    }
}
namespace MegaCrit.Sts2.Core.Nodes.Rooms
{
    public partial class NCombatRoom : Control
    {
        public static NCombatRoom? Instance { get; set; }
        public List<MegaCrit.Sts2.Core.Nodes.Combat.NCreature> CreatureNodes { get; } = [];
        public MegaCrit.Sts2.Core.Nodes.Combat.NCreature? GetCreatureNode(MegaCrit.Sts2.Core.Entities.Creatures.Creature c)
            => CreatureNodes.FirstOrDefault(node => node.Entity == c);
    }
}
namespace MegaCrit.Sts2.Core.Nodes.Vfx.Utilities { public enum DialogueSide { Left, Right } }
namespace MegaCrit.Sts2.Core.Nodes.Vfx
{
    public enum VfxColor { White, Blue }
    /// <summary>只替代本体缓存和气泡美术；真实坐标、入树、释放、Control 输入均由 Godot 验证。</summary>
    public partial class NSpeechBubbleVfx : Control
    {
        public static IEnumerable<string> AssetPaths => ["res://scenes/vfx/vfx_speech_bubble.tscn"];
        private Vector2 _start;
        public string Text { get; private set; } = "";
        public double Seconds { get; private set; }
        public Utilities.DialogueSide Side { get; private set; }
        public static bool Suppressed { get; set; }
        public static NSpeechBubbleVfx? Create(string text, Utilities.DialogueSide side, Vector2 globalPosition,
            double seconds, VfxColor color = VfxColor.White)
        {
            if (Suppressed) return null;
            var bubble = new NSpeechBubbleVfx { _start = globalPosition, Text = text, Seconds = seconds, Side = side };
            bubble.AddChild(new Button { Name = "HitTestChild" });
            return bubble;
        }
        public override void _Ready()
        {
            GlobalPosition = _start;
            GetTree().CreateTimer(Seconds).Timeout += () => { if (GodotObject.IsInstanceValid(this)) QueueFree(); };
        }
    }
}
