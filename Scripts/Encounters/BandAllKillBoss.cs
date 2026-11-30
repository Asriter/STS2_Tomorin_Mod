using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using STS2_Tomorin_Mod.Characters;
using STS2_Tomorin_Mod.Enemy.AllKill;
using STS2_Tomorin_Mod.Relics.AllKill;

namespace STS2_Tomorin_Mod.Encounters;

/// <summary>在同一个 Stage 首领房内，依照玩家遗物栏顺序接力生成四名乐队成员。</summary>
public sealed class BandAllKillBoss : CustomEncounterModel
{
    public const string BossSlot = "Boss";
    internal const string PlayerVisualPath = "res://STS2_Tomorin_Mod/scenes/creature_visuals/all_kill_shadow_tomorin.tscn";

    private IReadOnlyList<BandMemberKind>? _order;

    /// <summary>注册仅用于 Stage 皆杀路线的首领遭遇。</summary>
    public BandAllKillBoss() : base(RoomType.Boss, true)
    {
    }

    public override string CustomBgm => "BandAllKillBgm";

    public override bool HasScene => true;

    protected override string ScenePath =>
        "res://STS2_Tomorin_Mod/scenes/encounters/band_all_kill_boss.tscn";

    public override IReadOnlyList<string> Slots => [BossSlot];

    public override string BossNodePath =>
        "res://STS2_Tomorin_Mod/images/boss_icon/Band_All_Kill_Boss_Icon";

    public override string CustomRunHistoryIconPath => BossNodePath + ".png";

    public override string CustomRunHistoryIconOutlinePath => BossNodePath + "_outline.png";

    public override MegaSkeletonDataResource? BossNodeSpineResource => null;

    /// <summary>复用一结局影灯战的舞台背景。</summary>
    public override BackgroundAssets CustomEncounterBackground(ActModel parentAct, Rng rng) =>
        new(ModelDb.Encounter<ShadowTomorinBoss>().Id.Entry.ToLowerInvariant(), rng);

    /// <summary>提供所有可能的接替模型，供本体模型枚举。</summary>
    public override IEnumerable<MonsterModel> AllPossibleMonsters =>
        BandMemberSelector.FixedOrder.Select(AllKillBossFactory.GetCanonical);

    /// <summary>预加载玩家的影灯外观，以及所有接力成员的骨骼和意图。</summary>
    public override IEnumerable<string> ExtraAssetPaths =>
        AllPossibleMonsters.SelectMany(monster => monster.AssetPaths).Prepend(PlayerVisualPath);

    internal static bool UsesShadowPlayerVisuals(Creature creature) =>
        creature.Player?.Character is Tomorin && creature.CombatState?.Encounter is BandAllKillBoss;

    /// <summary>沿用同尺寸单首领战斗的镜头缩放。</summary>
    public override float GetCameraScaling() => 0.9f;

    /// <summary>仅由 Stage 命运指引显式选择，不加入随机首领候选。</summary>
    public override bool IsValidForAct(ActModel act) => false;

    /// <summary>使用当前房间传入的玩家遗物列表，冻结本场的登场顺序。</summary>
    internal void InitializeOrder(IRunState runState)
    {
        AssertMutable();
        _order ??= ReadRelicOrder(RequireSinglePlayer(runState.Players).Relics);
    }

    /// <summary>按原生遗物栏的列表顺序过滤乐器，包含已损坏但仍属同家族的遗物。</summary>
    private static IReadOnlyList<BandMemberKind> ReadRelicOrder(IReadOnlyList<RelicModel> relics)
    {
        List<BandMemberKind> order = [];
        HashSet<BandMemberKind> seen = [];
        foreach (RelicModel relic in relics)
        {
            if (AllKillRelicLifecycle.GetKind(relic) is not { } kind)
                continue;

            if (!seen.Add(kind))
                throw new InvalidOperationException($"皆杀遭遇的遗物栏包含重复家族：{kind}。");

            order.Add(kind);
        }

        if (order.Count != AllKillBossBalance.MemberCount)
            throw new InvalidOperationException("皆杀遭遇需要完整的四个乐器家族。");

        return order;
    }

    /// <summary>在遗物排序和实际战斗入场时确认单人条件。</summary>
    internal static Player RequireSinglePlayer(IReadOnlyList<Player> players) =>
        players.Count == 1 ? players[0]
            : throw new InvalidOperationException("皆杀遭遇只支持单人战斗。");

    /// <summary>读取当前成员的下一位接替者，末位没有接替者。</summary>
    internal BandMemberKind? NextMember(int position)
    {
        IReadOnlyList<BandMemberKind> order = RequireOrder();
        return position + 1 < order.Count ? order[position + 1] : null;
    }

    /// <summary>按房间传入的 Run 遗物列表生成首位，活战斗和完成房展示共用单一槽位。</summary>
    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters() =>
        [(AllKillBossFactory.Create(RequireOrder()[0], position: 0), BossSlot)];

    /// <summary>确保模型由原生房间生成入口初始化后再使用接力顺序。</summary>
    private IReadOnlyList<BandMemberKind> RequireOrder() => _order
        ?? throw new InvalidOperationException("原生房间生成时尚未初始化皆杀登场顺序。");
}
