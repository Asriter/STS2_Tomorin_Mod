# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Build Commands

```bash
# Deploy DLL + manifest to game mods folder (use this for development)
dotnet build

# Full publish: deploys DLL + exports Godot .pck file (required for new assets/scenes)
dotnet publish
```

> **Important:** `dotnet build` copies the DLL and manifest but not the `.pck`. Run `dotnet publish` when you add or modify Godot resources (images, scenes, animations, materials).

## Project Overview

A Slay the Spire 2 mod adding a new playable character **Tomorin** with a unique "Compose" mechanic. Built with .NET 9 / Godot 4.5.1, using HarmonyLib for game patching and the **BaseLib** framework (`Alchyr.Sts2.BaseLib`) for modding utilities.

**Mod ID:** `STS2_Tomorin_Mod` | **Namespace:** `STS2_Tomorin_Mod`

## Architecture

### Directory Layout

```
Scripts/
├── Cards/               — Card implementations + Base/BaseCardModel.cs
├── CardPools/           — TomorinCardPool (registers all cards)
├── Characters/          — Tomorin character model
├── Commands/            — ComposeCmd (compose mechanic logic)
├── Localization/DynamicVars/ — ComposeVar, InspirationVar
├── Relics/              — NormalPencil (starter relic)
├── RelicPools/          — TomorinRelicPool
└── PotionPools/         — TomorinPotionPool (empty placeholder)
STS2_Tomorin_Mod/        — Godot resource directory (images, scenes, localization)
├── Scripts/
│   ├── Base/            — CustomCardModel, PoolAttribute, CustomContentDictionary
│   ├── Patch/           — Harmony patches for game integration
│   └── View/            — Custom Godot node classes (GlobalClass)
├── localization/{eng,zhs}/ — JSON localization files
└── images/, scenes/, animations/, materials/
MainFile.cs              — Mod entry point ([ModInitializer])
Extensions/StringExtensions.cs — CardImagePath() / BigCardImagePath() helpers
```

### Core Mechanic: Compose

The **Compose** mechanic consumes cards of specific types from the player's hand to generate token cards.

Flow: `Mayoiuta.OnPlay()` → `ComposeCmd.Compose<MayoiutaToken>()` → exhausts 2 Attack cards → adds/upgrades `MayoiutaToken` in hand → triggers `AfterCompose()` hooks on relics.

- **ComposeCmd** (`Scripts/Commands/ComposeCmd.cs`): Static utilities `CanUseCompose()` and `Compose<T>()`.
- **ComposeVar** (`Scripts/Localization/DynamicVars/ComposeVar.cs`): `DynamicVar` holding `Dictionary<CardType, int>` for localization display.
- **CustomHookInterface** (`Scripts/Cards/Base/CustomHookInterface.cs`): Defines `AfterCompose()` — implement on relics/cards to react to compose.

### Adding a New Card

1. Create `Scripts/Cards/MyCard.cs` extending `BaseCardModel`:
   ```csharp
   [Pool(typeof(TomorinCardPool))]
   public class MyCard() : BaseCardModel(
       canonicalEnergyCost: 1,
       type: CardType.Attack,
       rarity: CardRarity.Common,
       targetType: TargetType.AnyEnemy)
   {
       protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(6m, ValueProp.Move)];
       protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play) { ... }
       protected override void OnUpgrade() { ... }
   }
   ```
2. Add the card class to `TomorinCardPool` in `Scripts/CardPools/TomorinCardPool.cs`.
3. Add localization entries in `STS2_Tomorin_Mod/localization/eng/cards.json` (and `zhs/cards.json`).
4. Add card image at `STS2_Tomorin_Mod/images/card_portraits/{slug}.png` and `big/{slug}.png`.

### Localization

Key format: `STS2_TOMORIN_MOD-{SLUG}.{field}` where `SLUG` is the class name uppercased with underscores.

Examples: `STS2_TOMORIN_MOD-STRIKE_TOMORIN.title`, `STS2_TOMORIN_MOD-NORMAL_PENCIL.flavor`

Supported languages: `eng`, `zhs` (Simplified Chinese).

### Harmony Patches

Patches live in `STS2_Tomorin_Mod/Scripts/Patch/` and integrate the mod with game internals:
- `ModelDbAllCharactersPatch` — registers Tomorin in the character list
- `CharacterModelCreateVisualsPatch` — injects `CustomNCreatureVisuals` for Tomorin
- `NEnergyCounterCreatePatch` — injects `CustomNEnergyCounter` for Tomorin
- `FixedFirstEventPatch` — replaces the first Act 2 event with `FeedTheCat`

