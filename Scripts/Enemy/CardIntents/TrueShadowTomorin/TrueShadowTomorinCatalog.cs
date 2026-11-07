using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using STS2_Tomorin_Mod.Cards;
using STS2_Tomorin_Mod.Powers;

namespace STS2_Tomorin_Mod.Enemy.CardIntents;

public static class TrueShadowTomorinCatalog
{
    private static readonly Dictionary<EnemyCardId, EnemyCardDefinition> Definitions = Build();
    public static IReadOnlyDictionary<EnemyCardId, EnemyCardDefinition> AllDefinitions => Definitions;
    public static EnemyCardId Id(string suffix) => new("STS2_TOMORIN_MOD:TRUE_SHADOW_" + suffix);
    public static BaseEnemyCard Create(EnemyCardId id) => new CatalogCard(Definitions[id]);
    private sealed class CatalogCard(EnemyCardDefinition definition) : BaseEnemyCard(definition);

    public static IReadOnlyList<EnemyCardId> InitialIds =>
    [
        Old("ONCE_HOME"), Old("CANNOT_BEING_HUMAN"), Old("CANNOT_BEING_HUMAN"), Old("CANNOT_BEING_HUMAN"),
        Old("AT_FIELD"), Old("AT_FIELD"),
        Old("HITOSHIZUKU"), Old("HITOSHIZUKU"), Old("HITOSHIZUKU"), Old("HITOSHIZUKU"),
        Old("WANT_BE_YOUR_GOD"), Old("WANT_BE_YOUR_GOD"), Old("SING_FULL_POWER"), Old("SING_FULL_POWER"),
        Old("SENZAIHYOUMEI"), Old("SENZAIHYOUMEI"),
        Id("FINALE_COUNTDOWN"), Id("RECOLLECTION_1"), Id("CANNOT_SING"), Id("CANNOT_SING"),
        Id("PAST_ECHOES"), Id("PAST_ECHOES"), Id("DESPAIR_CYCLE"), Id("DISTURBED_MEMORIES")
    ];
    public static EnemyCardId Old(string suffix) => ShadowTomorinCardCatalog.CardId(suffix);

