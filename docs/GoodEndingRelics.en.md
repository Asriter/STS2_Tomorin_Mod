# Good Ending Ancient Relics

[简体中文](GoodEndingRelics.md) · [Stage endings](StageEnding.en.md)

The October 27, 2026 design update introduced separate Ancient versions of the instruments. Raana's and Soyo's summon cards each bring in their corresponding band member.

| Relic model | Effect | Summon card granted on pickup |
| --- | --- | --- |
| `GoodEndingAnonGuitar` | On pickup, remove the story protection and heal 50% of maximum HP. During your action phase, right-click once per personal turn to generate a random Collectible. | `ShiningLightAhead` (The Light Shining Ahead) |
| `GoodEndingTakiDrum` | Replay the fifth card played on each personal turn. Replays do not advance the count. | `AnswerAhead` (The Answer Ahead) |
| `GoodEndingRaanaGuitar` | Heal the owner whenever one of their cards Exhausts, including when Ethereal cards Exhaust. | `AsYouWish` (As You Wish) |
| `GoodEndingSoyoBass` | Gain Block for each actual play and Heart Wall every three plays. The count carries across turns. | `RainKeepsFalling` (The Rain Keeps Falling) |

All four Ancient relics reuse their regular counterparts' standard, large, and outline icons from `AnonGuitar`, `TakiDrum`, `RaanaGuitar`, and `SoyoBase`. The regular event relics keep their original effects. Soyo counts automatic plays and replays toward Block and Heart Wall. Taki counts the initial play of each card, including new cards played automatically.

## Story sequence

The exchange takes place only in the six-turn story sequence after the first HP bar in the future route. `TrueShadowTomorin` advances it through scripted actions. The first enemy story action removes Anon's Guitar and Taki's Drums from all players. The second removes Raana's Guitar. The third removes Soyo's Bass and clears the combat piles and player buffs. The ordinary Shadow Tomori fight, the first HP bar in the future route, and direct True Shadow Tomori fights with the story disabled skip the exchange.

After five enemy story actions (`StoryCompletedActionCount == 5`), the sixth player turn awards the Ancient instruments after the draw and turn-start effects resolve, before the player can play cards. The order is Anon → Taki → Raana → Soyo. After the players play the required summon cards, the sixth enemy story action restores combat copies of the permanent deck, adds and shuffles in the four support cards, and starts the main fight. The story uses its own completed-action count independently of the base game's `RoundNumber`.

Each relic is acquired through `RelicCmd.Obtain`. The local relic bar reveals the Ancient version with a 0.5-second gold sweep over a dark silhouette. The next relic waits for the corresponding summon card to enter the hand. All players resolve sequentially in the same shared turn hook. Missing regular relics are skipped, as are Ancient relics the player already owns. The current boss instance reuses the award task so extra turns and repeated hooks do not issue duplicate relics or cards.

### End-turn lock

Before awarding the Ancient relics, each living player gains the hidden neutral `GoodEndingCompanionTurnLockPower`. The player's original summon cards each occupy one progress slot. Playing the matching original clears that slot. Once all slots are cleared, the power removes itself and the player can end their turn. Replays, repeated plays of the same type, other players' plays, and the later support cards do not advance that player's progress. Already-owned Ancient relics are skipped when granting cards and assigning progress slots.

The end-turn button, hotkey, queued actions, and direct end-turn commands check the affected player's own power. The power raises hand capacity only as needed to ensure gifted cards reach the hand, then restores normal capacity when it ends. Progress is stored in the base game's power stack count and temporary capacity in a `SavedProperty`, so each player has independent state.

The real-game-assembly tests cover applying the lock before awarding relics, independent multiplayer progress, blocking and unlocking native end-turn entry points, excluding replays and support cards, awarding cards to full hands, restoring capacity, and skipping already-owned relics. The original build and publish logs are under `.tmp/companion-turn-lock-*.log`. The deployed pack, backup, and file-by-file verification are under `build/companion-turn-lock-release`. That deployment updated two power text files and preserved the pack's other 1,370 resources, including older voice clips absent from the source tree. [End-turn lock tests](../tests/TrueShadowStoryHarness/GoodEndingTurnLockTests.testcs)

### Award timing

Relic pickup and the 0.5-second sweep share a pause. The summon card is then added, and the sequence waits for the hand animation and another 0.5 seconds before awarding the next relic. After restoring combat copies of the permanent deck on the sixth enemy story action, add the four Ancient support cards to the draw pile one at a time in the same Anon → Taki → Raana → Soyo order. Each card triggers the matching owned relic's native `Flash()` and is followed by a 0.5-second pause. Shuffle after all four have been added. Godot main-thread timers keep those pauses independent of Fast Mode, Instant Mode, and time scaling. Tests and non-interactive simulations skip the waits.

## Summon cards

When a relic is acquired during active combat, `GoodEndingRelic.AfterObtained()` creates a new combat copy of its card in the owner's hand. Outside the story capacity lock, the base game sends it to the discard pile if the hand is full. This one-time gift is omitted from the relic description and leaves the permanent deck unchanged. The story uses the native command shown below.

```csharp
await RelicCmd.Obtain<GoodEndingAnonGuitar>(player);
```

All four are 0-cost Ancient Skills from `TokenCardPool` and cannot be upgraded. Playing one clears the matching Recollection from its owner and uses `CompanionCmd.Summon` to bring in a visual companion with a looping idle animation and a voice line.

Since October 27, 2026, the summon cards are removed after the full play resolves, including all replays. They override `GetResultLocationForCardPlay()` with `PileType.None`. Added Exhaust leaves that destination unchanged and does not trigger Exhaust effects. The relics generate temporary combat copies for this sequence.

