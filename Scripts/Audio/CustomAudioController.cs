using BaseLib.Patches.Hooks;
using Godot;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Saves;

namespace STS2_Tomorin_Mod.Audio;

public static class CustomAudioController
{
    internal const string SfxBus = "SFX";
    internal enum BgmOwner { None, Encounter, CharacterPlaylist }
    internal static BgmOwner Owner { get; private set; }
    private static Action? _finished;
    private static long _generation;
    private static AudioStreamPlayer? _customBgmPlayer;
    private static AudioStreamPlayer? _customSfxPlayer;
    
    private static readonly Dictionary<string, AudioStream> _sfxDict = new Dictionary<string, AudioStream>();

    public static AudioStreamPlayer CustomBgmPlayer
    {
        get
        {
            if (_customBgmPlayer == null || !GodotObject.IsInstanceValid(_customBgmPlayer))
            {
                _customBgmPlayer = new AudioStreamPlayer();
                // 添加到全局的场景树中，确保跨场景不会被销毁
                var tree = Engine.GetMainLoop() as SceneTree;
                tree?.Root.AddChild(_customBgmPlayer);
            
                // 总音量和后台静音由游戏的 Master 总线统一控制。
                _customBgmPlayer.Bus = "Master";
                ApplyBgmVolume(SaveManager.Instance.SettingsSave.VolumeBgm);
            }
            
            return _customBgmPlayer;
        }
    }

    public static AudioStreamPlayer CustomSfxPlayer
    {
        get
        {
            if (_customSfxPlayer == null || !GodotObject.IsInstanceValid(_customSfxPlayer))
            {
                _customSfxPlayer = new AudioStreamPlayer();
                // 添加到全局的场景树中，确保跨场景不会被销毁
                var tree = Engine.GetMainLoop() as SceneTree;
                tree?.Root.AddChild(_customSfxPlayer);
            
                // 分类音量由游戏的 SFX 总线控制，不能在播放器上重复衰减。
                if (AudioServer.GetBusIndex(SfxBus) < 0)
                {
                    Log.Warn("[CustomAudioController] SFX audio bus is missing; Godot will fall back to Master and SFX volume settings will not apply.");
                }
                _customSfxPlayer.Bus = SfxBus;
                _customSfxPlayer.VolumeLinear = 1f;
            }
            
            return _customSfxPlayer;
        }
    }

    public static void PlayMusic(string path)
    {
        TryPlayEncounterMusic(path);
    }

    internal static bool TryPlayEncounterMusic(string path)
    {
        if (MegaCrit.Sts2.Core.Helpers.NonInteractiveMode.IsActive) return false;
        if (!CharacterPlaylistCatalog.IsValidTrackId(path)) return false;
        try
        {
            if (!ResourceLoader.Exists(GetBgmPath(path))) return false;
            var stream = GD.Load<AudioStream>(GetBgmPath(path));
            if (stream == null) return false;
            CharacterPlaylistSession.EncounterWillPlay();
            PlayOwned(stream, BgmOwner.Encounter, null);
            RunMusicBridge.StopNative(MegaCrit.Sts2.Core.Nodes.Audio.NRunMusicController.Instance);
            return true;
        }
        catch (Exception ex)
        {
            Log.Warn($"[CustomAudioController] Cannot play {path}: {ex.Message}");
            return false;
        }
    }

    internal static void PlayOwned(AudioStream stream, BgmOwner owner, Action? finished)
    {
        StopMusic();
        var player = CustomBgmPlayer;
        Owner = owner;
        long generation = _generation;
        if (finished != null)
        {
            _finished = () =>
            {
                if (generation == _generation && Owner == owner) finished();
            };
            player.Finished += _finished;
        }
        ApplyBgmVolume(SaveManager.Instance.SettingsSave.VolumeBgm);
        player.Stream = stream;
        player.Play();
    }

    internal static void StopOwnedMusic(BgmOwner owner)
    {
        if (Owner == owner) StopMusic();
    }

    /// <summary>同步音乐分类音量；设置变化不创建节点，也不重启播放。</summary>
    internal static void ApplyBgmVolume(float volume)
    {
        if (_customBgmPlayer == null || !GodotObject.IsInstanceValid(_customBgmPlayer))
            return;

        // 与 NAudioManager.SetBgmVol 的平方曲线一致；Master 已在总线上应用。
        float value = Mathf.Clamp(volume, 0f, 1f);
        _customBgmPlayer.VolumeLinear = value * value;
    }

    public static void StopMusic()
    {
        ++_generation;
        if (_customBgmPlayer != null && GodotObject.IsInstanceValid(_customBgmPlayer))
        {
            if (_finished != null) _customBgmPlayer.Finished -= _finished;
            _customBgmPlayer.Stop();
            _customBgmPlayer.Stream = null;
        }
        _finished = null;
        Owner = BgmOwner.None;
    }
    
    //音效相关
    public static void PlaySfx(string path)
    {
        TryPlaySfx(path);
    }

    /// <summary>播放存在的音效；支持带扩展名的语音路径，旧编号仍默认使用 MP3。</summary>
    public static bool TryPlaySfx(string path)
    {
        var stream = LoadSfx(path);
        if (stream is null) return false;

        var player = CustomSfxPlayer;
        player.Stream = stream;
        player.Play();
        return true;
    }

    internal static AudioStream? LoadSfx(string path)
    {
        if (_sfxDict.TryGetValue(path, out var stream)) return stream;

        string resourcePath = GetSfxPath(path);
        if (!ResourceLoader.Exists(resourcePath)) return null;

        stream = GD.Load<AudioStream>(resourcePath);
        if (stream is not null) _sfxDict[path] = stream;
        return stream;
    }

    private static string GetSfxPath(string path)
    {
        string extension = System.IO.Path.HasExtension(path) ? string.Empty : ".mp3";
        return $"res://STS2_Tomorin_Mod/sound/sfx/{path}{extension}";
    }

    private static string GetBgmPath(string path)
    {
        return $"res://STS2_Tomorin_Mod/sound/music/{path}.mp3";
    }
}
