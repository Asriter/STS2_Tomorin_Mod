using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2_Tomorin_Mod.Enemy.AllKill;
using STS2_Tomorin_Mod.Relics;
using static STS2_Tomorin_Mod.Enemy.AllKill.AllKillBossBalance;

namespace STS2_Tomorin_Mod.Powers.EnemyPowers.AllKill;

/// <summary>累计立希节拍，在玩家回合内按打断次数安排 EX。</summary>
public sealed class AllKillTakiPower : BasePowerModel
{
    private int _beat;
    private int _interrupts;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override int DisplayAmount => _beat;
    public override string CustomPackedIconPath => "res://STS2_Tomorin_Mod/images/powers/TakiAddDamagePower.png";
    public override string? CustomBigIconPath => "res://STS2_Tomorin_Mod/images/powers/big/TakiAddDamagePower.png";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("BeatThreshold", TakiBeatThreshold),
        new IntVar("InterruptDamage", TakiInterruptDamage),
        new IntVar("InterruptStrength", TakiInterruptStrength),
        new IntVar("InterruptsPerEx", TakiInterruptsPerEx)
    ];

    /// <summary>玩家回合开始时重置本回合打断次数，保留剩余节拍。</summary>
    public override Task BeforeSideTurnStart(PlayerChoiceContext choiceContext, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side == CombatSide.Player) _interrupts = 0;
        return Task.CompletedTask;
    }

    /// <summary>每次手动结算计入节拍，达阈值后依次攻击、加力量、归零，并在本回合第二次时切换 EX。</summary>
    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!Owner.IsAlive || Owner.Monster is not AllKillTaki taki ||
            !TakiDrum.CountsCardPlay(cardPlay, CombatState.Players.Single())) return;

        if (_beat + 1 < TakiBeatThreshold)
        {
            _beat++;
            InvokeDisplayAmountChanged();
            return;
        }

        Flash();
        await taki.Interrupt(choiceContext);
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, TakiInterruptStrength, Owner, null);
        _beat = 0;
        InvokeDisplayAmountChanged();
        _interrupts++;
        if (_interrupts == TakiInterruptsPerEx && Owner.IsAlive) taki.InsertEx();
    }
}
