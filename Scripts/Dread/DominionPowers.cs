using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Tomorin_Mod.Powers;

namespace STS2_Tomorin_Mod.Dread;

public abstract class DominionPower : BasePowerModel
{
    protected abstract string IconName { get; }
    public override string CustomPackedIconPath => $"res://STS2_Tomorin_Mod/images/powers/{IconName}.png";
    public override string CustomBigIconPath => $"res://STS2_Tomorin_Mod/images/powers/big/{IconName}.png";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
}

public sealed class DreadSoyoReductionPower : DominionPower
{
    public const int Reduction = 25;
    protected override string IconName => nameof(SoyoEstrangementPower);

    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        target == Owner ? 1m - Amount / 100m : 1m;
}

public sealed class DreadDolorisPower : DominionPower
{
    public const int InitialReduction = 60;
    private const int ReductionPerDraw = 10;
    private const int RegularHandDraw = 5;
    protected override string IconName => nameof(DolorisPassivePower);
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override object InitInternalData() => new Dictionary<Player, int>();

    public override Task BeforeHandDraw(Player player, PlayerChoiceContext choiceContext, ICombatState combatState)
    {
        GetInternalData<Dictionary<Player, int>>().Remove(player);
        return Task.CompletedTask;
    }

    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        var player = card.Owner;
        if (!CombatState.Players.Contains(player))
            return;

        if (fromHandDraw)
        {
            var handDraws = GetInternalData<Dictionary<Player, int>>();
            var count = handDraws.GetValueOrDefault(player) + 1;
            handDraws[player] = count;
            if (count <= RegularHandDraw)
                return;
        }

        await PowerCmd.ModifyAmount(choiceContext, this, -Math.Min(Amount, ReductionPerDraw), null, null);
    }

    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        target == Owner ? 1m - Amount / 100m : 1m;
}

public sealed class DreadTimorisPower : DominionPower
{
    public const int HitsPerPlayer = 5;
    protected override string IconName => nameof(TimorisPassivePower);

    public override decimal ModifyHpLostAfterOsty(Creature target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, DamagePreviewTiming timing)
    {
        if (target != Owner || amount < 1m)
            return amount;

        var combat = CombatState;
        var hitLimit = Amount * combat.Players.Count;
        // History records the resolved hit before post-damage hooks can trigger another one.
        var hits = CombatManager.Instance.History.Entries.OfType<DamageReceivedEntry>().Count(entry =>
            entry.Receiver == Owner && entry.Result.UnblockedDamage > 0 && entry.HappenedThisTurn(combat));
        return hits >= hitLimit ? 0m : amount;
    }
}

public sealed class DreadAmorisPower : DominionPower
{
    public const int MaxDamage = 25;
    protected override string IconName => nameof(AmorisPassivePower);

    public override decimal ModifyHpLostAfterOsty(Creature target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, DamagePreviewTiming timing) =>
        target == Owner ? Math.Min(Amount, amount) : amount;
}

public sealed class DreadMortisPower : DominionPower
{
    public const int Reduction = 50;
    protected override string IconName => nameof(MortisPassivePower);

    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        target == Owner && (props.IsPoweredAttack() || cardSource is Omnislice) ? 1m - Amount / 100m : 1m;
}
