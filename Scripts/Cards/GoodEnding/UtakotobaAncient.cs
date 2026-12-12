using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using STS2_Tomorin_Mod.CardPools;
using STS2_Tomorin_Mod.Cards.Base;

namespace STS2_Tomorin_Mod.Cards;

/// <summary>真影灯最终致死后生成的先古终结牌；直接击杀，不经过伤害或锁血额度。</summary>
[Pool(typeof(TokenCardPool))]
public sealed class UtakotobaAncient() : BaseCardModel(0, CardType.Attack, CardRarity.Ancient, TargetType.AllEnemies, shouldShowInCardLibrary:false)
{
    // 剧情牌不进入角色随机池，但牌框与能量图标仍使用灯的视觉卡池。
    public override CardPoolModel VisualCardPool => ModelDb.CardPool<TomorinCardPool>();
    public override int MaxUpgradeLevel => 0;
    public override bool CanGetInBattleOrShop => false;
    public override bool CanBeGeneratedInCombat => false;

    public override bool IsInspiration => true;

    protected override Task OnPlay(PlayerChoiceContext ctx, CardPlay play) =>
        CombatState is { } combat
            ? CreatureCmd.Kill(combat.Enemies.Where(enemy => enemy.IsAlive).ToArray(), force: true)
            : Task.CompletedTask;
}
