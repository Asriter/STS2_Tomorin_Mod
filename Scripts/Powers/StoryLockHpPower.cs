using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Tomorin_Mod.Enemy;
using STS2_Tomorin_Mod.Vfx;

namespace STS2_Tomorin_Mod.Powers;

/// <summary>持续截断持有者实际生命损失，并记录剧情连斩在一血之后的小数显示；由爱音先古遗物解除。</summary>
public sealed class StoryLockHpPower : BasePowerModel
{
    private Creature? _slashSource;
    private int _slashIndex = -1;
    private int _lastRecordedSlash = -1;
    private bool _hasReachedOne;

    public int MinimumHp { get; private set; } = TrueShadowStoryConfig.Default.MinimumHp;
    public int FractionDigits { get; private set; }
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string CustomPackedIconPath => "res://STS2_Tomorin_Mod/images/powers/TomoriFormPower.png";
    public override string? CustomBigIconPath => "res://STS2_Tomorin_Mod/images/powers/big/TomoriFormPower.png";
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new IntVar("MinimumHp", TrueShadowStoryConfig.Default.MinimumHp)];

    /// <summary>攻击前配置生命下限，同时刷新提示变量；不以 Power 层数表示生命下限。</summary>
    public void ConfigureMinimumHp(int minimumHp)
    {
        AssertMutable();
        if (minimumHp < 1) throw new ArgumentOutOfRangeException(nameof(minimumHp));
        MinimumHp = minimumHp;
        DynamicVars["MinimumHp"].BaseValue = minimumHp;
    }

    /// <summary>所有阵营均保留下限；格挡与宠物重定向按原生顺序先行结算。</summary>
    public override decimal ModifyHpLostAfterOstyLate(Creature target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, DamagePreviewTiming timing) => ReferenceEquals(target, Owner) && amount > 0m
        ? Math.Min(amount, Math.Max(0m, Owner.CurrentHp - MinimumHp))
        : amount;

    /// <summary>由真实连斩命令在每刀前授权一次计数，其他攻击和伤害预览不会推进小数。</summary>
    public void PrepareStorySlash(Creature source, int index)
    {
        AssertMutable();
        if (index < 0) throw new ArgumentOutOfRangeException(nameof(index));
        _slashSource = source;
        _slashIndex = index;
        if (index == 0) _lastRecordedSlash = -1;
    }

    public void EndStorySlashes()
    {
        _slashSource = null;
        _slashIndex = -1;
    }

    /// <summary>首次实际到达一血显示 1；之后每个真实刀次只推进一次，包括被下限抵消的零扣血。</summary>
    public override Task AfterDamageReceived(PlayerChoiceContext ctx, Creature target, DamageResult result,
        ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (_slashSource is null || !ReferenceEquals(dealer, _slashSource) ||
            !ReferenceEquals(target, Owner) || !ReferenceEquals(result.Receiver, Owner) ||
            _slashIndex < 0 || _lastRecordedSlash == _slashIndex)
            return Task.CompletedTask;
        _lastRecordedSlash = _slashIndex;
        if (MinimumHp == 1 && Owner.CurrentHp == 1)
        {
            if (_hasReachedOne) FractionDigits++;
            _hasReachedOne = true;
            StoryHpDisplay.Refresh(Owner);
        }
        return Task.CompletedTask;
    }

    /// <summary>获得其他治疗后立即恢复正常整数显示；之后再次到达一血从 1 开始。</summary>
    public override Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        if (ReferenceEquals(creature, Owner) && creature.CurrentHp > 1)
        {
            FractionDigits = 0;
            _hasReachedOne = false;
            StoryHpDisplay.Refresh(Owner);
        }
        return Task.CompletedTask;
    }

    public string? GetDisplayedHp() => Owner.IsAlive && Owner.CurrentHp == 1 && FractionDigits > 0
        ? "0." + new string('0', FractionDigits - 1) + "1"
        : null;

    /// <summary>移除时立即清除两处显示，不等待实际生命发生变化。</summary>
    public override Task AfterRemoved(Creature oldOwner)
    {
        EndStorySlashes();
        FractionDigits = 0;
        _hasReachedOne = false;
        StoryHpDisplay.Refresh(oldOwner);
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        EndStorySlashes();
        FractionDigits = 0;
        _hasReachedOne = false;
        StoryHpDisplay.Refresh(Owner);
        return Task.CompletedTask;
    }
}
