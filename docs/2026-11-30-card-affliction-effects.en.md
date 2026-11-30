# Memory Vortex and Focus Card Effects

[简体中文](2026-11-30-card-affliction-effects.md)

## Goal

Players should be able to identify afflicted cards as soon as their hand fans out. Memory Vortex uses curling sheet music and a purple-black vortex. Focus uses coral-red framing marks and a stage spotlight. Both silhouettes should be recognizable in a still frame. Use the two approved hand previews as the art reference.

## Game integration

The overlays use the same display path as the Queen's Bind. The game uses the affliction model's `Id.Entry.ToLowerInvariant()` to find a matching scene in `res://scenes/cards/overlays/afflictions/`. It instantiates a `Control` and attaches it to the card's `OverlayContainer`. The base game handles affliction changes, card redraws, and instance cleanup. The scene follows the card's position, scale, and rotation. All overlay elements let mouse input pass through.

| Model | Resource and use |
| --- | --- |
| `CrychicDiscardCurse`, `CrychicDrawLessCurse`, `CrychicEnergyCurse`, `CrychicExhaustCurse`, `CrychicDamageCurse` | Five game entry points with the mod prefix reference the same Memory Vortex scene. The card text and hover tooltip show the specific penalty. |
| `FocusAffliction` | The mod-prefixed Focus entry point. The base game's state changes remove the overlay when the card is played, when a copy has its affliction cleared, or when the card transforms at the end of the turn. |

## Composition and motion

Use the center of the card as the origin and lay out elements against the base game's approximate logical size of 300 × 422. Keep the upper-left cost, title, center type label, and lower rules text readable. Decoration extends only slightly beyond the corners. Inspect a render to confirm the overlap with the native title ribbon, portrait border, and cost orb, which use separate layers.

- **Memory Vortex.** The main vortex sits at the upper-right corner. The dark eye and pale purple hooks rotate slowly. An ivory strip of sheet music curls out from the lower left and folds back along the card frame, while paper scraps are drawn toward the upper right. The smaller curl at the lower left remains visible when the hand fan obscures one side. Break the score into segments along the edge to keep it clear of the rules text and type label.
- **Focus.** Three coral-red brackets close in on the upper-right, lower-left, and lower-right corners, leaving the upper left free for the cost orb. A stage lamp in the upper right casts an apricot-colored cone toward the center of the illustration. The cone widens as it leaves the lamp, lighting the art with a translucent beam and leaving the title and rules text clear.
- Use shared transparent textures and native 2D scene nodes. The scene instance runs the animation until it is freed. A still frame should show the complete identifying marks. Position them relative to the card so they work across portraits, including Defend.

## Implementation parameters

The [shared scenes](../STS2_Tomorin_Mod/scenes/cards/afflictions/) are referenced by six [game entry points](../scenes/cards/overlays/afflictions/). The [visual assets](../STS2_Tomorin_Mod/images/card_overlays/afflictions/) use linear filtering with mipmaps so both effects scale cleanly in hand.

The main Memory Vortex eye sits at `(139, -202)` against the card's upper-right outer corner. The right-hand score ends there. The main eye, lower-left curl, and three paper scraps form a 9.6-second loop. The Focus brackets use anchors at `(152, -213)`, `(-152, 213)`, and `(152, 213)`. They close in, spring back slightly, and settle within 0.37 seconds. When cards overlap, the front card covers the corresponding decoration on the card behind it.

## Acceptance checks

1. Verify the six affliction resource paths against the installed game or its assemblies. Confirm that all six entry points load and instantiate from the published pack and share the intended two scenes.
2. Render normal hands and hands with each effect. Check the main vortex eye and the three Focus brackets against the outer card frame. Confirm that Focus leaves the upper-left corner clear, that the beam lights the portrait, and that the cost, title, and description stay legible. Check that the Focus animation settles, the vortex keeps moving, and the front card covers the upper-right corner of the card behind it.
3. Check applying, replacing, and clearing afflictions, as well as unafflicted cards and reused card views. Verify that no overlay children remain attached or intercept input. Build the project and verify the exported pack before deploying.
