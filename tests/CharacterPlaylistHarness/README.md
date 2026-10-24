# Character playlist BGM checks

`CharacterPlaylistHarness.csproj` source-links the production audio controller, playlist catalog/state/session, native bridge, config, and Harmony patches. It patches a small simulated game host with the real Harmony library. The host assembly is separate so third-party Boss detection uses the same assembly boundary as the game. No game save or audio device is used.

Run from the repository root (adjust the game installation path if needed):

```powershell
dotnet run --project tests/CharacterPlaylistHarness/CharacterPlaylistHarness.csproj -p:Sts2DataDir="D:/SteamLibrary/steamapps/common/Slay the Spire 2/data_sts2_windows_x86_64"
```

The 34 scenarios assert actual player Play/Stop counts and stream identity across ordinary battles; Boss interruption and next-act waiting; direct phase music; native third-party Bosses; local character selection; config toggles; late callbacks; asynchronous act success/failure; cleanup; manifest validation; and bounded fallback on missing resources.

`ResourceCheck/verify.gd` is a separate Godot 4.5.1 check. Run with `ResourceCheck` as the project path, `verify.gd` as the script, and the exported PCK as the sole user argument after `--`. It loads the actual JSON, localization, and each playlist MP3 from the pack, duplicates the streams, verifies that disabling playlist looping preserves the original resource, and plays the end of each duplicate to verify `Finished`. Set `--log-file` to a writable path when sandboxed. Success prints `BGM_PCK_OK` and exits 0.

These checks cover policy, production patch wiring, and actual exported audio resources. They do not replace a live-game listening check of FMOD/ambience, multiplayer, or every third-party mod's lifecycle.

Shuffle checks cover multiple seeds, complete rounds without repeats, no immediate repetition across rounds, deduplication, and preserving the remaining shuffled tracks across Boss interruptions and act transitions. Lifecycle cases inject an identity shuffle through the test fixture only; shuffle-specific cases use seeded System.Random instances. Production uses independent, unseeded audio randomness and never consumes the gameplay RNG.
