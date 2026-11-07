namespace Godot
{
    /// <summary>提供补丁所需的最小 Godot 对象有效性查询。</summary>
    public static class GodotObject
    {
        /// <summary>判断测试节点是否仍有效。</summary>
        public static bool IsInstanceValid(object? instance) => instance is not null && instance is not Node { IsValid: false };
    }

    /// <summary>暴露生产补丁读取的队列删除与场景树状态。</summary>
    public class Node
    {
        /// <summary>表示测试节点是否仍有效。</summary>
        public bool IsValid { get; set; } = true;
        /// <summary>表示测试节点是否已排队删除。</summary>
        public bool QueuedForDeletion { get; set; }
        /// <summary>表示测试节点是否处于场景树中。</summary>
        public bool InsideTree { get; set; } = true;
        /// <summary>读取测试节点的队列删除状态。</summary>
        public bool IsQueuedForDeletion() => QueuedForDeletion;
        /// <summary>读取测试节点的场景树状态。</summary>
        public bool IsInsideTree() => InsideTree;
    }
}

namespace MegaCrit.Sts2.Core.Entities.Creatures
{
    /// <summary>承载当前剧情能力集合的游戏角色测试替身。</summary>
    public sealed class Creature
    {
        /// <summary>公开由输入补丁查询的剧情能力集合。</summary>
        public List<STS2_Tomorin_Mod.Powers.Dialogue.BaseTurnDialoguePower> Powers { get; } = [];
    }
}

namespace MegaCrit.Sts2.Core.Models
{
    using MegaCrit.Sts2.Core.Entities.Creatures;

    /// <summary>记录生产手动出牌入口是否执行原生排队副作用。</summary>
    public sealed class CardModel
    {
        /// <summary>记录原生出牌方法执行次数。</summary>
        public int EnqueueCount { get; private set; }
        /// <summary>执行带可观测副作用的原生手动出牌入口。</summary>
        public bool TryManualPlay(Creature target) { EnqueueCount++; return true; }
    }

    /// <summary>记录生产手动用药入口是否执行动作入队副作用。</summary>
    public sealed class PotionModel
    {
        /// <summary>记录原生药水动作入队次数。</summary>
        public int EnqueueCount { get; private set; }
        /// <summary>执行带可观测副作用的原生药水入口。</summary>
        public void EnqueueManualUse(Creature target) => EnqueueCount++;
    }
}

namespace MegaCrit.Sts2.Core.Nodes.Combat
{
    /// <summary>记录原生手牌动作许可查询是否进入原方法。</summary>
    public sealed class NPlayerHand
    {
        /// <summary>记录原生许可查询次数。</summary>
        public int QueryCount { get; private set; }
        /// <summary>执行原生手牌许可查询。</summary>
        public bool AreCardActionsAllowed() { QueryCount++; return true; }
    }
}

namespace MegaCrit.Sts2.Core.Nodes.Potions
{
    /// <summary>记录药水界面是否启动了目标选择流程。</summary>
    public sealed class NPotionHolder
    {
        /// <summary>记录原生目标选择启动次数。</summary>
        public int UseCount { get; private set; }
        /// <summary>执行原生药水目标选择入口。</summary>
        public Task UsePotion() { UseCount++; return Task.CompletedTask; }
    }
}

namespace MegaCrit.Sts2.Core.Nodes.Rooms
{
    using Godot;
    using MegaCrit.Sts2.Core.Entities.Creatures;

    /// <summary>提供生命周期补丁使用的房间实例和角色节点快照。</summary>
    public sealed class NCombatRoom : Node
    {
        /// <summary>提供保存清理补丁读取的当前房间实例。</summary>
        public static NCombatRoom? Instance { get; set; }
        /// <summary>暴露当前房间持有的角色场景节点。</summary>
        public List<NCreature> CreatureNodes { get; } = [];
        /// <summary>记录原生房间退树入口调用次数。</summary>
        public int ExitTreeCount { get; private set; }
        /// <summary>执行可观测的原生房间退树入口。</summary>
        public void _ExitTree() => ExitTreeCount++;
    }

    /// <summary>映射房间角色节点至其实体和剧情能力。</summary>
    public sealed class NCreature : Node
    {
        /// <summary>保存该节点代表的角色实体。</summary>
        public Creature Entity { get; init; } = new();
    }

    /// <summary>记录原生结束回合按钮是否提交了动作。</summary>
    public sealed class NEndTurnButton
    {
        /// <summary>记录结束回合动作入队次数。</summary>
        public int EnqueueCount { get; private set; }
        /// <summary>执行普通结束回合入口。</summary>
        public void CallReleaseLogic() => EnqueueCount++;
        /// <summary>执行新手引导结束回合入口。</summary>
        public void SecretEndTurnLogicViaFtue() => EnqueueCount++;
    }
}

namespace MegaCrit.Sts2.Core.Runs
{
    /// <summary>暴露保存退出时由生产补丁拦截的清理入口。</summary>
    public sealed class RunManager
    {
        /// <summary>记录原生清理方法本体执行次数。</summary>
        public int CleanupCount { get; private set; }
        /// <summary>执行原生保存退出清理方法。</summary>
        public void CleanUp() => CleanupCount++;
    }
}

namespace STS2_Tomorin_Mod.Powers.Dialogue
{
    /// <summary>为输入与退出补丁提供可观测播放状态的剧情能力替身。</summary>
    public sealed class BaseTurnDialoguePower
    {
        /// <summary>公开能力当前是否处于演出状态。</summary>
        public bool IsPlaying { get; set; }
        /// <summary>记录房间退出补丁是否取消能力。</summary>
        public bool WasCancelledForCombatExit { get; private set; }
        /// <summary>记录局部取消调用次数。</summary>
        public int CombatExitCancelCount { get; private set; }
        /// <summary>模拟生产局部取消入口并结束演出。</summary>
        public void CancelForCombatExit()
        {
            CombatExitCancelCount++;
            WasCancelledForCombatExit = true;
            IsPlaying = false;
        }
    }
}
