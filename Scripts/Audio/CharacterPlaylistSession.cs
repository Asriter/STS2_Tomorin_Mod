using BaseLib.Config;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Nodes.Audio;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using STS2_Tomorin_Mod.Characters;
using static STS2_Tomorin_Mod.Audio.CustomAudioController;

namespace STS2_Tomorin_Mod.Audio;

/// <summary>One local run's playlist; room changes never recreate a playing stream.</summary>
internal static class CharacterPlaylistSession
{
    private static IRunState? _run;
    private static NRunMusicController? _controller;
    private static CharacterPlaylistState? _state;
    private static string? _character;
    private static string[] _tracks = [];
    private static readonly HashSet<int> FailedTracks = [];
    private static bool _initialized, _roomReady, _ended, _specialMusic, _nativeEncounter;
    private static AbstractRoom? _specialRoom;
    private static CombatRoom? _encounterRoom;
    private static object? _combatId;
    private static long _session;

    // Explicit opt-out for third-party Boss encounters that should use the playlist.
    internal static readonly HashSet<Type> BossExclusions = [];

    internal static void Initialize(ModConfig config)
    {
        if (_initialized) return;
        _initialized = true;
        config.ConfigChanged += (_, _) => ConfigChanged();
        config.OnConfigReloaded += ConfigChanged;
        RunManager.Instance.RoomEntered += RoomEntered;
        CombatManager.Instance.CombatEnded += CombatEnded;
    }

    internal static void BindRun(NRunMusicController controller, IRunState run)
    {
        if (ReferenceEquals(run, _run) && ReferenceEquals(controller, _controller)) return;
        ResetRun();
        _run = run;
        _controller = controller;
        _state = new CharacterPlaylistState(run.CurrentActIndex, TomorinModConfig.UseModBgm);
        _ended = false;
    }

    internal static void ResetRun()
    {
        ++_session;
        StopMusic();
        _run = null;
        _controller = null;
        _state = null;
        _tracks = [];
        _character = null;
        FailedTracks.Clear();
        _roomReady = _specialMusic = _nativeEncounter = false;
        _ended = true;
        _specialRoom = null;
        _encounterRoom = null;
        _combatId = null;
    }

    internal static void Unbind(NRunMusicController controller)
    {
        if (ReferenceEquals(controller, _controller)) ResetRun();
    }

    internal static void EndRun()
    {
        _ended = true;
        StopMusic();
    }

    private static bool IsModBoss(CombatRoom room) => room.RoomType == RoomType.Boss
        && !BossExclusions.Contains(room.Encounter.GetType())
        && room.Encounter.GetType().Assembly != typeof(EncounterModel).Assembly;

    private static bool ActiveBoss => _run?.CurrentRoom is CombatRoom room
        && !room.IsPreFinished && IsModBoss(room);

    private static bool Ready => !_ended && _roomReady && _run?.CurrentRoom != null
        && !NonInteractiveMode.IsActive && !RunManager.Instance.IsCleaningUp
        && RunManager.Instance.IsInProgress && !RunManager.Instance.IsGameOver
        && (_state == null || _state.Transitioning || _run.CurrentActIndex == _state.ActIndex)
        && RunMusicBridge.Ready(_controller);

    private static void ResolveCharacter()
    {
        if (_run == null || _character != null) return;
        // This overload returns null while local identity is still being established.
        var player = LocalContext.GetMe(_run.Players);
        string? character = player?.Character switch
        {
            Tomorin => "tomorin",
            _ => null
        };
        if (character == null) return;
        _character = character;
        _tracks = CharacterPlaylistCatalog.Get(character);
    }

    private static void RoomEntered()
    {
        if (_run == null || _ended) return;
        _roomReady = true;
        if (_specialMusic && !ReferenceEquals(_specialRoom, _run.CurrentRoom))
        {
            _specialMusic = false;
            StopOwnedMusic(BgmOwner.Encounter);
        }
        if (_run.CurrentRoom is EventRoom { CanonicalEvent: TheArchitect })
        {
            bool restore = Owner == BgmOwner.CharacterPlaylist;
            EndRun();
            if (restore) RunMusicBridge.Restore(_controller);
            return;
        }
        Reconcile();
    }

    internal static void Reconcile()
    {
        if (RunMusicBridge.Bypass || !Ready || _state == null) return;
        ResolveCharacter();
        if (Owner == BgmOwner.CharacterPlaylist)
        {
            RunMusicBridge.StopNative(_controller);
            return; // Includes ordinary victories and room changes: no Stop/Play.
        }
        if (Owner == BgmOwner.Encounter)
        {
            RunMusicBridge.StopNative(_controller);
            if (!_state.Enabled || ActiveBoss || _specialMusic) return;
        }
        if (_tracks.Length == 0 || !CharacterPlaylistPolicy.CanStart(_state, Ready, ActiveBoss, _specialMusic)) return;
        PlaySelectedTrack();
    }

    private static void PlaySelectedTrack()
    {
        if (_state == null || _tracks.Length == 0) return;
        for (int attempt = 0; attempt < _tracks.Length; ++attempt)
        {
            int candidate = _state.SelectTrack(_tracks.Length, FailedTracks);
            if (candidate < 0) break;
            var stream = CharacterPlaylistCatalog.LoadTrack(_tracks[candidate]);
            if (stream == null)
            {
                FailedTracks.Add(candidate);
                Log.Warn($"[CharacterPlaylist] Skipping unavailable track: {_tracks[candidate]}");
                continue;
            }
            long session = _session;
            PlayOwned(stream, BgmOwner.CharacterPlaylist, () => Finished(session));
            _state.Played(candidate);
            _nativeEncounter = false;
            _encounterRoom = null;
            _combatId = null;
            RunMusicBridge.StopNative(_controller);
            return;
        }
        bool wasPlaying = Owner == BgmOwner.CharacterPlaylist;
        StopOwnedMusic(BgmOwner.CharacterPlaylist);
        if (wasPlaying) RunMusicBridge.Restore(_controller);
    }

