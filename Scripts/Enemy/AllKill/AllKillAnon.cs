using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Tomorin_Mod.Cards.Status;
using STS2_Tomorin_Mod.Encounters;
using STS2_Tomorin_Mod.Powers.EnemyPowers.AllKill;
using static STS2_Tomorin_Mod.Enemy.AllKill.AllKillBossBalance;

namespace STS2_Tomorin_Mod.Enemy.AllKill;

/// <summary>皆杀爱音，以聚焦和孤立干扰当回合的手牌。</summary>
public sealed class AllKillAnon : AllKillBandMemberMonster
{
    public override BandMemberKind Kind => BandMemberKind.Anon;

    private static int S1Damage => DeadlyValue(AnonS1Damage, AnonS1DeadlyDamage);
    private static int S2Block => DeadlyValue(AnonS2Block, AnonS2DeadlyBlock);

    /// <summary>安装爱音每回合选出聚焦牌的能力。</summary>
    protected override Task OnMemberAddedToRoom() =>
        PowerCmd.Apply<AllKillAnonPower>(new ThrowingPlayerChoiceContext(), Creature, 1, Creature, null);

    /// <summary>建立三招循环并保护接力时首次展示的意图。</summary>
    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var s1 = new MoveState("ALL_KILL_ANON_S1", AttackAndMill, new SingleAttackIntent(S1Damage))
        {
            MustPerformOnceBeforeTransitioning = true
        };
        var s2 = new MoveState("ALL_KILL_ANON_S2", BlockAndStrengthen, new DefendIntent(), new BuffIntent());
        var s3 = new MoveState("ALL_KILL_ANON_S3", AttackAndListen,
            new MultiAttackIntent(AnonS3Damage, AnonS3Hits), new BuffIntent());
        s1.FollowUpState = s2;
        s2.FollowUpState = s3;
        s3.FollowUpState = s1;
        return new MonsterMoveStateMachine([s1, s2, s3], s1);
    }

    /// <summary>先攻击，再将玩家当前抽牌堆顶的牌送入弃牌堆。</summary>
    private async Task AttackAndMill(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(S1Damage).FromMonster(this).WithAttackerAnim("Attack", 0.3f)
            .WithHitFx("vfx/vfx_attack_blunt").Execute(null);
        var player = CombatState.Players.Single();
        if (player.Creature.IsAlive)
            await AllKillAnonPower.MoveDrawTopToDiscard(player, AnonS1Mill);
    }

    /// <summary>获得格挡，再按玩家此时手中的孤立牌获得力量。</summary>
    private async Task BlockAndStrengthen(IReadOnlyList<Creature> targets)
    {
        await CreatureCmd.TriggerAnim(Creature, "Cast", 0.25f);
        await CreatureCmd.GainBlock(Creature, S2Block, ValueProp.Move, null);
        var hand = CombatState.Players.Single().PlayerCombatState?.Hand;
        int isolated = hand?.Cards.Count(card => card is Isolated) ?? 0;
        if (isolated > 0)
            await PowerCmd.Apply<StrengthPower>(new ThrowingPlayerChoiceContext(), Creature,
                isolated * AnonS2StrengthPerIsolated, Creature, null);
    }

    /// <summary>连续攻击后开启洗牌监听，直到下一次玩家回合结束。</summary>
    private async Task AttackAndListen(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(AnonS3Damage).WithHitCount(AnonS3Hits).FromMonster(this)
            .WithAttackerAnim("Attack", 0.3f).WithHitFx("vfx/vfx_attack_blunt").Execute(null);
        if (Creature.IsAlive)
            await PowerCmd.Apply<AllKillAnonShufflePower>(new ThrowingPlayerChoiceContext(), Creature, 1, Creature, null);
    }
}
