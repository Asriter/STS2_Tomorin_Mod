using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.RelicPools;
using STS2_Tomorin_Mod.Encounters;
using STS2_Tomorin_Mod.Relics.AllKill;

namespace STS2_Tomorin_Mod.Relics;

/// <summary>
/// 立希的鼓
/// 事件遗物：每场战斗打出的第五张牌会被额外打出一次。
/// 只计算玩家手动打出的牌（不含 auto-play）。
/// 通过 ModifyCardPlayCount 实现额外打出。
/// 皆杀车轮战的立希存活时封印。
/// </summary>
[Pool(typeof(EventRelicPool))]
public class TakiDrum : BaseRelicModel
{
    public override RelicRarity Rarity => RelicRarity.Event;

    private int _cardPlayCount = 0;

    public override bool ShowCounter => true;
    public override int DisplayAmount => _cardPlayCount;

    /// <summary>
    /// 每场战斗开始时重置计数器，保留已封印的显示状态。
    /// </summary>
    public override Task BeforeCombatStart()
    {
        _cardPlayCount = 0;
        if (!AllKillRelicLifecycle.IsSuppressed(Owner, BandMemberKind.Taki)) UpdateDisplay();
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    /// <summary>
    /// 触发前累计手动出牌结算（含重放），封印时暂停计数。
    /// </summary>
    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (_cardPlayCount < 5 && CountsCardPlay(cardPlay, Owner) &&
            !AllKillRelicLifecycle.IsSuppressed(Owner, BandMemberKind.Taki))
        {
            _cardPlayCount++;
            UpdateDisplay();
            InvokeDisplayAmountChanged();
            if (_cardPlayCount == 5)
            {
                Flash();
            }
        }
        return Task.CompletedTask;
    }

    /// <summary>
    /// 当第5张牌打出且遗物未封印时，令其额外打出一次。
    /// 注意：ModifyCardPlayCount 在打出前被调用，此时 _cardPlayCount 还未+1（在 AfterCardPlayed 后才+1）
    /// 因此这里判断 _cardPlayCount == 4（即将打出第5张）
    /// </summary>
    public override int ModifyCardPlayCount(CardModel card, Creature? target, int playCount)
    {
        if (card.Owner == Owner && _cardPlayCount == 4 &&
            !AllKillRelicLifecycle.IsSuppressed(Owner, BandMemberKind.Taki))
        {
            return playCount + 1;
        }
        return playCount;
    }

    /// <summary>共享手动出牌判定，每个独立结算均计数，自动出牌及其重放均忽略。</summary>
    public static bool CountsCardPlay(CardPlay cardPlay, Player owner) =>
        cardPlay.Card.Owner == owner && !cardPlay.IsAutoPlay;
    
    private void UpdateDisplay()
    {
        if (_cardPlayCount < 4)
            Status = RelicStatus.Normal;
        else if (_cardPlayCount == 4)
            Status = RelicStatus.Active;
        else
        {
            Status = RelicStatus.Disabled;
        }
    }
}
