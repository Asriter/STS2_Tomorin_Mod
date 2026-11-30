using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.RelicPools;
using static STS2_Tomorin_Mod.Enemy.AllKill.AllKillBossBalance;

namespace STS2_Tomorin_Mod.Relics.AllKill;

/// <summary>损坏的鼓按每回合累计手动出牌数消耗能量并给予敌人活力。</summary>
[Pool(typeof(EventRelicPool))]
public sealed class BrokenTakiDrum : BaseRelicModel
{
    private int _played;

    public override RelicRarity Rarity => RelicRarity.Event;
    public override bool ShowCounter => true;
    public override int DisplayAmount => _played;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("PlayThreshold", BrokenTakiDrumPlayThreshold),
        new IntVar("EnergyLoss", BrokenTakiDrumEnergyLoss),
        new PowerVar<VigorPower>(BrokenTakiDrumVigor)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<VigorPower>()];

    /// <summary>仅在持有者所属玩家阵营的回合开始时重置计数。</summary>
    public override Task BeforeSideTurnStart(PlayerChoiceContext choiceContext, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side == Owner.Creature.Side)
        {
            _played = 0;
            InvokeDisplayAmountChanged();
        }
        return Task.CompletedTask;
    }

    /// <summary>每满一组手动出牌扣除可用能量，再向所有存活敌人施加活力。</summary>
    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!TakiDrum.CountsCardPlay(cardPlay, Owner) || Owner.Creature.CombatState is not { } combat ||
            Owner.PlayerCombatState is not { } playerCombat) return;

        bool triggered = ++_played == BrokenTakiDrumPlayThreshold;
        if (triggered) _played = 0;
        InvokeDisplayAmountChanged();
        if (!triggered) return;

        Flash();
        await PlayerCmd.LoseEnergy(Math.Min(BrokenTakiDrumEnergyLoss, playerCombat.Energy), Owner);
        await PowerCmd.Apply<VigorPower>(choiceContext, combat.Enemies.Where(enemy => enemy.IsAlive).ToArray(),
            BrokenTakiDrumVigor, Owner.Creature, null);
    }
}