    private static Dictionary<EnemyCardId, EnemyCardDefinition> Build()
    {
        Dictionary<EnemyCardId, EnemyCardDefinition> definitions = [];
        foreach (string suffix in new[] { "ONCE_HOME", "CANNOT_BEING_HUMAN", "AT_FIELD", "HITOSHIZUKU", "WANT_BE_YOUR_GOD",
            "SING_FULL_POWER", "SENZAIHYOUMEI", "HITOSHIZUKU_TOKEN", "WANT_BE_YOUR_GOD_TOKEN", "SENZAIHYOUMEI_TOKEN" })
        {
            var definition = ShadowTomorinCardCatalog.Get(suffix);
            definitions.Add(definition.CardId, definition);
        }
        Add<TrueShadowFinaleCountdown>("FINALE_COUNTDOWN", EnemyCardTag.Ability | EnemyCardTag.Defense,
            new(block: 30, buffPowerStacks: 5),
            [new EnemyBlockEffect("TRUE_SHADOW:COUNTDOWN:BLOCK", 30), TrueShadowEffects.StartCountdown()],
            exhaust: true);
        Add<TrueShadowCannotSing>("CANNOT_SING", EnemyCardTag.Attack, new(attack: 10, otherDebuff: 2),
            [new EnemyAttackAllEffect("TRUE_SHADOW:CANNOT_SING:ATTACK", 10), TrueShadowEffects.AddMute()]);
        Add<TrueShadowPastEchoes>("PAST_ECHOES", EnemyCardTag.Attack, new(attack: 10, otherDebuff: 3),
            [new EnemyAttackAllEffect("TRUE_SHADOW:PAST_ECHOES:ATTACK", 10), TrueShadowEffects.AddEchoes()]);
        Add<TrueShadowDespairCycle>("DESPAIR_CYCLE", EnemyCardTag.Attack, new(attack: 20, otherDebuff: 1),
            [new EnemyAttackAllEffect("TRUE_SHADOW:DESPAIR_CYCLE:ATTACK", 20), TrueShadowEffects.ReturnExhausted()]);
        Add<TrueShadowDisturbedMemories>("DISTURBED_MEMORIES", EnemyCardTag.Defense, new(block: 18, otherDebuff: 2),
            [new EnemyBlockEffect("TRUE_SHADOW:MEMORIES:BLOCK", 18), TrueShadowEffects.ShuffleHand()]);
        Chain<TrueShadowRecollection1>("RECOLLECTION_1", "RECOLLECTION_2", 1, 12,
            [TrueShadowEffects.Recollection<TrueShadowDrawPower>("TRUE_SHADOW:PERMANENT_DRAW")]);
        Chain<TrueShadowRecollection2>("RECOLLECTION_2", "RECOLLECTION_3", 1, 15,
            [TrueShadowEffects.Recollection<TrueShadowEnergyPower>("TRUE_SHADOW:PERMANENT_ENERGY")]);
        Chain<TrueShadowRecollection3>("RECOLLECTION_3", "RECOLLECTION_4", 1, 20,
            [TrueShadowEffects.Recollection<TrueShadowDamagePower>("TRUE_SHADOW:PERMANENT_DAMAGE")]);
        Chain<TrueShadowRecollection4>("RECOLLECTION_4", "HARUHIKAGE", 1, 15,
            [TrueShadowEffects.Recollection<TrueShadowSevenCardsPower>("TRUE_SHADOW:SEVEN_CARDS")]);
        Chain<TrueShadowHaruhikage>("HARUHIKAGE", "NEVER_LET_GO", 2, 6,
            [new EnemyRandomChoiceEffect("TRUE_SHADOW:SPRING_CHOICE",
                TrueShadowEffects.Recollection<TrueShadowDrawPower>("TRUE_SHADOW:NEXT_DRAW"),
                TrueShadowEffects.Recollection<TrueShadowEnergyPower>("TRUE_SHADOW:NEXT_ENERGY"),
                TrueShadowEffects.Recollection<TrueShadowDamagePower>("TRUE_SHADOW:NEXT_DAMAGE")),
             new EnemyGenerateDiscardCardEffect("TRUE_SHADOW:SPRING_COPY", Id("HARUHIKAGE"))]);
        Add<TrueShadowNeverLetGo>("NEVER_LET_GO", EnemyCardTag.Attack, new(attack: 25),
            [new EnemyAttackAllEffect("TRUE_SHADOW:NEVER_LET_GO:ATTACK", 5, 5)], carry: true);
        return definitions;

        void Add<T>(string suffix, EnemyCardTag tags, EnemyCardScoreProfile score, IEnemyCardEffectNode[] effects,
            bool exhaust = false, bool carry = false) where T : CardModel, new()
        {
            definitions.Add(Id(suffix), new EnemyCardDefinition(Id(suffix), ModelDb.Card<T>(), tags, score,
                effects: effects, lifecycle: exhaust ? EnemyCardLifecycle.Exhaust : EnemyCardLifecycle.Discard,
                carryAcrossPhase: carry));
        }
        void Chain<T>(string suffix, string result, int cost, decimal risk, IEnemyCardEffectNode[] effects) where T : CardModel, new()
        {
            definitions.Add(Id(suffix), new EnemyCardDefinition(Id(suffix), ModelDb.Card<T>(), EnemyCardTag.Compose | EnemyCardTag.Gain,
                new(otherDebuff: risk / 3, deferredTokenHint: 1), materialRequests: [EnemyMaterialRequest.Compose(CardType.Status, cost)],
                effects: effects, lifecycle: EnemyCardLifecycle.Exhaust, failureDisposition: EnemyCardFailureDisposition.Retain,
                tokenTiming: EnemyCardTokenTiming.RetainedNextTurn, composeResultCardId: Id(result),
                carryAcrossPhase: suffix != "RECOLLECTION_1", effectClasses: EnemyCardEffectClass.DelayedTokenProducer));
        }
    }
}
