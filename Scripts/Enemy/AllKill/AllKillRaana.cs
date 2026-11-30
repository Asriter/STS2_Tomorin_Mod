using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Tomorin_Mod.Encounters;
using STS2_Tomorin_Mod.Powers.EnemyPowers.AllKill;
using static STS2_Tomorin_Mod.Enemy.AllKill.AllKillBossBalance;

namespace STS2_Tomorin_Mod.Enemy.AllKill;

/// <summary>皆杀乐奈，以消耗和回合内的出牌种类决定额外收益。</summary>
public sealed class AllKillRaana : AllKillBandMemberMonster
{
    public override BandMemberKind Kind => BandMemberKind.Raana;

    private static int S1Damage => DeadlyValue(RaanaS1Damage, RaanaS1DeadlyDamage);
    private static int S2Damage => DeadlyValue(RaanaS2Damage, RaanaS2DeadlyDamage);
    private static int S3Block => DeadlyValue(RaanaS3Block, RaanaS3DeadlyBlock);

    /// <summary>安装乐奈对消耗和回合末出牌类型的监听。</summary>
    protected override async Task OnMemberAddedToRoom()
    {
        var context = new ThrowingPlayerChoiceContext();
        await PowerCmd.Apply<AllKillRaanaPower>(context, Creature, 1, Creature, null);
        await PowerCmd.Apply<AllKillRaanaTurnEndPower>(context, Creature, 1, Creature, null);
    }

    /// <summary>建立四招循环并保护接力时首次展示的意图。</summary>
    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var s1 = new MoveState("ALL_KILL_RAANA_S1", AttackAndBlock,
            new SingleAttackIntent(S1Damage), new DefendIntent())
        {
            MustPerformOnceBeforeTransitioning = true
        };
        var s2 = new MoveState("ALL_KILL_RAANA_S2", MultiAttack, new MultiAttackIntent(S2Damage, RaanaS2Hits));
        var s3 = new MoveState("ALL_KILL_RAANA_S3", BlockAndCleanse, new DefendIntent(), new BuffIntent());
        var s4 = new MoveState("ALL_KILL_RAANA_S4", AttackAndHeal,
            new SingleAttackIntent(RaanaS4Damage), new HealIntent());
        s1.FollowUpState = s2;
        s2.FollowUpState = s3;
        s3.FollowUpState = s4;
        s4.FollowUpState = s1;
        return new MonsterMoveStateMachine([s1, s2, s3, s4], s1);
    }

    /// <summary>使用原生攻击命令结算单击，然后获得格挡。</summary>
    private async Task AttackAndBlock(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(S1Damage).FromMonster(this).WithAttackerAnim("Attack", 0.3f)
            .WithHitFx("vfx/vfx_attack_blunt").Execute(null);
        await CreatureCmd.GainBlock(Creature, RaanaS1Block, ValueProp.Move, null);
    }

    /// <summary>逐击通过原生攻击命令结算多段伤害。</summary>
    private Task MultiAttack(IReadOnlyList<Creature> targets) =>
        DamageCmd.Attack(S2Damage).WithHitCount(RaanaS2Hits).FromMonster(this)
            .WithAttackerAnim("Attack", 0.3f).WithHitFx("vfx/vfx_attack_blunt").Execute(null);

    /// <summary>获得格挡，然后移除当前的全部减益。</summary>
    private async Task BlockAndCleanse(IReadOnlyList<Creature> targets)
    {
        await CreatureCmd.TriggerAnim(Creature, "Cast", 0.25f);
        await CreatureCmd.GainBlock(Creature, S3Block, ValueProp.Move, null);
        foreach (var debuff in Creature.Powers.Where(power => power.TypeForCurrentAmount == PowerType.Debuff).ToArray())
            await PowerCmd.Remove(debuff);
    }

    /// <summary>按照本次攻击结果实际扣除的总生命治疗自身。</summary>
    private async Task AttackAndHeal(IReadOnlyList<Creature> targets)
    {
        var attack = await DamageCmd.Attack(RaanaS4Damage).FromMonster(this)
            .WithAttackerAnim("Attack", 0.3f).WithHitFx("vfx/vfx_attack_blunt").Execute(null);
        // 本体已将失血截断到目标剩余生命，并把过量伤害单独记录。
        int hpLost = attack.Results.SelectMany(hit => hit).Sum(result => result.UnblockedDamage);
        if (Creature.IsAlive && hpLost > 0)
            await CreatureCmd.Heal(Creature, hpLost);
    }
}
