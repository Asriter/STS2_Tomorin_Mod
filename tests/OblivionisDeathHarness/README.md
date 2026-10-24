# Oblivionis death regression

Run from the repository root in PowerShell:

```powershell
$oblivionisGameData = dotnet msbuild STS2_Tomorin_Mod.csproj -nologo -getProperty:Sts2DataDir
dotnet test tests/OblivionisDeathHarness/OblivionisDeathHarness.csproj "-p:Sts2DataDir=$oblivionisGameData"
```

Uses the installed game assembly and the actual mod classes. The project reference
also runs the mod's normal build/deployment target.

Coverage:

- Native `CreatureCmd.Kill` and `DoomPower.DoomKill`: first death retains the boss,
  blocks combat completion and schedules the existing revival move.
- Duplicate death callbacks cannot start a second transition. Replaying the
  revival move cannot add another 500 maximum HP.
- Player turn start while waiting for revival does not reapply C-position powers.
- Revival heals to the increased maximum HP and removes the first-phase powers.
- The second native kill removes the boss and releases combat completion.
- Prevented death leaves the transition available.
- Hidden-transition state is exclusive and protects combat until replacement
  completion. This test checks the state contract, not the full hidden-boss spawn.

The headless fixture seeds one prior sub-boss kill and installs the game's real
combat turn state through reflection, avoiding the Godot-dependent logging in
`SetUpCombat`. It does not replace the death, hook or healing implementations.
Godot visuals and the full hidden-boss entrance still require an in-game check.