### Events

#### FeedTheCat

Fixed Act 2 first event. It is implemented as a non-shared `CustomEventModel` so the second layer can use normal per-player `EventOption` choices.

**Files:**
- `Scripts/Events/FeedTheCat.cs` — event pages and reward/penalty options
- `Scripts/Events/FeedTheCatVoteCoordinator.cs` — first-layer vote aggregation and final branch synchronization
- `Scripts/Patch/FixedFirstEventPatch.cs` — forces `ModelDb.Event<FeedTheCat>()` as the first event in Act 2
- `Scripts/Relics/MatchaParfait.cs` — reward-route marker relic
- `Scripts/Relics/EmptyParfait.cs` — penalty-route marker relic
- `STS2_Tomorin_Mod/localization/{eng,zhs}/events.json` — event text

**Flow:** each player independently chooses a first-layer vote. The host waits until all `FeedTheCat` event instances have voted, applies majority rule, breaks ties once with the event RNG, and broadcasts the final branch through `PlayerChoiceSynchronizer` using `PlayerChoiceResult.FromIndex`. Route marker relics are only granted after the final synchronized branch is received.

**Reward branch:** obtain `MatchaParfait`, then independently choose one of: heal 20% max HP, remove a card, or upgrade a card. Remove/upgrade options are locked when no valid deck card exists.

**Penalty branch:** obtain `EmptyParfait`, then independently choose one of: lose 200 gold or gain native `MegaCrit.Sts2.Core.Models.Cards.Debt`. The gold option is locked below 200 gold.

`FeedTheCat.IsAllowed` intentionally returns true only during the fixed-event authorization window in `FixedFirstEventPatch`, preventing the BaseLib custom event registration from putting the event into the random shared event pool.

### Godot Custom Nodes

