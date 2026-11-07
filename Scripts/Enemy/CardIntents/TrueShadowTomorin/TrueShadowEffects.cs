using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using STS2_Tomorin_Mod.Cards;
using STS2_Tomorin_Mod.Powers;

namespace STS2_Tomorin_Mod.Enemy.CardIntents;

public static class TrueShadowEffects
{
    public const string CountdownStarted = "TRUE_SHADOW:COUNTDOWN_STARTED";
    public const string MuteCards = "TRUE_SHADOW:CARDS:MUTE";
    public const string EchoCards = "TRUE_SHADOW:CARDS:ECHO";
    public const string ExhaustReturn = "TRUE_SHADOW:EVENT:EXHAUST_RETURN";
    public const string HandShuffle = "TRUE_SHADOW:EVENT:HAND_SHUFFLE";

    public static IEnemyCardEffectNode StartCountdown() => new EnemyCardEffectNode("TRUE_SHADOW:START_COUNTDOWN_ONCE",
        context =>
        {
            if (context.GetEnemyPowerAmount(CountdownStarted) > 0) return;
            context.AddEnemyPower(CountdownStarted, 1);
            context.AddEnemyPower(typeof(TrueShadowCountdownPower).FullName!, 5);
        },
        async context =>
        {
            if (context.Owner.Creature.GetPower<TrueShadowFormPower>() is { } form && form.TryStartCountdown())
                await context.ApplyEnemyPowerAsync<TrueShadowCountdownPower>(5);
        });

    public static IEnemyCardEffectNode Recollection<T>(string id) where T : PowerModel, ITrueShadowRecollectionPower, new() =>
        new EnemyCardEffectNode(id,
            context => context.AddTargetPowerToAll(typeof(T).FullName!, 1, single: true, bypassArtifact: true),
            context => context.ApplyPowerToAllPlayersAsync<T>(1));

    public static IEnemyCardEffectNode AddMute() => new EnemyCardEffectNode("TRUE_SHADOW:ADD_MUTE",
        context => context.AddTargetPowerToAll(MuteCards, 1, bypassArtifact: true),
        async context =>
        {
            foreach (var player in context.CombatState.Players.Where(p => p.Creature.IsAlive))
                await CardPileCmd.AddToCombatAndPreview<TrueShadowMute>(player.Creature, PileType.Hand, 1, null);
        });

    public static IEnemyCardEffectNode AddEchoes() => new EnemyCardEffectNode("TRUE_SHADOW:ADD_ECHOES",
        context => context.AddTargetPowerToAll(EchoCards, 3, bypassArtifact: true),
        async context =>
        {
            foreach (var player in context.CombatState.Players.Where(p => p.Creature.IsAlive))
                await CardPileCmd.AddToCombatAndPreview<TrueShadowEcho>(player.Creature, PileType.Discard, 3, null);
        });

    public static IEnemyCardEffectNode ReturnExhausted() => new EnemyCardEffectNode("TRUE_SHADOW:RETURN_EXHAUSTED",
        context => context.AddTargetPowerToAll(ExhaustReturn, 1, bypassArtifact: true),
        async context =>
        {
            foreach (var player in context.CombatState.Players.Where(p => p.Creature.IsAlive))
            {
                var cards = player.PlayerCombatState!.ExhaustPile.Cards;
                if (cards.Count > 0)
                    await CardPileCmd.Add(player.RunState.Rng.CombatCardSelection.NextItem(cards), PileType.Discard);
            }
        });

    public static IEnemyCardEffectNode ShuffleHand() => new EnemyCardEffectNode("TRUE_SHADOW:SHUFFLE_HAND",
        context => context.AddTargetPowerToAll(HandShuffle, 1, bypassArtifact: true),
        async context =>
        {
            foreach (var player in context.CombatState.Players.Where(p => p.Creature.IsAlive))
            {
                await CardCmd.Discard(context.ChoiceContext, player.PlayerCombatState!.Hand.Cards.ToArray());
                await CardPileCmd.Shuffle(context.ChoiceContext, player);
            }
        });
}
