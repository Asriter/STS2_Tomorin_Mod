# Doloris passive regression tests

Run from the repository root (adjust the installed game path as needed):

```powershell
dotnet test tests/DolorisPassiveHarness/DolorisPassiveHarness.csproj '-p:Sts2DataDir=D:/SteamLibrary/steamapps/common/Slay the Spire 2/data_sts2_windows_x86_64' '-p:ModsPath=D:/Game/Slayer_Spire/STS2_Tomorin_Mod/tests/DolorisPassiveHarness/deploy/'
```

The deployment override keeps test builds inside the harness directory. Normal game deployment still uses `dotnet build` / `dotnet publish` at the repository root.

The tests use the installed game's ModelDb, player/combat state, CardPileCmd.Draw, Hook.ModifyDamage and CreatureCmd.Damage. Test-only Harmony patches suppress save-manager initialization and the full-hand thought bubble; draw eligibility, event dispatch and damage calculations run unchanged. No game renderer is started.

Coverage includes reduced/normal opening hands, opening bonuses and interleaved effect draws, multiplayer shared progress, enemy-turn resets, the 0% floor, generated cards, blocked draws, full hands, and Intangible damage caps.

Rule: each player's first five actual opening draws are exempt; opening draws beyond five and all successful effect draws count as extra. Every team-wide group of player-count extra draws removes 10 percentage points of damage reduction. Missing opening draws never consume later effect draws. The enemy turn resets both progress and display.
