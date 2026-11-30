# Android relic registration regression

This offline executable loads the already-built mod plus the real game, BaseLib, Harmony and Godot managed assemblies. It has no project reference to the mod, so building this harness does not build or deploy the mod.

From the repository root, run:

```powershell
dotnet build
powershell -NoProfile -ExecutionPolicy Bypass -File tests/AndroidRelicRegistration.Tests.ps1
```

The wrapper builds the harness and runs each scenario in a separate process so BaseLib registration sets, ModHelper frozen queues and ModelDb caches cannot leak between scenarios. The default input is `.godot/mono/temp/bin/Debug`; use `-ModBuildDirectory` to supply another directory containing the mod and dependencies.

Covered scenarios:

- `Windows`, `Linux`, `macOS`: invoke the actual production entry point twice and verify no change to BaseLib registrations, ModHelper queues or ModelDb model count.
- `android-queue`: simulate `OS.GetName() == "Android"`, register every current mod relic type exactly once, repeat registration and confirm the queue is unchanged and no model has been created.
- `original-order`: freeze the real EventRelicPool before constructing BurningStageDevice and require the original `too late` exception. This negative control shows that the regression can detect the logged failure.
- `late-registration`: invoke pre-registration after freezing the pool and verify it stops on the first failure, preserves the relic/pool names and original exception, and does not continue registering later types.
- `android-modeldb`: initialize vanilla models, call production pre-registration, freeze the real EventRelicPool getter without enumerating its lazy model sequence, then construct all mod models. Require that default constructor auto-registration does not change the frozen event queue. Check all 11 stage devices occur exactly once in EventRelicPool, resolve their real `Pool` and `DynamicEventDescription`, create a real `AncientEventModel.RelicOption` from a mutable copy of each, and generate three GiraffeAncient initial options for each of 120 seeds.
- `desktop-modeldb`: construct vanilla and mod models with the normal constructor registration. Both model database scenarios check that the four broken instruments start undiscovered, stay out of random rewards, and meet the native inspect screen's visibility conditions after the third-ending replacement records discovery in memory.

Only host boundaries are patched with Harmony: Godot platform/command-line/feature queries, ConsoleLogPrinter output, localization text/existence lookups, PowerModel icon loading, relic acquisition audio and SaveManager access. The harness retains the real production registration method, BaseLib constructor/registration deduplication, ModHelper queue/freeze behavior, ModelDb construction, relic pool getters, EnergyIconHelper, event option creation and GiraffeAncient option generation. Localization patches return localization keys; this verifies description construction, not translated text rendering.

The Android scenarios simulate platform detection and pool freeze ordering on the desktop runtime. Final device acceptance still requires a cold restart with the new DLL, loading the affected save, entering GiraffeAncient, choosing a relic and continuing to the next node. In-game checks cover UI rendering and resource loading.
