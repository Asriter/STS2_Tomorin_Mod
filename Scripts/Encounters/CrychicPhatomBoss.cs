using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Dread;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Tomorin_Mod.Dread;
using STS2_Tomorin_Mod.Enemy;
using STS2_Tomorin_Mod.Enemy.Ememies;

namespace STS2_Tomorin_Mod.Encounters;

public class CrychicPhatomBoss : CustomEncounterModel
{
    public CrychicPhatomBoss() : base(RoomType.Boss, true)
    {
    }
    
    protected override bool HasCustomBackground => true;
    public override string CustomBgm => "CrychicPhantomBgm";
    
    public override float GetCameraScaling() => 0.9f;
    // public override Vector2 GetCameraOffset() => Vector2.Down * 60f;

    public override string BossNodePath => "res://STS2_Tomorin_Mod/images/boss_icon/Crychic_Phatom_Boss_Icon";

    public override string? CustomRunHistoryIconPath =>
        "res://STS2_Tomorin_Mod/images/enemy_headIcon/crychic_phatom_headIcon.png";

    public override string? CustomRunHistoryIconOutlinePath =>
        "res://STS2_Tomorin_Mod/images/enemy_headIcon/crychic_phatom_headIcon.png";

    public override MegaSkeletonDataResource? BossNodeSpineResource => null;

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters() =>
    [
        (ModelDb.Monster<CrychicPhatom>().ToMutable(), null)
    ];

    public override DominionModel GetDominion() => ModelDb.Dominion<CrychicDominion>();

    public override IEnumerable<MonsterModel> AllPossibleMonsters =>
    [
        ModelDb.Monster<CrychicPhatom>().ToMutable()
    ];
    
    public override bool IsValidForAct(ActModel act)
    {
        return false;
    }
}
