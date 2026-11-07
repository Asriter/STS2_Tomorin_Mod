using System.Runtime.CompilerServices;
namespace Godot
{
    public class GodotObject { public static bool IsInstanceValid(object? value) => value != null; }
    public class Node : GodotObject
    {
        public bool NativePlaying; public int NativeStops; public string? NativeTrack;
        public void AddChild(Node child) { }
        public void Call(string method, params object[] args)
        {
            if (method == "stop_music") { NativePlaying = false; NativeStops++; }
            if (method == "update_music") { NativePlaying = true; NativeTrack = (string)args[0]; }
        }
    }
    public class SceneTree { public Node Root { get; } = new(); }
    public static class Engine { public static object GetMainLoop() => new SceneTree(); }
    public class AudioStream : GodotObject { public virtual AudioStream Duplicate() => new(); }
    public class AudioStreamMP3 : AudioStream
    {
        public string Id = ""; public bool Loop = true;
        public override AudioStream Duplicate() => new AudioStreamMP3 { Id = Id, Loop = Loop };
    }
    public class AudioStreamPlayer : Node
    {
        public string Bus = ""; public float VolumeLinear; public AudioStream? Stream;
        public int Plays, Stops; public bool Playing;
        public event Action? Finished;
        public void Play() { Plays++; Playing = true; }
        public void Stop() { Stops++; Playing = false; }
        public Action? CaptureFinished() => Finished;
        public void Finish() { Playing = false; Finished?.Invoke(); }
    }
    public static class AudioServer { public static int GetBusIndex(string name) => 0; }
    public static class Mathf { public static float Clamp(float n, float min, float max) => Math.Clamp(n, min, max); }
    public static class ResourceLoader
    {
        public static readonly Dictionary<string, AudioStreamMP3> Streams = [];
        public static bool Exists(string path) => Streams.ContainsKey(path);
    }
    public static class GD
    {
        public static T? Load<T>(string path) where T : class => ResourceLoader.Streams.GetValueOrDefault(path) as T;
    }
    public sealed class FileAccess : IDisposable
    {
        public enum ModeFlags { Read }
        public static string Json = "";
        public static FileAccess? Open(string path, ModeFlags mode) => new();
        public string GetAsText() => Json;
        public void Dispose() { }
    }
}
namespace BaseLib.Patches.Hooks { public class Placeholder { } }
namespace BaseLib.Config
{
    [AttributeUsage(AttributeTargets.Class)] public class ConfigHoverTipsByDefaultAttribute : Attribute { }
    public class ModConfig
    {
        public event EventHandler? ConfigChanged; public event Action? OnConfigReloaded;
        public void Changed() => ConfigChanged?.Invoke(this, EventArgs.Empty);
        public void Reloaded() => OnConfigReloaded?.Invoke();
    }
    public class SimpleModConfig : ModConfig { }
}
namespace MegaCrit.Sts2.Core.Logging
{
    public static class Log { public static void Warn(string msg) => Console.WriteLine(msg); }
}
namespace MegaCrit.Sts2.Core.Saves
{
    public class Settings { public float VolumeBgm = 1; }
    public class SaveManager { public static SaveManager Instance { get; } = new(); public Settings SettingsSave { get; } = new(); }
}
namespace MegaCrit.Sts2.Core.Helpers { public static class NonInteractiveMode { public static bool IsActive; } }
namespace MegaCrit.Sts2.Core.Models { public class EncounterModel { } public class CharacterModel { } }
namespace MegaCrit.Sts2.Core.Models.Events { public class TheArchitect { } }
namespace MegaCrit.Sts2.Core.Rooms
{
    public enum RoomType { Map, Monster, Elite, Boss, Event }
    public class AbstractRoom
    {
        public RoomType RoomType;
        public bool IsVictoryRoom => this is EventRoom e &&
            (e.CustomVictory || e.CanonicalEvent is MegaCrit.Sts2.Core.Models.Events.TheArchitect);
    }
    public class CombatRoom : AbstractRoom
    {
        public bool IsPreFinished; public MegaCrit.Sts2.Core.Models.EncounterModel Encounter = new();
    }
    public class EventRoom : AbstractRoom { public object CanonicalEvent = new(); public bool CustomVictory; }
}
namespace MegaCrit.Sts2.Core.Context
{
    public class Player { public ulong NetId; public MegaCrit.Sts2.Core.Models.CharacterModel Character = new(); }
    public static class LocalContext
    {
        public static ulong? NetId = 1;
        public static Player? GetMe(IEnumerable<Player> players) => players.FirstOrDefault(p => p.NetId == NetId);
    }
}
namespace MegaCrit.Sts2.Core.Combat
{
    public class CombatManager
    {
        public static CombatManager Instance { get; } = new();
        public bool IsInProgress, IsStarting; public object? CurrentCombatId;
        public event Action<MegaCrit.Sts2.Core.Rooms.CombatRoom>? CombatEnded;
        public void End(MegaCrit.Sts2.Core.Rooms.CombatRoom room) => CombatEnded?.Invoke(room);
    }
}
namespace MegaCrit.Sts2.Core.Runs
{
    using MegaCrit.Sts2.Core.Rooms;
    using MegaCrit.Sts2.Core.Nodes.Audio;
    public interface IRunState
    {
        int CurrentActIndex { get; }
        AbstractRoom? CurrentRoom { get; }
        IEnumerable<MegaCrit.Sts2.Core.Context.Player> Players { get; }
    }
    public class RunState : IRunState
    {
        public int CurrentActIndex { get; set; }
        public AbstractRoom? CurrentRoom { get; set; }
        public IEnumerable<MegaCrit.Sts2.Core.Context.Player> Players { get; set; } = [];
    }
    public class RunManager
    {
        public static RunManager Instance { get; } = new();
        public bool IsCleaningUp, IsInProgress = true, IsGameOver;
        public RunState State = new(); public TaskCompletionSource? ActGate;
        public event Action? RoomEntered;
        public void EnterRoom(AbstractRoom room) { State.CurrentRoom = room; RoomEntered?.Invoke(); }
        [MethodImpl(MethodImplOptions.NoInlining)] public async Task EnterAct(int currentActIndex, bool doTransition = true)
        {
            State.CurrentActIndex = currentActIndex;
            NRunMusicController.Instance!.UpdateMusic();
            EnterRoom(new AbstractRoom());
            if (ActGate != null) await ActGate.Task;
        }
        [MethodImpl(MethodImplOptions.NoInlining)] public void CleanUp(bool graceful = true) { }
        [MethodImpl(MethodImplOptions.NoInlining)] public void OnEnded(bool isVictory) { }
    }
}
namespace MegaCrit.Sts2.Core.Nodes.Audio
{
    using Godot;
    using MegaCrit.Sts2.Core.Runs;
    public class NRunMusicController : Node
    {
        public static NRunMusicController? Instance;
        private Node _proxy = new(); public Node Proxy => _proxy;
        public int StopCustomCalls;
        private IRunState? _runState;
        [MethodImpl(MethodImplOptions.NoInlining)] public void SetRunState(IRunState runState) { _runState = runState; }
        [MethodImpl(MethodImplOptions.NoInlining)] public void _ExitTree() { StopMusic(); }
        [MethodImpl(MethodImplOptions.NoInlining)] public void UpdateMusic() { _proxy.Call("update_music", "act"); }
        [MethodImpl(MethodImplOptions.NoInlining)] public void PlayCustomMusic(string customMusic) { _proxy.Call("update_music", customMusic); }
        [MethodImpl(MethodImplOptions.NoInlining)] public void StopCustomMusic() { StopCustomCalls++; _proxy.Call("update_music", "act"); }
        [MethodImpl(MethodImplOptions.NoInlining)] public void StopMusic() { _proxy.Call("stop_music"); }
        public void UpdateTrack() => UpdateTrack("Progress", 0f);
        [MethodImpl(MethodImplOptions.NoInlining)] public void UpdateTrack(string label, float trackIndex) { }
    }
}
