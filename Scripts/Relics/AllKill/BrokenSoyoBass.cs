using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.RelicPools;
using STS2_Tomorin_Mod.Powers;
using static STS2_Tomorin_Mod.Enemy.AllKill.AllKillBossBalance;

namespace STS2_Tomorin_Mod.Relics.AllKill;

/// <summary>损坏的贝斯在洗牌时施加减益，并将自然消退的心之壁转给敌人。</summary>
[Pool(typeof(EventRelicPool))]
public sealed class BrokenSoyoBass : BaseRelicModel
{
    public override RelicRarity Rarity => RelicRarity.Event;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new PowerVar<WeakPower>(BrokenSoyoBassShuffleWeak), new PowerVar<VulnerablePower>(BrokenSoyoBassShuffleVulnerable)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<WeakPower>(), HoverTipFactory.FromPower<VulnerablePower>(), HoverTipFactory.FromPower<AtFieldPower>()];

    /// <summary>只监听遗物持有者自己的原生洗牌。</summary>
    public override async Task AfterShuffle(PlayerChoiceContext choiceContext, Player shuffler)
    {
        if (shuffler != Owner) return;

        Flash();
        await PowerCmd.Apply<WeakPower>(choiceContext, shuffler.Creature, BrokenSoyoBassShuffleWeak, shuffler.Creature, null);
        await PowerCmd.Apply<VulnerablePower>(choiceContext, shuffler.Creature, BrokenSoyoBassShuffleVulnerable,
            shuffler.Creature, null);
    }

    /// <summary>仅由心之壁自然减半入口传入本次失去的实际层数。</summary>
    internal async Task AfterNaturalAtFieldLoss(PlayerChoiceContext choiceContext, int lost)
    {
        if (lost <= 0 || Owner.Creature.CombatState is not { } combat) return;

        Flash();
        await PowerCmd.Apply<AtFieldPower>(choiceContext, combat.Enemies.Where(enemy => enemy.IsAlive).ToArray(),
            lost, Owner.Creature, null);
    }
}
