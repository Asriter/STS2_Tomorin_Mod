# Stage Endings

[简体中文](StageEnding.md)

When True Shadow Tomori's final HP segment is depleted in the main fight, she enters the finale. The fight prevents that death, uses Anon's infinite-HP display, switches her intent to a single hit with 999,999 base damage, and creates an Ancient **Utakotoba** in each living player's hand. The card costs 0, has Retain and Exhaust, uses the original Utakotoba art, and forcibly kills all enemies through the base game's kill command. During the finale the boss is immune to ordinary HP loss and Doom, and each player receives the card once. The game reserves space for the finisher even if the hand is full or its capacity has been reduced. Utakotoba can bypass True Shadow Tomori's hand lock and seven-card limit. If the seventh card triggers the finale, the player's turn stays open.

`TrueShadowFinaleTests` covers damage, Kill, and DoomKill entry points, giving the card to multiple players with full hands, preventing duplicate triggers, the actual 999,999-damage attack, and the forced kill of all enemies. `TrueShadowStoryTests` covers progression through all seven damage segments. [Finale tests](../tests/TrueShadowStoryHarness/TrueShadowFinaleTests.testcs)

After Stage's final boss rewards and the next-act preparation step, the custom `StageEnding` event replaces the Architect event. A run that ends in Glory without entering Stage uses the vanilla ending. The event selects the video based on the run's Stage final boss. It uses the same room history after reloading a save.

The ending scene automatically plays the full video once the room finishes fading in. It scales the video to fit the window at 16:9. Playback hides the top bar, relic bar, and party bar and pauses both the base game and mod background music. The scene holds the final frame, fades to black linearly over 0.5 seconds of real time, and calls `RunManager.WinRun()` through the base game's event synchronizer. That preserves the victory record, progression, and vanilla results screen. [Ending scene](../scenes/events/custom/sts2_tomorin_mod-stage_ending.tscn)

| Ending route | Video | Runtime |
| --- | --- | --- |
| Reunite the Band | [`stage_ending.ogv`](../STS2_Tomorin_Mod/videos/stage_ending.ogv) | 14.6 seconds |
| Face the Future | [`stage_ending.ogv`](../STS2_Tomorin_Mod/videos/stage_ending.ogv) | 14.6 seconds |
| All Kill, selected via “Massacre them all.” | [`stage_ending_all_kill.ogv`](../STS2_Tomorin_Mod/videos/stage_ending_all_kill.ogv) | 15.17 seconds |

The first two endings use the same source clip, `A+C_生图组件_本地合成_V1.mp4`. All Kill uses `Tomorin_第三结局_皆杀_V3.mp4`. Both exported videos are 1920×1080 at 30 fps, encoded as Ogg Theora with stereo Vorbis audio. Run `dotnet publish` after replacing a video to update the PCK. The scene stays a pure Godot asset and becomes `NStageEnding` at instantiation through BaseLib's `ISceneConversions` and `NodeFactory`.

`StageEndingVictoryRoomPatch` extends `AbstractRoom.IsVictoryRoom` to recognize the ending event. Exiting the scene cancels the fade callback and restores the HUD. If a video is missing, the event logs the error, fades to black, and proceeds to the results screen.

## Victory screen and Run History

The victory screen and Run History use the same ending text, keyed by the last Stage boss recorded in the victory. Each locale's `game_over_screen.json` uses `.title` for the heading and `.description` for the body. The English entries are translated from the Simplified Chinese entries. The victory screen displays the body above the vanilla statistics and Ascension unlock notice. Run History shows both fields. The character loops the idle animation on the Face the Future and All Kill victory screens. Run `dotnet publish` after changing the text. [Chinese source](../STS2_Tomorin_Mod/localization/zhs/game_over_screen.json) · [English localization](../STS2_Tomorin_Mod/localization/eng/game_over_screen.json)

| Key | Fate's Guidance option | Victory title |
| --- | --- | --- |
| `NORMAL` | Reunite the band. | Reprise |
| `FUTURE` | Face the future. | Toward the Future, Still Lost |
| `ALL_KILL` | Massacre them all. | Eternal Star |

## Verification

[`StageEnding.Godot.Tests.ps1`](../tests/StageEnding.Godot.Tests.ps1) tests video decoding, the held frame, fade timing, one-time completion, cancellation on exit, and victory-room recognition. Set `-PackPath <published PCK>` to mount the exported pack in an isolated project without copying the source scene or videos.

[`StageEndingLifecycleTests`](../tests/StageHarness/StageEndingLifecycleTests.testcs) verifies that exiting Stage opens the canonical ending event, that ending in Glory keeps the base game's flow, and that the video completion option calls the base game's `WinRun()` for the local player only. The music regression also checks that the custom victory room leaves the character playlist stopped.
