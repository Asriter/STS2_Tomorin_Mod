using System.Text.Json;
using Godot;
using MegaCrit.Sts2.Core.Logging;

namespace STS2_Tomorin_Mod.Audio;

internal static class CharacterPlaylistCatalog
{
    internal const string Root = "res://STS2_Tomorin_Mod/sound/music/";
    private static IReadOnlyDictionary<string, string[]>? _playlists;

    internal static string[] Get(string character)
    {
        if (_playlists == null)
        {
            try
            {
                using var file = Godot.FileAccess.Open(Root + "character_playlists.json", Godot.FileAccess.ModeFlags.Read);
                if (file == null) throw new InvalidDataException("Playlist manifest is missing from the PCK.");
                _playlists = Parse(file.GetAsText());
            }
            catch (Exception ex)
            {
                Log.Warn($"[CharacterPlaylist] Cannot read playlists; using original music: {ex.Message}");
                _playlists = new Dictionary<string, string[]>();
            }
        }
        return _playlists.TryGetValue(character, out var tracks) ? tracks : [];
    }

    internal static IReadOnlyDictionary<string, string[]> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.GetProperty("version").GetInt32() != 1)
            throw new InvalidDataException("Unsupported playlist version.");
        var result = new Dictionary<string, string[]>();
        foreach (string character in new[] { "tomorin" })
        {
            if (!doc.RootElement.TryGetProperty(character, out var list)) continue;
            var tracks = list.EnumerateArray().Select(e => e.GetString() ?? "").ToArray();
            if (tracks.Any(t => !IsValidTrackId(t)))
                throw new InvalidDataException($"Invalid filename in {character} playlist.");
            // Duplicate manifest entries must not cause repeats within a shuffle round.
            result[character] = tracks.Distinct(StringComparer.Ordinal).ToArray();
        }
        return result;
    }

    internal static bool IsValidTrackId(string id) => !string.IsNullOrWhiteSpace(id)
        && id == id.Trim() && !id.Contains("..") && !id.Contains('.')
        && id.IndexOfAny(['/', '\\', ':', '*', '?', '"', '<', '>', '|']) < 0
        && !id.Any(char.IsControl);

    internal static AudioStreamMP3? LoadTrack(string id)
    {
        try
        {
            string path = Root + id + ".mp3";
            if (!ResourceLoader.Exists(path)) return null;
            // A copy is essential: placeholder tracks also serve looping Boss music.
            if (GD.Load<AudioStreamMP3>(path)?.Duplicate() is not AudioStreamMP3 stream) return null;
            stream.Loop = false;
            return stream;
        }
        catch (Exception ex)
        {
            Log.Warn($"[CharacterPlaylist] Cannot load {id}: {ex.Message}");
            return null;
        }
    }
}
