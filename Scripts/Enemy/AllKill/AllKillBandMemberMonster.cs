using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2_Tomorin_Mod.Encounters;
using STS2_Tomorin_Mod.Powers.EnemyPowers.AllKill;
using STS2_Tomorin_Mod.Relics.AllKill;

namespace STS2_Tomorin_Mod.Enemy.AllKill;

/// <summary>处理四个独立成员的站位、顺位数值、遗物封印和接力入场。</summary>
public abstract class AllKillBandMemberMonster : CustomMonsterModel
{
    /// <summary>提供当前模型的稳定成员身份。</summary>
    public abstract BandMemberKind Kind { get; }

    /// <summary>记录当前战斗中从零开始的登场顺位。</summary>
    public int RelayPosition { get; private set; }

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies,
        AllKillBossBalance.InitialHp(RelayPosition, tough: true),
        AllKillBossBalance.InitialHp(RelayPosition, tough: false));

    public override int MaxInitialHp => MinInitialHp;

    public override string? CustomVisualPath => AllKillBossFactory.GetOriginal(Kind).CustomVisualPath;

    public override string? CustomAttackSfx => AllKillBossFactory.GetOriginal(Kind).CustomAttackSfx;

    public override string? CustomCastSfx => AllKillBossFactory.GetOriginal(Kind).CustomCastSfx;

    public override string? CustomDeathSfx => AllKillBossFactory.GetOriginal(Kind).CustomDeathSfx;

    public override string DeathSfx => AllKillBossFactory.GetOriginal(Kind).DeathSfx;

    public override string? HurtSfx => AllKillBossFactory.GetOriginal(Kind).HurtSfx;

    /// <summary>沿用原成员骨骼的动画触发映射。</summary>
    public override CreatureAnimator GenerateAnimator(MegaSprite controller) =>
        AllKillBossFactory.GetOriginal(Kind).GenerateAnimator(controller);

    /// <summary>读取原生强敌伤害晋升所适用的招式数值。</summary>
    protected static int DeadlyValue(int normal, int deadly) =>
        AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, deadly, normal);

    /// <summary>在模型与 Creature 关联前一次性设置本次登场顺位。</summary>
    internal void SetRelayPosition(int position)
    {
        AssertMutable();
        if ((uint)position >= AllKillBossBalance.MemberCount)
            throw new ArgumentOutOfRangeException(nameof(position));

        RelayPosition = position;
    }

    /// <summary>先准备入场保护、遗物和接力能力，再结算独立成员的开场。</summary>
    public sealed override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        var encounter = CombatState.Encounter as BandAllKillBoss
            ?? throw new InvalidOperationException("皆杀成员必须由车轮战遭遇生成。");
        var player = BandAllKillBoss.RequireSinglePlayer(CombatState.Players);
        var choice = new ThrowingPlayerChoiceContext();

        if (RelayPosition > 0)
            await PowerCmd.Apply<IntangiblePower>(choice, Creature, 1, Creature, null);

        AllKillRelicLifecycle.Seal(player, Kind);
        if (encounter.NextMember(RelayPosition).HasValue)
            await PowerCmd.Apply<AllKillRelayPower>(choice, Creature, 1, Creature, null, silent: true);
        else
            await PowerCmd.Apply<AllKillFinalRelicPower>(choice, Creature, 1, Creature, null, silent: true);

        await PowerCmd.Apply<AllKillOrderDamagePower>(choice, Creature, 1, Creature, null, silent: true);
        await OnMemberAddedToRoom();

        // 本体只在玩家侧 Add 时初始化意图。敌方侧补一次原生准备，首招仍留到下一次行动。
        if (RelayPosition > 0 && Creature.IsAlive && CombatState.CurrentSide == CombatSide.Enemy)
            Creature.PrepareForNextTurn(CombatState.PlayerCreatures);
    }

    /// <summary>安装当前成员的专属机制，并执行该成员的一次性开场效果。</summary>
    protected abstract Task OnMemberAddedToRoom();
}
