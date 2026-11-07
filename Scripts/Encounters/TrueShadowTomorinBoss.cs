using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Tomorin_Mod.Enemy;
using STS2_Tomorin_Mod.Companions;

namespace STS2_Tomorin_Mod.Encounters;

/// <summary>直面未来完整遭遇：先完成普通影灯战斗，再由其真实死亡后的敌人行动转场。</summary>
public sealed class TrueShadowTomorinBoss : CompanionEncounterModel
{
    public const string BossSlot = "Boss";

    // 完整遭遇从普通影灯开始；第二条血使用的队友必须在第一条血入场前就预加载。
    public override CompanionRoster AllowedCompanions => CompanionCatalog.GoodEnding;

    /// <summary>注册仅由 Stage 路由显式选择的完整首领遭遇。</summary>
    public TrueShadowTomorinBoss() : base(RoomType.Boss, true)
    {
    }

    public override string CustomBgm => "ShadowTomorinBgm";
    
    protected override bool HasCustomBackground => true;

    /// <summary>普通影灯与转场替身共用右侧地面站位，供原生 AddCreature 定位整个角色节点。</summary>
    public override bool HasScene => true;

    public override string? CustomScenePath =>
        "res://STS2_Tomorin_Mod/scenes/encounters/true_shadow_tomorin_boss.tscn";

    public override IReadOnlyList<string> Slots => [BossSlot];

    /// <summary>沿用普通影灯的战斗镜头缩放。</summary>
    public override float GetCameraScaling() => 0.9f;

    public override string BossNodePath =>
        "res://STS2_Tomorin_Mod/images/boss_icon/True_Shadow_Tomori_Boss_Icon";

    public override string? CustomRunHistoryIconPath =>
        "res://STS2_Tomorin_Mod/images/enemy_headIcon/true_shadow_tomorin_crossed_blades.png";

    public override string? CustomRunHistoryIconOutlinePath => CustomRunHistoryIconPath;

    public override MegaSkeletonDataResource? BossNodeSpineResource => null;

    /// <summary>只配置本次 mutable 普通影灯入口，完整复用其卡组、阶段和伤害额度。</summary>
    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters()
    {
        ShadowTomorin shadow = (ShadowTomorin)ModelDb.Monster<ShadowTomorin>().ToMutable();
        shadow.EnableFutureEndingTransition();
        return [(shadow, BossSlot)];
    }

    public override IEnumerable<MonsterModel> AllPossibleMonsters =>
        [ModelDb.Monster<ShadowTomorin>(), ModelDb.Monster<TrueShadowTomorin>()];

    /// <summary>只由 Stage 的固定路线显式选择，不进入其他章节的随机 Boss 池。</summary>
    public override bool IsValidForAct(ActModel act) => false;
}