| Card | Recollection cleared | Companion scene suffix | Voice file in `sound/sfx/mygo/` |
| --- | --- | --- | --- |
| The Light Shining Ahead | `TrueShadowDrawPower` (Recollection: Blank) | `anon` | `a-1.wav` |
| The Answer Ahead | `TrueShadowEnergyPower` (Recollection: Powerlessness) | `taki` | `taki-1.wav` |
| As You Wish | `TrueShadowDamagePower` (Recollection: Silence) | `raana` | `r-1.mp3` |
| The Rain Keeps Falling | `TrueShadowSevenCardsPower` (Recollection: Termination) | `soyo` | `s-1.wav` |

The scenes are at `STS2_Tomorin_Mod/scenes/companions/good_ending_{member}.tscn`. The root's position is relative to the player, and `TalkPos` anchors speech. Each member has a separate `good-ending:{member}` ID. Repeated summons reuse the node, and combat cleanup removes it. Companions are visual and do not add combat units. Tests and non-interactive simulations still clear the power and skip audiovisual effects.

Since November 7, 2026, the entrance voice line plays with a native speech bubble anchored at the companion's `TalkPos`. The text uses `STS2_TOMORIN_MOD-SHADOW_TOMORI_DIALOGUE_POWER.{member}_1` from the current locale's `powers` table with `anon`, `taki`, `raana`, or `soyo` as the member. Bubbles last at least 3 seconds or the length of the cached audio if it is longer, without blocking combat. The text appears even if audio is unavailable. The existing bubble preloading and companion cleanup handle these bubbles.

### Anon's Guitar input

The right-click action follows the structure of Temari's `ProtectiveHeadphonesClickPatch` and `ActivateHeadphonesAction`. Its original interaction notes are in the Temari project's `docs/TemariMechanics.md` (September 27, 2026).

`GoodEndingGuitarInputPatch` submits `ActivateGoodEndingGuitarAction(player, relicIndex, turnNumber)` on right-button press. Left-click opens relic details. Right-click is disabled during card or target selection, modal overlays, story playback, and other running actions. The base game's `ActionTypes` discovers `NetActivateGoodEndingGuitarAction` automatically. The network payload contains the relic index and turn. Action execution revalidates the player, relic, personal turn, and remaining uses, then uses combat RNG to select the reward.

### Verification

```powershell
dotnet test tests/TrueShadowStoryHarness/TrueShadowStoryHarness.csproj -p:Sts2DataDir="D:/SteamLibrary/steamapps/common/Slay the Spire 2/data_sts2_windows_x86_64"
dotnet publish --no-restore
pwsh -NoProfile -File tests/Companion.Godot.Tests.ps1
```

The original release artifacts and verification are under `build/good-ending-release`, with build and publish logs in `.tmp/good-ending-api`. A clean staging directory was used for the full export. The incremental deployment reused the previous pack to preserve resources missing from the source tree, including `tomori/t-15.wav`. Resource checks loaded the four companions and four voice files from the actual PCK. In-game mouse interaction, the placement of all four companions together, and real multiplayer play still needed manual verification in the original report.

## Separate support cards (October 27, 2026)

The four support cards are non-upgradable Ancient cards in `TokenCardPool` that other game logic can generate explicitly. Each uses the same display name, standard art, large art, and test art as its summon counterpart and removes the same Recollection. The relics continue to grant the summon versions.

| Class | Display name | Cost, effects, and destination |
| --- | --- | --- |
| `ShiningLightAheadSupport` | The Light Shining Ahead | 1-cost Skill. Draw 3 cards and gain 2 Energy. Goes to the discard pile and can be played again. |
| `AnswerAheadSupport` | The Answer Ahead | 0-cost Skill. Gain 10 Energy. Retain and Exhaust. |
| `AsYouWishSupport` | As You Wish | X-cost Attack. Roll `X + 2` times. Each roll can independently deal 24 damage to the selected enemy, heal 12 HP, grant 5 Strength, grant 5 Dexterity, grant 12 Heart Wall, or grant 20 Block. All outcomes have equal probability and can repeat. Goes to the discard pile. |
| `RainKeepsFallingSupport` | The Rain Keeps Falling | 0-cost Skill. Draw 5 cards. Apply 100 Constricted, 10 Weak, and 10 Vulnerable to the selected enemy. Exhaust. |

Constricted uses the base game's `ConstrictPower`. Strength, Dexterity, and Block follow its normal modifiers. The Raana card calls `ResolveEnergyXValue()` to resolve the Energy paid with X modifiers. Each replay rolls again. If the target dies, later damage rolls are skipped and the remaining non-damage effects still apply.

Each play calls `CompanionCmd.Find(player, originalCard.CompanionInstanceId)` to locate the matching companion, then calls `NCompanion.PlayAttackAnimation()`. The card effects also resolve if the companion is absent. The four existing Spine companions play `attack` once and queue a return to the looping `idle_loop` on the native track. The companion now retains its Sprite wrapper so `MegaSprite.Dispose()` cannot invalidate it between plays. Temporary state and track wrappers are still disposed after use.

```csharp
var card = combatState.CreateCard<ShiningLightAheadSupport>(player);
await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, player);
```

The original verification passed 53 real-game-assembly regressions covering all six random outcomes, X=0, repeated outcomes, target isolation, shared art, and Recollection removal. The real-resource Godot probe passed 89 checks for attack tracks, idle queueing, and repeated actions on the same nodes. Release, backup, and deployment evidence are under `build/good-ending-support`, with detailed logs in `.tmp/good-ending-api/support-*.log`. The original report left in-game card layout, mouse interaction, and multiplayer for manual testing. [Support card implementation](../Scripts/Cards/GoodEnding/GoodEndingSupportCards.cs)
