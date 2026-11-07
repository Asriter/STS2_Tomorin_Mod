using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using STS2_Tomorin_Mod.Relics;

namespace STS2_Tomorin_Mod.GameActions;

/// <summary>沿用 Temari 耳机的原生同步动作；按发送者、遗物索引与个人回合绑定请求。</summary>
public sealed class ActivateGoodEndingGuitarAction(Player player, int relicIndex, int turnNumber) : GameAction
{
    public override ulong OwnerId => player.NetId;
    public override GameActionType ActionType => GameActionType.CombatPlayPhaseOnly;

    /// <summary>无效请求不产生效果；合法效果使用本动作的玩家选择上下文。</summary>
    protected override async Task ExecuteAction()
    {
        if (player.PlayerCombatState?.TurnNumber != turnNumber || relicIndex < 0 || relicIndex >= player.Relics.Count ||
            player.Relics[relicIndex] is not GoodEndingAnonGuitar relic) return;
        await relic.Activate(new GameActionPlayerChoiceContext(this), turnNumber);
    }

    /// <summary>交给本体 ActionTypes 发现和序列化，兼容联机与回放。</summary>
    public override INetAction ToNetAction() => new NetActivateGoodEndingGuitarAction
        { RelicIndex = relicIndex, TurnNumber = turnNumber };
}

/// <summary>仅传输遗物索引和回合编号，不接受客户端指定随机生成结果。</summary>
public struct NetActivateGoodEndingGuitarAction : INetAction
{
    public int RelicIndex;
    public int TurnNumber;

    /// <summary>由网络层提供发送者，不能操作其他玩家的遗物。</summary>
    public GameAction ToGameAction(Player player) => new ActivateGoodEndingGuitarAction(player, RelicIndex, TurnNumber);

    /// <summary>按固定字段顺序写入原生动作包。</summary>
    public void Serialize(PacketWriter writer) { writer.WriteInt(RelicIndex); writer.WriteInt(TurnNumber); }

    /// <summary>按相同顺序还原请求，合法性由动作执行时复验。</summary>
    public void Deserialize(PacketReader reader) { RelicIndex = reader.ReadInt(); TurnNumber = reader.ReadInt(); }
}
