using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using STS2_Tomorin_Mod.Audio;
using STS2_Tomorin_Mod.Commands;
using STS2_Tomorin_Mod.Enemy;

namespace STS2_Tomorin_Mod.Powers;

/// <summary>仅为未来结局保留普通影灯的真实尸体；死亡回调不启动任何转场表现。</summary>
public sealed class ShadowTomorinFutureTransitionPower : BasePowerModel
{
    /// <summary>通过原版实例数据隔离每场战斗的里程碑，禁止 canonical 浅克隆共享转场。</summary>
    private sealed class Data
    {
        internal readonly TrueShadowTransitionCmd Transition = new();
    }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    protected override bool IsVisibleInternal => false;

    public override string CustomPackedIconPath =>
        "res://STS2_Tomorin_Mod/images/powers/TomoriFormPower.png";

    public override string? CustomBigIconPath =>
        "res://STS2_Tomorin_Mod/images/powers/big/TomoriFormPower.png";

    public TrueShadowTransitionCmd Transition => GetInternalData<Data>().Transition;

    /// <summary>每个 mutable 能力持有独立的本地转场进度。</summary>
    protected override object InitInternalData() => new Data();

    /// <summary>在首次死亡判定前即保留实体，提交替换后交由 PerformMove 原生收尾。</summary>
    public override bool ShouldCreatureBeRemovedFromCombatAfterDeath(Creature creature) =>
        creature != Owner || Transition.Phase == TrueShadowTransitionPhase.Completed;

    /// <summary>保留本能力到替换提交，避免死亡清理提前释放胜利条件。</summary>
    public override bool ShouldPowerBeRemovedAfterOwnerDeath() => false;

    /// <summary>仅阻止本次尚未提交的替换结束战斗，不直接改写胜利结果。</summary>
    public override bool ShouldStopCombatFromEnding() =>
        Transition.Phase != TrueShadowTransitionPhase.Completed;

    /// <summary>普通战斗可正常命中；真实死亡后拒绝继续向尸体施加命中效果。</summary>
    public override bool ShouldAllowHitting(Creature creature) =>
        creature != Owner || Transition.Phase == TrueShadowTransitionPhase.Armed;

    /// <summary>首次真实死亡时播放结局台词并登记专用 Move；等待玩家结束回合后才执行转场。</summary>
    public override Task AfterDeath(PlayerChoiceContext choiceContext, Creature creature, CardModel? source,
        bool wasRemovalPrevented, float deathAnimLength)
    {
        if (!wasRemovalPrevented && creature == Owner && creature.IsDead &&
            creature.Monster is ShadowTomorin monster && Transition.TryWaitForEnemyTurn())
        {
            monster.WaitForFutureEndingTransition();
            if (LocalContext.GetMe(CombatState.Players) is { } player)
            {
                TalkCmd.Play(new LocString("monsters", "STS2_TOMORIN_MOD-SHADOW_TOMORIN.moves.realEnding"),
                    player.Creature, VfxColor.Purple);
            }
            CustomAudioController.PlaySfx("tomori/t-1.wav");
        }

        return Task.CompletedTask;
    }
}