    private static void Finished(long session)
    {
        if (session != _session || _state == null || Owner != BgmOwner.CharacterPlaylist) return;
        // Combat identity deliberately does not participate in this check.
        if (!CharacterPlaylistPolicy.CanStart(_state, Ready, false, _specialMusic || _nativeEncounter)) return;
        _state.Advance();
        PlaySelectedTrack();
    }

    private static void ConfigChanged()
    {
        if (_state == null || !_state.SetEnabled(TomorinModConfig.UseModBgm, ActiveBoss)) return;
        if (!_state.Enabled)
        {
            bool restore = Owner == BgmOwner.CharacterPlaylist;
            StopOwnedMusic(BgmOwner.CharacterPlaylist);
            if (restore && Ready) RunMusicBridge.Restore(_controller);
        }
        else Reconcile();
    }

    /// <summary>Called only after a custom audio resource has loaded successfully.</summary>
    internal static void EncounterWillPlay()
    {
        if (_run?.CurrentRoom is CombatRoom room)
        {
            _specialMusic = false;
            _specialRoom = null;
            _encounterRoom = room;
            _combatId = CombatManager.Instance.CurrentCombatId;
            if (IsModBoss(room)) _state?.InterruptByBoss(Owner == BgmOwner.CharacterPlaylist);
        }
        else
        {
            _specialMusic = true;
            _specialRoom = _run?.CurrentRoom;
        }
    }

    /// <returns>Whether the game's native custom music request should execute.</returns>
    internal static bool PlayCustomMusic(string music)
    {
        if (RunMusicBridge.Bypass || NonInteractiveMode.IsActive) return true;
        bool combat = _run?.CurrentRoom is CombatRoom;
        if (combat && _specialMusic && !ReferenceEquals(_specialRoom, _run!.CurrentRoom))
        {
            _specialMusic = false;
            _specialRoom = null;
        }
        if (combat && !ActiveBoss)
        {
            _roomReady = true; // Supports loading directly into an ordinary or vanilla Boss fight.
            Reconcile();
            if (Owner == BgmOwner.CharacterPlaylist) return false;
        }
        if (!music.StartsWith("event:", StringComparison.OrdinalIgnoreCase)
            && TryPlayEncounterMusic(music)) return false;
        // FMOD event (including third-party bosses), or unresolved custom asset.
        EncounterWillPlay();
        StopMusic();
        _nativeEncounter = combat;
        return true;
    }

    private static void CombatEnded(CombatRoom room)
    {
        if (!ReferenceEquals(room, _run?.CurrentRoom) || !ReferenceEquals(room, _encounterRoom)
            || !Equals(_combatId, CombatManager.Instance.CurrentCombatId)) return;
        EndEncounter();
    }

    internal static void TrackUpdated(string label, float value)
    {
        if (RunMusicBridge.Bypass) return;
        if (label == "Progress" && Math.Abs(value - 7f) < .001f
            && !CombatManager.Instance.IsStarting && !CombatManager.Instance.IsInProgress
            && _run?.CurrentRoom is CombatRoom { IsPreFinished: true } room)
            CombatEnded(room);
        Reconcile();
    }

    private static void EndEncounter()
    {
        // Set waiting before clearing ownership: reconciliation must never restart the interrupted song.
        if (_encounterRoom != null && IsModBoss(_encounterRoom)) _state?.BossEnded();
        StopOwnedMusic(BgmOwner.Encounter);
        if (_nativeEncounter) RunMusicBridge.StopNative(_controller);
        _nativeEncounter = false;
        _encounterRoom = null;
        _combatId = null;
    }

    internal static void CustomMusicStopped()
    {
        if (RunMusicBridge.Bypass) return;
        if (_encounterRoom != null && !CombatManager.Instance.IsStarting && !CombatManager.Instance.IsInProgress)
            EndEncounter();
        if (_specialMusic)
        {
            _specialMusic = false;
            _specialRoom = null;
            StopOwnedMusic(BgmOwner.Encounter);
        }
        Reconcile();
    }

    internal static void NativeStopped()
    {
        if (RunMusicBridge.Bypass) return;
        // StopMusic also occurs during room/act transitions. Run teardown is handled separately.
        if (_run == null || _ended) StopMusic();
    }

    internal readonly record struct ActTransition(long Session, long Token, int Target);

    internal static ActTransition BeginAct(int target)
    {
        if (_state == null || _state.ActIndex == target) return default;
        var transition = new ActTransition(_session, _state.BeginTransition(), target);
        StopOwnedMusic(BgmOwner.CharacterPlaylist);
        return transition;
    }

    internal static async Task CompleteAct(Task original, ActTransition transition)
    {
        bool success = false;
        try { await original; success = true; }
        finally
        {
            if (_state != null && transition.Session == _session)
            {
                _state.FinishTransition(transition.Token, transition.Target, _run!.CurrentActIndex, _tracks.Length, success);
                if (success) _roomReady = true;
                // Never let a failed transition into an intermediate act restart the old playlist.
                if (success || _run!.CurrentActIndex == _state.ActIndex) Reconcile();
            }
        }
    }
}
