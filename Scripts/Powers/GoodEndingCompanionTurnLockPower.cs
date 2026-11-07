using System.Numerics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2_Tomorin_Mod.Cards;
using STS2_Tomorin_Mod.Relics;

namespace STS2_Tomorin_Mod.Powers;

/// <summary>用层数位集记录尚未打出的召唤牌；每位玩家独立阻止结束回合。</summary>
public sealed class GoodEndingCompanionTurnLockPower : BasePowerModel
{
    public override PowerType Type => PowerType.None;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override bool IsVisibleInternal => false;
    public override bool ShouldPlayVfx => false;
    public override string CustomPackedIconPath => "res://STS2_Tomorin_Mod/images/powers/TomoriFormPower.png";
    public override string? CustomBigIconPath => "res://STS2_Tomorin_Mod/images/powers/big/TomoriFormPower.png";

    [SavedProperty]
    public int MinimumHandCapacity { get; set; }

    /// <summary>仅等待本次会获得的遗物赠卡，已有遗物不会导致等待不存在的新卡。</summary>
    public static int RequiredCardsMask(Player player) =>
        (player.Relics.OfType<GoodEndingAnonGuitar>().Any() ? 0 : 1) |
        (player.Relics.OfType<GoodEndingTakiDrum>().Any() ? 0 : 2) |
        (player.Relics.OfType<GoodEndingRaanaGuitar>().Any() ? 0 : 4) |
        (player.Relics.OfType<GoodEndingSoyoBass>().Any() ? 0 : 8);

    public static bool BlocksEndTurn(Player? player) => player?.Creature.IsAlive == true &&
        player.Creature.CombatState is not null &&
        player.Creature.GetPower<GoodEndingCompanionTurnLockPower>() is { Amount: > 0 };

    /// <summary>预留本次赠卡所需手牌空间；未满手时保持本体容量不变。</summary>
    public void ReserveCompanionCardSlots() => MinimumHandCapacity =
        (Owner.Player?.PlayerCombatState?.Hand.Cards.Count ?? 0) + BitOperations.PopCount((uint)Amount);

    /// <summary>只统计持有者四种原始召唤牌，支援牌、他人的牌和重放不能推进进度。</summary>
    public override async Task AfterCardPlayed(PlayerChoiceContext ctx, CardPlay play)
    {
        if (play.Card.Owner != Owner.Player || play.PlayIndex != 0) return;
        int bit = play.Card switch
        {
            ShiningLightAhead => 1,
            AnswerAhead => 2,
            AsYouWish => 4,
            RainKeepsFalling => 8,
            _ => 0
        };
        if (((int)Amount & bit) != 0)
            await PowerCmd.ModifyAmount(ctx, this, -bit, Owner, null);
    }
}