Custom visual nodes in `STS2_Tomorin_Mod/Scripts/View/` are marked `[GlobalClass]` (Godot C# requirement) and extend game base types: `NCreatureVisuals`, `NEnergyCounter`, `NCardTrail`, `NMerchantCharacter`, `NRestSiteCharacter`, `NSelectionReticle`.

These are referenced from Godot scene files (`.tscn`) in `STS2_Tomorin_Mod/scenes/`.

### Pool Registration

`CustomContentDictionary` (`STS2_Tomorin_Mod/Scripts/Base/`) uses a Harmony postfix on `ModelDb.InitIds` to automatically register all types annotated with `[Pool(typeof(SomePool))]` into their respective pools.

## Key Dependencies

- **Alchyr.Sts2.BaseLib** — base classes for cards, relics, potions, characters, pools
- **HarmonyLib** — runtime code patching
- **BepInEx.AssemblyPublicizer.MSBuild** — allows accessing private game members
- Game assemblies referenced from the StS2 installation directory (`Sts2DataDir`)

## Enemies

### Raana (要乐奈)

Boss enemy body only; Encounter and Act Boss registration are intentionally not handled here.

**Files:**
- `Scripts/Enemy/Raana.cs` - enemy body, route detection, move state machine, S3 cleanse, S4 interest branch switching
- `Scripts/Powers/EnemyPowers/RaanaPowers/RaanaInterestPower.cs` - visible shared interest counter
- `Scripts/Powers/EnemyPowers/RaanaPowers/RaanaUnwellPower.cs` - visible debuff, Raana outgoing damage multiplier 0.75
- `Scripts/Powers/EnemyPowers/RaanaPowers/RaanaRisingMoodPower.cs` - visible buff, enemy-turn-end +1 Strength
- `Scripts/Cards/Collections/LeftoverBuffet.cs` - reused S3 status card
- `Scripts/Relics/EmptyParfait.cs` / `Scripts/Relics/MatchaParfait.cs` - FeedTheCat route marker relics
- `STS2_Tomorin_Mod/localization/{eng,zhs}/monsters.json`
- `STS2_Tomorin_Mod/localization/{eng,zhs}/powers.json`

`Raana.CustomVisualPath` currently reuses `soyo_boss.tscn` as a placeholder because this body-only task does not add Godot visual resources. Replace it with a Raana-specific enemy scene when the encounter/visual resource work is implemented.

**Entry route priority:** if any player has `EmptyParfait`, Raana enters empowered state and gains `RaanaRisingMoodPower`. Otherwise if any player has `MatchaParfait`, Raana enters weakened state, gains 18 Block, and starts with one-time Sleep. With neither relic, Raana defaults to empowered state. `EmptyParfait` has priority over `MatchaParfait`.

**Move loop:** empowered route starts `S1 -> S2 -> S3 -> dynamic S4 -> S1`. Weakened route starts `Sleep -> S1 -> S2 -> S3 -> dynamic S4 -> S1`. Sleep sets a pending flag; before the next S1 attack Raana receives 4 stacks of `RaanaUnwellPower`.

**Interest counter:** `RaanaInterestPower` stores interest in `Amount`, displays `DisplayAmount => Amount`, clamps at 0, and refreshes S4 preview when interest changes. Playing player-side cards adds interest: default +1, `CardRarity.Uncommon` +2, `CardRarity.Rare` +5. Exhausting player-side cards adds +1, except `LeftoverBuffet` changes interest by -2. Thresholds scale by player count: low `< 18 * players`, mid `18 * players <= interest < 30 * players`, high `>= 30 * players`.

**S3 cleanse/parfait:** S3 removes Raana debuffs by runtime type, skips `RaanaUnwellPower`, heals 8 HP per removed debuff type, and adds 2 `LeftoverBuffet` cards to each living player's hand. It then sets S4 follow-up from the current interest counter.

**S4 branches:** S4 is split into three independent `MoveState`s. Low interest deals 28/32 and gives all living players 2 Weak. Mid interest deals 28/32 and gives all living players 2 Vulnerable. High interest deals 10/11 x3 and gives Raana 1 Strength. Each S4 clears interest after resolving and returns to S1; clearing interest during S4 must not force the preview back to low S4.

### Soyo (Nagasaki Soyo)

Boss enemy body only; Encounter and Act patch registration are intentionally not handled here.

**Files:**
- `Scripts/Enemy/Soyo.cs` - enemy body and mask/true phase move state machine
- `Scripts/Powers/EnemyPowers/SoyoPowers/SoyoEstrangementPower.cs` - Mask Cracks counter, clamped at 0
- `Scripts/Powers/EnemyPowers/SoyoPowers/SoyoMaskedDamageReductionPower.cs` - False Mask damage reduction window
- `Scripts/Powers/EnemyPowers/SoyoPowers/SoyoPhaseControllerPower.cs` - side-turn phase timing and easter egg triggers
- `Scripts/Powers/EnemyPowers/SoyoPowers/SoyoTaskPower.cs` - shared random task powers
- `STS2_Tomorin_Mod/localization/{eng,zhs}/powers.json` - Soyo power/task localization

**Phase switching:** The threshold is 6, and Soyo enters true phase when Mask Cracks are greater than 6. Counter changes during mask phase can immediately push Soyo into true phase. True phase only falls back to mask at player-turn start when the counter is 6 or lower. If Soyo starts the player turn in true phase and falls back to mask, she does not auto-gain 1 Mask Crack that same turn.

**Mask phase:** cycles block+Weak, multi-attack, heal+Strength. When Soyo starts a player turn already in mask phase, Mask Cracks increase by 1; if that raises the counter above 6, she immediately enters true phase. At enemy-turn start, if Soyo is masked, she gains 1 stack of `SoyoMaskedDamageReductionPower`.

**False Mask:** `SoyoMaskedDamageReductionPower` reduces Soyo's HP loss by 75% while it has stacks. It loses 1 stack at player-turn end and is removed when Soyo enters true phase. Returning to mask phase at player-turn start does not immediately restore the damage reduction; it returns at enemy-turn start if Soyo is still masked.

**True phase:** cycles heavy attack + Wounds and multi-attack based on Mask Cracks. Each true-phase move reduces Mask Cracks by 2; when Mask Cracks are 6 or lower at the next player-turn start, Soyo returns to mask phase.

**Tasks:** all players share one task. Requirements scale by player count: 3 attacks, 3 skills, 4 played cards, or 4 total hand cards at turn end per player. Success applies the original reward and adds 2 Mask Cracks. Failure applies only the original penalty and does not increase Mask Cracks. `SoyoTaskPower.CompleteCurrentTask` settles the current task as success once.

**Easter eggs:** each easter egg is once per Soyo combat, not once per player. `PrideManSaki` plays the original voice line, stuns Soyo with `CreatureCmd.Stun`, sets Mask Cracks to 7, and immediately enters true phase. `DoEverything` plays the original voice line, gives Soyo 2 Weak and 2 Vulnerable, and completes the current task if one exists. `UtakotobaToken` plays the original voice line, preserves its original buff effect, clears Mask Cracks, and removes `SoyoMaskedDamageReductionPower` without forcing true phase.

### CrychicPhatom (Crychic亡灵)

Boss enemy with a unique **CrychicRemember** buff + revive mechanic.

**Files:**
- `Scripts/Enemy/CrychicPhatom.cs` — enemy body
- `Scripts/Powers/EnemyPowers/CrychicRememberPower.cs` — 7-stage state machine buff
- `Scripts/Afflictions/CrychicEnergyCurse.cs` — affliction: -1 energy on play
- `Scripts/Afflictions/CrychicExhaustCurse.cs` — affliction: Exhaust + Ethereal
- `Scripts/Afflictions/CrychicDiscardCurse.cs` — affliction: player chooses 2 cards to discard on play
- `Scripts/Afflictions/CrychicDrawLessCurse.cs` — affliction: draw 1 less next turn
- `Scripts/Afflictions/CrychicSelfDamageCurse.cs` — affliction: take 6 damage on play
- `Scripts/Afflictions/CrychicDamageReduceCurse.cs` — affliction: damage taken halved (marker for stage 3)
- `STS2_Tomorin_Mod/localization/{eng,zhs}/powers.json` — CrychicRememberPower localization

**Phase 1** (500-550 HP): Cycles 3 moves — heavy single hit (25) → multi-hit (10×3) → heal (50) + block (30)

**Phase 2** (after revive): Opens with 99 Vulnerable on both sides (once), then cycles — heavy hit (35) → multi-hit (3×10) → attack (20) + block (55)

**Revive:** On first HP bar death, collects total CrychicRemember stacks from all players. New HP = 300 + totalStacks × 20 × playerCount. Recycles discard + exhausted non-status cards back to draw pile, assigning 5 afflictions in round-robin order.

### CrychicRememberPower

7-stage state machine buff applied to all players at combat start (1 stack).

| Stage (`Amount%7`) | Effect | Hook |
|---|---|---|
| 1 | Take 10 unblockable damage at turn end | `BeforeTurnEnd` |
| 2 | Cards entering hand gain Exhaust | `AfterCardDrawn` |
| 3 | Damage taken halved (via affliction); auto +1 at turn start | `ModifyHpLostBeforeOstyLate` + `BeforeHandDraw` |
| 4 | Cards cost +1 energy to play | `BeforeCardPlayed` |
| 5 | All enemies gain +1 Str +5 Dex at turn end | `BeforeTurnEnd` |
| 6 | Damage dealt +50%; auto +1 at turn start | `ModifyDamageMultiplicative` + `BeforeHandDraw` |
| 0 | Force end player turn → +1 → enemy turn | `BeforeHandDraw` + `AfterPlayerTurnStart` fallback |

Stages 3 and 6 auto-advance at turn start via `BeforeHandDraw`. Stage 0 forces end turn then advances. Stages 1/2/4/5 do not auto-advance (external logic handles it).

### OblivionisBoss (Oblivionis + 4子Boss)

Complex boss encounter with **Center Position (C位)** mechanic, multi-phase transitions, and a hidden boss.

**Files:**
- `Scripts/Enemy/Oblivionis.cs` — Boss (600HP), Phase1/Phase2 state machine
- `Scripts/Enemy/FullPowerOblivionis.cs` — Hidden boss (1000HP)
- `Scripts/Enemy/Doloris.cs` — Sub-boss (200HP), default C位
- `Scripts/Enemy/Mortis.cs` — Sub-boss (200HP)
- `Scripts/Enemy/Timoris.cs` — Sub-boss (200HP)
- `Scripts/Enemy/Amoris.cs` — Sub-boss (200HP)
- `Scripts/Encounters/OblivionisBoss.cs` — Encounter registration
- `Scripts/Powers/EnemyPowers/OblivionisPowers/CenterPositionManagerPower.cs` — C位 manager (core)
- `Scripts/Powers/EnemyPowers/OblivionisPowers/OblivionisHiddenRevivalPower.cs` — Hidden boss revival (DoorRevivalPower pattern)
- `Scripts/Powers/EnemyPowers/OblivionisPowers/OblivionisPhase2Power.cs` — Phase 2: exhaust random hand card per turn
- `Scripts/Powers/EnemyPowers/OblivionisPowers/OblivionisHiddenInheritPower.cs` — Hidden: inherit sub-boss passive each turn
- `Scripts/Powers/EnemyPowers/OblivionisPowers/OblivionisHiddenBlockPower.cs` — Hidden: consecutive same-type block
- `Scripts/Powers/EnemyPowers/OblivionisPowers/MortisPassivePower.cs` — Mortis: Attack×0.5, non-Attack×2
- `Scripts/Powers/EnemyPowers/OblivionisPowers/TimorisPassivePower.cs` — Timoris: hit cap 3×playerCount per turn
- `Scripts/Powers/EnemyPowers/OblivionisPowers/AmorisPassivePower.cs` — Amoris: max 15 damage per hit
- `Scripts/Powers/EnemyPowers/OblivionisPowers/DolorisPassivePower.cs` — Doloris: draw-based damage reduction
- `Scripts/Powers/MortisKillBuffPower.cs` — +5 Thorns, +10 block/turn
- `Scripts/Powers/TimorisKillBuffPower.cs` — First Attack +50% damage
- `Scripts/Powers/AmorisKillBuffPower.cs` — 3rd Attack +1 energy
- `Scripts/Powers/DolorisKillBuffPower.cs` — +1 draw
- `Scripts/Cards/EnemyCards/PositionZero.cs` — Status card, select C位
- `Scripts/Cards/EnemyCards/PressureCurse.cs` — Curse card, 2-cost Inspiration, BloodLoss 2

**C位 Mechanic:** Non-C enemies gain Intangible. Players switch C位 by playing PositionZero (detected via `AfterCardPlayed`). Sub-bosses use self-looping CState/NonCState MoveStates switched by `SetMoveImmediate`. C位 death auto-switches in order: Doloris→Mortis→Timoris→Amoris→Oblivionis.

- Oblivionis phase 1 uses its existing non-C behavior while outside C position. When it is C position, its move loop depends on the number of defeated sub-boss allies and restarts at the first move whenever that count changes.

**Phase Transitions (in CenterPositionManagerPower.AfterDeath):**
- Boss death + 0 sub-bosses killed → Hidden Boss (OblivionisHiddenRevivalPower creates FullPowerOblivionis, sub-bosses escape)
- Boss death + 1-3 sub-bosses killed → living sub-bosses escape immediately, then Phase 2 (HP = current max + 500)
- Current implementation does not auto-transition when all 4 sub-bosses are killed. If Oblivionis later dies after all 4 max-HP reductions, phase 2 performs the same living sub-boss escape step and revives from current max HP + 500.

**Revive Edge Case:** If Oblivionis dies during its own enemy-turn move, such as from player Thorns gained after killing Mortis, `WaitRelive` must perform once before transitioning to phase-2 attacks. `OblivionisHiddenRevivalPower` should only keep half-dead state for the hidden-boss path; normal phase-2 revival is owned by `CenterPositionManagerPower`.

**Sub-Boss Kill Effects:** Each kill reduces Oblivionis max HP by 150 and grants all players a permanent buff power.

## Afflictions

Custom afflictions extend `BaseAfflictionModel` (`Scripts/Afflictions/Base/BaseAfflictionModel.cs`) which extends the game's `AfflictionModel` (from `MegaCrit.Sts2.Core.Models.Afflictions`).

### Creating an Affliction

```csharp
using STS2_Tomorin_Mod.Afflictions.Base;

public class MyAffliction : BaseAfflictionModel
{
    // Called when affliction is applied to a card
    public override void AfterApplied() { /* sync setup */ }
    // Called before affliction is removed
    public override void BeforeRemoved() { /* sync cleanup */ }
    // Called when the afflicted card is played
    public override async Task OnPlay(PlayerChoiceContext ctx, Creature? target) { /* effect */ }
    // Standard combat hooks also available (ShouldReceiveCombatHooks => true)
}
```

### Applying Afflictions

Use non-generic overload to avoid pool registration:
```csharp
await CardCmd.Afflict(new MyAffliction(), card, 1);
// or batch:
await CardCmd.AfflictAndPreview<Bound>(cards, amount, CardPreviewStyle.None); // requires pool
```

### Removing Afflictions
```csharp
CardCmd.ClearAffliction(card); // if card.Affliction is MyAffliction
```

### Key AfflictionModel Hooks
- `AfterApplied()` — sync, after affliction successfully applied
- `BeforeRemoved()` — sync, before affliction cleared
- `OnPlay(PlayerChoiceContext, Creature?)` — async, when afflicted card is played
- `CanAfflict(CardModel)` — virtual, filter which cards can receive this affliction
- Standard combat hooks via `ShouldReceiveCombatHooks => true`: `AfterCardPlayed`, `BeforeCardPlayed`, `AfterCardDrawn`, etc.

## Path Configuration

The `.csproj` auto-detects platform and sets `SteamLibraryPath`, `Sts2Path`, and `ModsPath`. If the build fails with path errors, check that StS2 is installed at the expected Steam library location or adjust the path variables in the `.csproj`.

## GiraffeAncient（舞台的长颈鹿）

`GiraffeAncient` 是仅属于 `Stage`、面向至少包含一名 Tomorin 的队伍的先古之民事件。它从高、中、低三个风险档位各提供一个有效的舞台装置遗物选项；事件选项通过遗物取得直接结算，不使用二次确认。

**文件：**

- `Scripts/Events/GiraffeAncient.cs`：事件可用性、三档选项池、有效候选过滤与直接遗物结算。
- `Scripts/Relics/Giraffe/GiraffeStageDeviceRelic.cs`：所有舞台装置共用的事件遗物基类。
- `Scripts/Relics/Giraffe/*.cs`：各档舞台装置的取得效果及作词、消耗、奖励、回合等 combat hook。
- `Scripts/Cards/StageTomato.cs`、`Scripts/Cards/StolenShine.cs`：事件产生的状态牌与诅咒牌，均禁止进入战斗随机生成池。
- `Scripts/Cards/Base/ComposeResult.cs`：作词回调结果，额外区分歌词牌是新生成还是复用已有实例，供燃烧装置正确追加重放。
- `STS2_Tomorin_Mod/localization/{eng,zhs}/ancients.json`：事件标题、称谓和对话键。
- `STS2_Tomorin_Mod/localization/{eng,zhs}/events.json`：各选项的 `xx 的 Revue` 覆盖标题。
- `STS2_Tomorin_Mod/localization/{eng,zhs}/relics.json`：舞台装置的标题、描述和风味键。
- `tests/GiraffeAncient.Tests.ps1`：不锁定数值的静态结构、分类、接口和本地化 JSON 检查。

三个展示位分别独立随机；高档候选为空时依次降至中档、低档，中档为空时降至低档，因此跨展示位允许出现相同选项。低档始终保留可增加药水栏位的幕间装置，药水本身没有合法候选时只跳过药水发放。

事件场景、地图图标、遗物图标与舞台番茄卡图位于 `STS2_Tomorin_Mod/images/` 和 `STS2_Tomorin_Mod/scenes/Ancients/`；修改这些 Godot 资源后须运行 `dotnet publish` 更新 `.pck`。

## Stage（舞台）条件式第四层

`Stage` 是注册在 Glory 后方的隐藏候选最终层。新 Run 仅在非 Daily 且玩家列表至少包含一名 Tomorin 时注册候选；旧存档不会补注册或重排章节。Glory 奖励完成后的最终资格还要求：候选 Stage 唯一且紧邻 Glory、本 Run 已真实击败 FPO，并由同一名玩家完整持有 `AnonGuitar`、`RaanaGuitar`、`SoyoBase` 与 `TakiDrum`。

固定路线由 `StageRouteDefinition` 作为唯一语义来源：`GiraffeAncient → StageSupplyEvent → BandMemberEncounter → Shop → FateGuidance → RestSite → 当前 Act.BossEncounter`。`StageActMap` 只创建这条可见单路线；`StageRoomResolver` 绕过随机内容池，向 `EventRoom` 提供 canonical 事件模型、向 `CombatRoom` 提供 mutable 遭遇模型，Shop 与 RestSite 保持原版房间行为。

`FateGuidance` 是 Stage 第二事件位置的原生共享事件。当前版本只开放 `ChooseCrychic`；`ChooseOblivionis` 与 `ChooseTaki` 使用 BaseLib `LockedOption` 创建游戏原生锁定选项，同时保留未来解锁所需的处理器和独立结果页。`BossMapRouteService` 使用 `ModelId` 对第一、第二 Boss 去重，只允许写第一 Boss；`BossMapVisualSynchronizer` 将 Act 权威状态投影到已创建的第一、第二 Boss 地图节点，并支持 PNG/Spine 双向切换。UI 刷新失败只记录错误，不回滚 Boss 状态或中断共享事件。

核心文件：

- `Scripts/Acts/Stage.cs`：章节模型与集中式 Glory 临时资源代理；每项复用均保留可搜索的 Stage 资源 TODO。
- `Scripts/Stage/StageRouteDefinition.cs`、`StageActMap.cs`、`StageRoomResolver.cs`：确定性地图、FateGuidance 固定房间和权威 Boss 房间解析。
- `Scripts/Events/FateGuidance.cs`：原生共享事件、当前选项锁定策略和三个 Boss 结果页。
- `Scripts/Services/BossMapRouteService.cs`、`BossMapVisualSynchronizer.cs`：第一 Boss 状态修改与地图 Boss 视觉投影。
- `Scripts/Stage/StageRegistrationPolicy.cs`、`StageEligibility.cs`：新 Run 注册和 Glory 后最终资格。
- `Scripts/Stage/StageRunProgressModifier.cs`：通过 `[SavedProperty]` 保存 FPO 历史进度及当前 Boss 奖励状态；战斗身份由 Encounter ID、章节索引和地图坐标组成。
- `Scripts/Patch/StageRunRegistrationPatch.cs`、`StageFpoProgressPatch.cs`、`StageBossRewardLifecyclePatch.cs`、`StageActTransitionPatch.cs`：注册、真实死亡、原版奖励资格、防重与 Architect 终局接入。
- `STS2_Tomorin_Mod/localization/{eng,zhs}/acts.json`：`Stage`／“舞台”章节标题。

FPO 进度只接受 `wasRemovalPrevented == false` 的真实死亡。当前 Boss 战合格时仍完整使用原版 `RewardsSet` 管线，不手工创建奖励；不合格时使用原版空终端奖励集。多人全部准备后由 `RunManager.EnterNextAct` 接入点统一决定进入 Stage，或执行与原版末章相同的淡出、清屏、Architect 事件与淡入流程。

验证包括 `local-tests/Stage.Tests/` 中不纳入 Git 的纯策略 xUnit 测试，以及 `tests/Stage.Tests.ps1`、更新后的 `tests/GiraffeAncient.Tests.ps1` 静态检查。游戏内多人、奖励界面重入和存档窗口仍需随当前部署版本进行集成验收。

## Card List Intent（敌人卡牌列表意图）

需要以卡牌列表预告并执行行动的敌人继承 `BaseCardIntentMonsterModel`，通过 `RegisterCardIntentState(CardIntentMoveState.Create(...))` 注册状态。牌组、当前牌、保留牌、弃牌和消耗牌统一由战斗级 `EnemyCardCombatState` 持有；`CardIntentMoveState` 只负责原版 MoveState 生命周期和策略服务编排。行动准备以 `PreparedEnemyCardUnitPlan` 和七种显式步骤冻结每次成功重放的完整 DFS 结构；素材、灵感、收藏品、即时抽牌、回收、作词、生成序号及即时子牌附加重放都在准备事务中确定。执行、实时投影和重连共同消费该结构，玩家 Power 变化只刷新本地派生显示。

核心文件：

- `Scripts/Enemy/CardIntents/`：稳定定义／实例身份、五牌区权威状态、候选事务规划、递归冻结计划、共享收藏品效果解析、深度优先执行引擎、纯实时投影及 schema v2 重连 DTO。
- `Scripts/Enemy/CardIntents/Presentation/`：按公开实例键归属 Attack／Defend／Buff／Debuff／Unknown 的不可变逐牌展示模型与纯构建器。
- `Scripts/Enemy/CardIntents/Intents/`：固定复合 `CardListIntent`，向原版视图暴露公开卡列和只读实时投影；不再使用聚合攻击 Intent。
- `Scripts/Enemy/CardIntents/View/`：固定右锚、动态左扩的逐牌槽位，唯一共享输入穿透 Hover `NCard`，以及空值保持原版描述的 `EnemyCardDescriptionPresenter`。
- `Scripts/Patch/CardIntent*.cs`、`NIntentCardListPatch.cs`：整体玩家回合准备、即时换招与原版 Intent 视图接入。
- `Scripts/Enemy/CardIntents/Test/`、`Scripts/Encounters/CardIntentTestEncounter.cs`：不进入正常遭遇池的显式测试内容；入口为 `CardIntentTestEncounter.ExplicitEncounterId`。
- `Scripts/Powers/EnemyPowers/CardIntent*.cs`、`EnemyCollectionInventoryPower.cs`：敌人能力钩子与收藏品队列只读展示。
- `tests/CardIntent.Tests.ps1` 与 `tests/CardIntentHarness/`：静态契约和领域行为测试，断言只使用定义、规则、关系、集合、顺序和状态不变量。

`CaptureReconnectState(...)`／`TryApplyReconnectState(...)` 使用 schema v2 `EnemyCardRuntimeSyncState` 捕获牌区、收藏品、`ReplayCount`、递归 Unit／Step DTO 和安全 `StepPath` 游标。恢复先在临时状态中完成版本、定义、身份、区域、引用、连续生成序号、递归预算和游标边界校验，全部通过后再原子替换；旧格式没有迁移分支。UI 以 `EnemyCardIntentPresentationBuilder` 保留公开卡列顺序，攻击节点交给原版 Intent 针对本地玩家实时计算，owner／本地玩家 Power 事件只合并刷新显示，不修改冻结行动。该层提供主机权威同步 API 和断线恢复逻辑，但当前没有接入实际网络传输补丁，单机视觉、多人伤害差异和交互式重连仍需实机验收。修改 Power 本地化或 Godot 资源后必须运行 `dotnet publish` 更新 `.pck`。

本轮逐牌 Intent 修订的自动化基线为 `tests/CardIntent.Tests.ps1` 通过、`CardIntentHarness` 54/54 通过及 `dotnet build` 0 错误；测试不固定平衡配置数值。本次没有修改 Godot 资源，因此未重新导出 `.pck`。

## 回合对话 Power

具体剧情能力继承 `Scripts/Powers/Dialogue/BaseTurnDialoguePower.cs`，通过 `DialogueScript` 提供不可变 `DialogueTurnBlock`，调用方正常 `await DialoguePowerCmd.ApplyOnce<T>(...)`。初始队列在 `AfterApplied` 内播放；后续按获得后的独立 Side 切换计数调度，不使用全局 RoundNumber，同阵营额外回合不重播。

每个 Power 只持有自己的进度、`TurnDialoguePlayback` 和 `TurnDialogueOverlay`。台词按配置时长 await，由表现帧、当前次点击或取消完成；不等待声音或动作自然结束。中间段只隐藏遮罩，全部块完成后原生 Remove。调用方负责本战斗仅施加一次；已持有同类时 ApplyOnce 跳过，但没有移除后的历史防重账本。

演出复用原生气泡、`CustomAudioController.PlaySfx` 和原生动画触发；不创建独立语音或动画适配层。缺文本通过 `DialogueTextResolver` 记录定位日志并精确显示“文本缺失！！！！”。菜单和独立确认框高于剧情层，菜单操作不快进、计时继续；剧情结束不改变原版暂停状态。

`TurnDialogueInputPatch` 在当前战斗真实持有的剧情能力播放期间阻止手牌、手动出牌、药水和结束回合动作入队。`TurnDialogueLifecyclePatch` 在原生保存退出及战斗房间退树前清理局部资源，覆盖没有创建或已经关闭遮罩的阶段；不新增全局会话或协调器。

仅支持单人交互战斗；不自带 Boss 剧情、媒体资产、联机同步或逐句存档。所有新增类和方法保持 UTF-8 中文注释。行为测试入口为 `tests/TurnDialogue.Tests.ps1`，真实 Godot/Harmony 探针入口为 `tests/TurnDialogue.Godot.Tests.ps1`；测试不固定生产配置数值。接入及完整游戏验收边界见 `docs/TurnDialogue.md`。

合并探针入口必须分别检查 net9 Harmony 实际补丁安装和真实 Godot UI 的退出码及通过标记。Godot 可能默认加载现有 Harmony 不支持的较新 CoreCLR，因此补丁检查在独立 net9 进程运行，不能在捕获安装失败后以跳过代替成功。全部自动化测试原入口及独立 Harness 已于 2026-10-26 经 `gpt-6-luna` 复验；完整游戏交互验收仍须单独记录。

### 双方与跨回合对话演示

单人战斗开发控制台输入 `tomorin_dialogue`，自动收起控制台并给第一个存活敌人施加 `DemoTurnDialoguePower`。获得时玩家两句（AllPlayers）、敌人一句（Self）；首次真实阵营交换后敌人再一句。段落之间关闭遮罩、恢复操作但保留 Power，后续结束后自动移除。每句默认等待 8 秒，点击只结束当前句。没有自动接入任何 Boss。

脚本在 `Scripts/Powers/Dialogue/DemoTurnDialoguePower.cs`，文本在 `localization/{eng,zhs}/powers.json` 的 `STS2_TOMORIN_MOD-DEMO_TURN_DIALOGUE_POWER.line1`、`.line2`（敌人键为同前缀的 `.enemy_line1`、`.enemy_line2`）。`DialogueTextId` 的表名不含 `.json`，键需要完整填写。调用代码使用 `await DialoguePowerCmd.ApplyOnce<DemoTurnDialoguePower>(choiceContext, enemy)`：只等待初始块，后续块由回合钩子等待。使用 `DialogueTurnBlock(TurnIndex, Lines)`，无需配置初始阵营；每次真实交换回合权计数加 1，同阵营额外回合不加。旧三参数构造的可空 Side 仅作兼容过滤。修改文本后运行 `dotnet publish`；实际包资源可用 `tests/DialogueGodotHarness/VerifyDemoPack.gd` 对照工作区验证。
