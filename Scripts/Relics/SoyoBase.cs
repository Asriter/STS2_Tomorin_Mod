using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.RelicPools;
using STS2_Tomorin_Mod.Encounters;
using STS2_Tomorin_Mod.Powers;
using STS2_Tomorin_Mod.Relics.AllKill;

namespace STS2_Tomorin_Mod.Relics;

/// <summary>
/// 素世的贝斯
/// 事件遗物：每打出三张技能卡，获得1层心之壁（ATField）。
/// 整场战斗累计计数，可多次触发，皆杀车轮战的素世存活时封印。
/// </summary>
[Pool(typeof(EventRelicPool))]
public class SoyoBase : BaseRelicModel
{
    public override RelicRarity Rarity => RelicRarity.Event;

    protected override IEnumerable<DynamicVar> CanonicalVars => new List<DynamicVar>()
    {
        new PowerVar<AtFieldPower>(1m),
    };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<AtFieldPower>()
    ];

    private int _skillCount = 0;

    /// <summary>
    /// 战斗开始时重置技能计数器
    /// </summary>
    public override Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side == Owner.Creature.Side && combatState.RoundNumber == 1)
        {
            _skillCount = 0;
        }
        return Task.CompletedTask;
    }

    /// <summary>
    /// 封印以外，每张手动技能牌计数一次，累计三张时获得一层心之壁。
    /// </summary>
    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (AllKillRelicLifecycle.IsSuppressed(Owner, BandMemberKind.Soyo)) return;

        if (cardPlay.Card.Owner == Owner && cardPlay.Card.Type == CardType.Skill && !cardPlay.IsAutoPlay)
        {
            _skillCount++;
            if (_skillCount >= 3)
            {
                _skillCount = 0;
                Flash();
                await PowerCmd.Apply<AtFieldPower>(choiceContext, Owner.Creature, DynamicVars["AtFieldPower"].BaseValue,
                    Owner.Creature, null);
            }
        }
    }
}
