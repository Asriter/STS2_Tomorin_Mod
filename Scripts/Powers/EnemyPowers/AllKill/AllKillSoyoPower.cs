using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace STS2_Tomorin_Mod.Powers.EnemyPowers.AllKill;

/// <summary>在玩家的原生格挡和心之壁结算后，为素世镜像实际正增量。</summary>
public sealed class AllKillSoyoPower : BasePowerModel
{
    private Creature? _player;
    private int _blockGained;
    private int _atFieldGained;
    private bool _mirroring;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string CustomPackedIconPath => "res://STS2_Tomorin_Mod/images/powers/SoyoTruthVisualPower.png";
    public override string? CustomBigIconPath => "res://STS2_Tomorin_Mod/images/powers/big/SoyoTruthVisualPower.png";

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<AtFieldPower>()];

    /// <summary>订阅玩家的生效增量，取得取整和上限处理后的真实结果。</summary>
    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _player = CombatState.PlayerCreatures.Single();
        _player.BlockChanged += RecordBlockGain;
        _player.PowerIncreased += RecordAtFieldGain;
        return Task.CompletedTask;
    }

    /// <summary>能力移除或素世死亡时解除玩家事件订阅。</summary>
    public override Task AfterRemoved(Creature oldOwner)
    {
        if (_player != null)
        {
            _player.BlockChanged -= RecordBlockGain;
            _player.PowerIncreased -= RecordAtFieldGain;
            _player = null;
        }
        return Task.CompletedTask;
    }

    /// <summary>记录原生格挡存储值的每次实际增加。</summary>
    private void RecordBlockGain(int before, int after) => _blockGained += Math.Max(0, after - before);

    /// <summary>仅记录玩家心之壁的实际增量。</summary>
    private void RecordAtFieldGain(PowerModel power, int change, bool silent)
    {
        if (power is AtFieldPower && change > 0) _atFieldGained += change;
    }

    /// <summary>在原生格挡增益钩子内处理真实增量，镜像值免受常规敏捷或脆弱影响。</summary>
    public override async Task AfterBlockGained(Creature creature, decimal amount, ValueProp props, CardModel? cardSource)
    {
        if (creature != _player || amount <= 0) return;

        int gained = _blockGained;
        _blockGained = 0;
        if (gained <= 0 || _mirroring || !Owner.IsAlive) return;

        _mirroring = true;
        try
        {
            Flash();
            await CreatureCmd.GainBlock(Owner, gained, ValueProp.Unpowered, null);
        }
        finally
        {
            _mirroring = false;
        }
    }

    /// <summary>原生能力应用完成后，仅镜像玩家心之壁的实际增加。</summary>
    public override async Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power,
        decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (power is not AtFieldPower || power.Owner != _player || amount <= 0) return;

        int gained = _atFieldGained;
        _atFieldGained = 0;
        if (gained <= 0 || _mirroring || !Owner.IsAlive) return;

        _mirroring = true;
        try
        {
            Flash();
            await PowerCmd.Apply<AtFieldPower>(choiceContext, Owner, gained, Owner, null);
        }
        finally
        {
            _mirroring = false;
        }
    }
}
