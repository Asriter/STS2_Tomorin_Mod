using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Tomorin_Mod.Encounters;
using STS2_Tomorin_Mod.Powers.EnemyPowers.AllKill;
using static STS2_Tomorin_Mod.Enemy.AllKill.AllKillBossBalance;

namespace STS2_Tomorin_Mod.Enemy.AllKill;

/// <summary>皆杀车轮战的立希，按玩家出牌节奏打断并插入 EX。</summary>
public sealed class AllKillTaki : AllKillBandMemberMonster
{
    private MoveState _ex = null!;

    public override BandMemberKind Kind => BandMemberKind.Taki;

    /// <summary>安装从零节拍开始的立希机制。</summary>
    protected override Task OnMemberAddedToRoom() => PowerCmd.Apply<AllKillTakiPower>(
        new ThrowingPlayerChoiceContext(), Creature, 1, Creature, null);

    /// <summary>注册三招循环和只能插入的 EX，首招和 EX 必须执行后才可推进。</summary>
    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        int s1Damage = DeadlyValue(TakiS1Damage, TakiDeadlyS1Damage);
        int s2Damage = DeadlyValue(TakiS2Damage, TakiDeadlyS2Damage);
        int s3DamageAndBlock = DeadlyValue(TakiS3DamageAndBlock, TakiDeadlyS3DamageAndBlock);
        int exHitCount = DeadlyValue(TakiExHitCount, TakiDeadlyExHitCount);
        var s1 = new MoveState("TAKI_S1", targets => StrikeThenExpose(s1Damage, targets),
            new SingleAttackIntent(s1Damage), new DebuffIntent()) { MustPerformOnceBeforeTransitioning = true };
        var s2 = new MoveState("TAKI_S2", _ => Attack(s2Damage, new ThrowingPlayerChoiceContext(), TakiS2HitCount),
            new MultiAttackIntent(s2Damage, TakiS2HitCount)) { MustPerformOnceBeforeTransitioning = true };
        var s3 = new MoveState("TAKI_S3", _ => StrikeThenDefend(s3DamageAndBlock),
            new SingleAttackIntent(s3DamageAndBlock), new DefendIntent()) { MustPerformOnceBeforeTransitioning = true };
        _ex = new MoveState("TAKI_EX", _ => PerformEx(exHitCount),
            new MultiAttackIntent(TakiExDamage, exHitCount), new BuffIntent()) { MustPerformOnceBeforeTransitioning = true };
        s1.FollowUpState = s2;
        s2.FollowUpState = s3;
        s3.FollowUpState = s1;
        return new MonsterMoveStateMachine([s1, s2, s3, _ex], s1);
    }

    /// <summary>执行当下的节拍打断攻击，供立希机制在玩家出牌结算后调用。</summary>
    internal Task Interrupt(PlayerChoiceContext context) => Attack(TakiInterruptDamage, context);

    /// <summary>以当前亮出的招式为 EX 的后继，立即展示 EX 意图。</summary>
    internal void InsertEx()
    {
        if (ReferenceEquals(NextMove, _ex)) return;

        _ex.FollowUpState = NextMove;
        SetMoveImmediate(_ex, forceTransition: true);
    }

    /// <summary>攻击之后向玩家施加易伤。</summary>
    private async Task StrikeThenExpose(int damage, IReadOnlyList<Creature> targets)
    {
        var context = new ThrowingPlayerChoiceContext();
        await Attack(damage, context);
        await PowerCmd.Apply<VulnerablePower>(context, targets, TakiS1Vulnerable, Creature, null);
    }

    /// <summary>攻击后按同一基础数值获得格挡。</summary>
    private async Task StrikeThenDefend(int damageAndBlock)
    {
        await Attack(damageAndBlock, new ThrowingPlayerChoiceContext());
        await CreatureCmd.GainBlock(Creature, damageAndBlock, ValueProp.Move, null);
    }

    /// <summary>结算 EX 多段攻击，然后移除立希自身全部减益。</summary>
    private async Task PerformEx(int hitCount)
    {
        await Attack(TakiExDamage, new ThrowingPlayerChoiceContext(), hitCount);
        foreach (var debuff in Creature.Powers.Where(power => power.TypeForCurrentAmount == PowerType.Debuff).ToArray())
            await PowerCmd.Remove(debuff);
    }

    /// <summary>用原生怪物攻击链逐段结算普通招式、EX 和节拍打断。</summary>
    private Task Attack(int damage, PlayerChoiceContext context, int hitCount = 1) => DamageCmd.Attack(damage)
        .WithHitCount(hitCount)
        .FromMonster(this)
        .WithAttackerAnim("Attack", 0.3f)
        .WithHitFx("vfx/vfx_attack_blunt")
        .Execute(context);
}
