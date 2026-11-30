using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Tomorin_Mod.Encounters;
using STS2_Tomorin_Mod.Powers;
using STS2_Tomorin_Mod.Powers.EnemyPowers.AllKill;
using static STS2_Tomorin_Mod.Enemy.AllKill.AllKillBossBalance;

namespace STS2_Tomorin_Mod.Enemy.AllKill;

/// <summary>皆杀车轮战的素世，镜像玩家的防御资源并循环三种招式。</summary>
public sealed class AllKillSoyo : AllKillBandMemberMonster
{
    public override BandMemberKind Kind => BandMemberKind.Soyo;

    /// <summary>安装镜像能力，再一次性结算格挡、缠绕和心之壁。</summary>
    protected override async Task OnMemberAddedToRoom()
    {
        var context = new ThrowingPlayerChoiceContext();
        await PowerCmd.Apply<AllKillSoyoPower>(context, Creature, 1, Creature, null);
        await CreatureCmd.GainBlock(Creature, DeadlyValue(SoyoOpeningBlock, SoyoDeadlyOpeningBlock),
            ValueProp.Move, null);
        await PowerCmd.Apply<CustomConstrictPower>(context, CombatState.PlayerCreatures,
            SoyoOpeningConstrict, Creature, null);
        await PowerCmd.Apply<AtFieldPower>(context, Creature, SoyoOpeningAtField, Creature, null);
    }

    /// <summary>注册共享数值的三招循环，首招至少执行一次再允许推进。</summary>
    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        int s1Damage = DeadlyValue(SoyoS1Damage, SoyoDeadlyS1Damage);
        int s2Damage = DeadlyValue(SoyoS2Damage, SoyoDeadlyS2Damage);
        int s3Block = DeadlyValue(SoyoS3Block, SoyoDeadlyS3Block);
        var s1 = new MoveState("SOYO_S1", targets => StrikeThenGainVigor(s1Damage, targets),
            new SingleAttackIntent(s1Damage), new BuffIntent()) { MustPerformOnceBeforeTransitioning = true };
        var s2 = new MoveState("SOYO_S2", targets => StrikeThenWeaken(s2Damage, targets),
            new SingleAttackIntent(s2Damage), new DebuffIntent());
        var s3 = new MoveState("SOYO_S3", targets => DefendAndConstrict(s3Block, targets),
            new DefendIntent(), new BuffIntent(), new DebuffIntent());
        s1.FollowUpState = s2;
        s2.FollowUpState = s3;
        s3.FollowUpState = s1;
        return new MonsterMoveStateMachine([s1, s2, s3], s1);
    }

    /// <summary>先打出攻击，再以打完时的玩家弃牌堆数量获得活力。</summary>
    private async Task StrikeThenGainVigor(int damage, IReadOnlyList<Creature> targets)
    {
        var context = new ThrowingPlayerChoiceContext();
        await Attack(damage, context);
        int discarded = targets.Single().Player?.PlayerCombatState?.DiscardPile.Cards.Count ?? 0;
        await PowerCmd.Apply<VigorPower>(context, Creature, discarded, Creature, null);
    }

    /// <summary>攻击之后向玩家施加虚弱。</summary>
    private async Task StrikeThenWeaken(int damage, IReadOnlyList<Creature> targets)
    {
        var context = new ThrowingPlayerChoiceContext();
        await Attack(damage, context);
        await PowerCmd.Apply<WeakPower>(context, targets, SoyoS2Weak, Creature, null);
    }

    /// <summary>获得格挡、心之壁，再施加缠绕。</summary>
    private async Task DefendAndConstrict(int block, IReadOnlyList<Creature> targets)
    {
        var context = new ThrowingPlayerChoiceContext();
        await CreatureCmd.TriggerAnim(Creature, "Cast", 0.25f);
        await CreatureCmd.GainBlock(Creature, block, ValueProp.Move, null);
        await PowerCmd.Apply<AtFieldPower>(context, Creature, SoyoS3AtField, Creature, null);
        await PowerCmd.Apply<CustomConstrictPower>(context, targets, SoyoS3Constrict, Creature, null);
    }

    /// <summary>使用原生怪物攻击链结算顺位、活力和攻防修正。</summary>
    private Task Attack(int damage, PlayerChoiceContext context) => DamageCmd.Attack(damage)
        .FromMonster(this)
        .WithAttackerAnim("Attack", 0.3f)
        .WithHitFx("vfx/vfx_attack_blunt")
        .Execute(context);
}
