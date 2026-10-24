namespace STS2_Tomorin_Mod.Audio;

/// <summary>Pure, run-local sequencing. Nothing in this state is serialized.</summary>
internal sealed class CharacterPlaylistState(int actIndex, bool enabled, Random? random = null)
{
    public int TrackIndex { get; private set; }
    public int ActIndex { get; private set; } = actIndex;
    public bool Enabled { get; private set; } = enabled;
    public bool HasPlayed { get; private set; }
    public int? InterruptedIndex { get; private set; }
    public bool AwaitingNextAct { get; private set; }
    public bool Transitioning { get; private set; }
    private long _transition;
    private readonly Random _random = random ?? new Random();
    private readonly List<int> _remaining = [];
    private bool _advance = true;

    public void Played(int index)
    {
        TrackIndex = index;
        HasPlayed = true;
        _advance = false;
        _remaining.Remove(index);
    }

    public void Advance() => _advance = true;

    /// <summary>Peek until playback succeeds. Failed files are excluded for this run.</summary>
    public int SelectTrack(int count, IReadOnlySet<int> failed)
    {
        if (!_advance && HasPlayed && !failed.Contains(TrackIndex)) return TrackIndex;
        _remaining.RemoveAll(failed.Contains);
        if (_remaining.Count == 0)
        {
            for (int i = 0; i < count; ++i)
                if (!failed.Contains(i)) _remaining.Add(i);
            // Fisher-Yates uses local audio randomness, never the game's gameplay RNG.
            for (int i = _remaining.Count - 1; i > 0; --i)
            {
                int j = _random.Next(i + 1);
                (_remaining[i], _remaining[j]) = (_remaining[j], _remaining[i]);
            }
            // Also avoid an immediate repeat at the boundary between complete rounds.
            if (_remaining.Count > 1 && HasPlayed && _remaining[0] == TrackIndex)
            {
                int j = _random.Next(1, _remaining.Count);
                (_remaining[0], _remaining[j]) = (_remaining[j], _remaining[0]);
            }
        }
        return _remaining.Count > 0 ? _remaining[0] : -1;
    }

    private void ResetRound()
    {
        TrackIndex = 0;
        HasPlayed = false;
        _remaining.Clear();
        _advance = true;
    }

    public bool SetEnabled(bool enabled, bool bossActive)
    {
        if (Enabled == enabled) return false;
        Enabled = enabled;
        if (InterruptedIndex == null)
        {
            ResetRound();
        }
        if (enabled && bossActive) AwaitingNextAct = true;
        return true;
    }

    public void InterruptByBoss(bool playlistWasPlaying)
    {
        if (playlistWasPlaying && InterruptedIndex == null)
            InterruptedIndex = TrackIndex;
    }

    public void BossEnded()
    {
        if (InterruptedIndex != null) AwaitingNextAct = true;
    }

    public long BeginTransition()
    {
        Transitioning = true;
        return ++_transition;
    }

    public bool FinishTransition(long token, int targetAct, int actualAct, int count, bool success)
    {
        if (token != _transition || !Transitioning) return false;
        Transitioning = false;
        if (!success || targetAct != actualAct) return false;
        if (targetAct != ActIndex)
        {
            if (Enabled && HasPlayed && count > 0) Advance();
            else ResetRound();
            InterruptedIndex = null;
            AwaitingNextAct = false;
            ActIndex = targetAct;
        }
        return true;
    }
}

internal static class CharacterPlaylistPolicy
{
    public static bool CanStart(CharacterPlaylistState state, bool ready, bool boss, bool specialMusic)
        => ready && state.Enabled && !state.Transitioning && !state.AwaitingNextAct
            && !boss && !specialMusic;
}
