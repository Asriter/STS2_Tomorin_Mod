using Godot;

namespace MegaCrit.Sts2.Core.Combat
{
    /// <summary>为探针提供与游戏阵营枚举同名的最小测试类型。</summary>
    public enum CombatSide { Player, Enemy }

    /// <summary>为真实对话实现提供纯测试用战斗容器。</summary>
    public interface ICombatState
    {
        List<PlayerStub> Players { get; }
        List<MegaCrit.Sts2.Core.Entities.Creatures.Creature> Creatures { get; }
    }

    /// <summary>保存玩家角色以供生产对话筛选有效说话者。</summary>
    public sealed class PlayerStub(MegaCrit.Sts2.Core.Entities.Creatures.Creature creature)
    {
        public MegaCrit.Sts2.Core.Entities.Creatures.Creature Creature { get; } = creature;
    }

    /// <summary>模拟战斗是否处于生产对话允许的生命周期。</summary>
    public sealed class CombatManager
    {
        public static CombatManager Instance { get; } = new();
        public bool IsInProgress { get; set; } = true;
        public bool IsStarting { get; set; }
    }
}

namespace MegaCrit.Sts2.Core.ControllerInput
{
    /// <summary>提供供真实 Godot 输入事件查询的测试动作名。</summary>
    public static class MegaInput
    {
        public static StringName pauseAndBack = "ui_cancel";
        public static StringName back = "ui_cancel";
    }
}

namespace MegaCrit.Sts2.Core.Entities.Creatures
{
    /// <summary>保留生产角色引用形状并允许探针验证原生动作请求。</summary>
    public sealed class Creature
    {
        public MegaCrit.Sts2.Core.Combat.ICombatState? CombatState { get; set; }
        public bool IsAlive { get; set; } = true;
        public List<STS2_Tomorin_Mod.Powers.Dialogue.BaseTurnDialoguePower> Powers { get; } = [];
    }
}

namespace MegaCrit.Sts2.Core.Localization
{
    /// <summary>将生产本地化入口转发到探针可控的真实 Resolver 输入。</summary>
    public sealed class LocString(string text)
    {
        public static Func<string, string, LocString?> Lookup { get; set; } = (_, _) => null;
        public static LocString? GetIfExists(string table, string key) => Lookup(table, key);
        public string GetFormattedText() => text;
    }
}

namespace MegaCrit.Sts2.Core.Logging
{
    /// <summary>收集生产对话解析器发出的缺失文本诊断。</summary>
    public static class Log
    {
        public static readonly List<string> Errors = [];
        public static readonly List<string> Warnings = [];
        public static void Error(string message) => Errors.Add(message);
        public static void Warn(string message) => Warnings.Add(message);
    }
}

namespace MegaCrit.Sts2.Core.Models
{
    using MegaCrit.Sts2.Core.Entities.Creatures;

    /// <summary>提供 Harmony 属性补丁验证用且带入队副作用的卡牌入口。</summary>
    public sealed class CardModel
    {
        public int EnqueueCount { get; private set; }
        public bool TryManualPlay(Creature target) { EnqueueCount++; return true; }
    }

    /// <summary>提供 Harmony 属性补丁验证用且带入队副作用的药水入口。</summary>
    public sealed class PotionModel
    {
        public int EnqueueCount { get; private set; }
        public void EnqueueManualUse(Creature target) => EnqueueCount++;
    }
}

namespace MegaCrit.Sts2.Core.Nodes
{
    /// <summary>提供生产代码读取的当前全局游戏界面节点。</summary>
    public static class NRun
    {
        public static RunStub? Instance { get; set; }
    }

    /// <summary>保存真实场景树中的全局游戏界面引用。</summary>
    public sealed class RunStub
    {
        public MegaCrit.Sts2.Core.Nodes.CommonUi.NGlobalUi GlobalUi { get; set; } = null!;
    }
}

namespace MegaCrit.Sts2.Core.Nodes.CommonUi
{
    using MegaCrit.Sts2.Core.Nodes.Screens;
    using MegaCrit.Sts2.Core.Nodes.Screens.Capstones;

    /// <summary>提供可在场景树中真实排序和命中的游戏界面根节点。</summary>
    public partial class NGlobalUi : Control
    {
        public NCapstoneContainer CapstoneContainer { get; set; } = null!;
        public NRunSubmenuStack SubmenuStack { get; set; } = null!;
        public TopBarStub TopBar { get; set; } = null!;
    }

    /// <summary>提供真实 Godot 确认框容器及可观测的当前弹窗引用。</summary>
    public partial class NModalContainer : Control
    {
        public static NModalContainer? Instance { get; set; }
        public Node? OpenModal { get; set; }
    }

    /// <summary>提供生产层级代码查询的原生顶栏暂停按钮。</summary>
    public sealed class TopBarStub
    {
        public NPauseButton Pause { get; set; } = null!;
    }

    /// <summary>映射游戏暂停按钮状态属性到真实 Godot 按钮的 Disabled 状态。</summary>
    public partial class NPauseButton : Button
    {
        public bool IsEnabled => !Disabled;
    }
}

namespace MegaCrit.Sts2.Core.Nodes.Combat
{
    using MegaCrit.Sts2.Core.Entities.Creatures;

    /// <summary>生产持有者使用的测试角色场景节点。</summary>
    public partial class NCreature : Control
    {
        public Creature Entity { get; set; } = null!;
        public string? LastAnimation { get; private set; }
        public int AnimationTriggerCount { get; private set; }
        public void SetAnimationTrigger(string trigger)
        {
            LastAnimation = trigger;
            AnimationTriggerCount++;
        }
    }

    /// <summary>模拟生产手牌动作允许性查询并记录调用次数。</summary>
    public sealed class NPlayerHand
    {
        public int QueryCount { get; private set; }
        public bool AreCardActionsAllowed() { QueryCount++; return true; }
    }
}

namespace MegaCrit.Sts2.Core.Nodes.Potions
{
    /// <summary>模拟生产药水界面并记录开始目标选择的次数。</summary>
    public sealed class NPotionHolder
    {
        public int UseCount { get; private set; }
        public Task UsePotion() { UseCount++; return Task.CompletedTask; }
    }
}

namespace MegaCrit.Sts2.Core.Nodes.Rooms
{
    using MegaCrit.Sts2.Core.Entities.Creatures;
    using MegaCrit.Sts2.Core.Nodes.Combat;

    /// <summary>提供真实 Godot 节点树及角色到节点的映射。</summary>
    public partial class NCombatRoom : Control
    {
        public static NCombatRoom? Instance { get; set; }
        public List<NCreature> CreatureNodes { get; } = [];
        public NCreature? GetCreatureNode(Creature creature)
            => CreatureNodes.FirstOrDefault(node => ReferenceEquals(node.Entity, creature));
        public override void _ExitTree() => base._ExitTree();
    }

    /// <summary>模拟原生结束回合入口并记录动作入队副作用。</summary>
    public sealed class NEndTurnButton
    {
        public int EnqueueCount { get; private set; }
        public void CallReleaseLogic() => EnqueueCount++;
        public void SecretEndTurnLogicViaFtue() => EnqueueCount++;
    }
}

namespace MegaCrit.Sts2.Core.Runs
{
    /// <summary>提供 Harmony 保存退出补丁的可观测原生清理入口。</summary>
    public sealed class RunManager
    {
        public int CleanupCount { get; private set; }
        public void CleanUp() => CleanupCount++;
    }
}

namespace MegaCrit.Sts2.Core.Nodes.Screens
{
    /// <summary>模拟原生菜单栈并暴露生产订阅的变化事件。</summary>
    public partial class NRunSubmenuStack : Control
    {
        public NRunSubmenuStack Stack => this;
        private Action? _stackModified;
        public int AddedCount { get; private set; }
        public int RemovedCount { get; private set; }
        public event Action? StackModified
        {
            add { AddedCount++; _stackModified += value; }
            remove { RemovedCount++; _stackModified -= value; }
        }
        public void NotifyModified() => _stackModified?.Invoke();
    }
}

namespace MegaCrit.Sts2.Core.Nodes.Screens.Capstones
{
    /// <summary>模拟 capstone 菜单容器并允许探针切换当前菜单屏幕。</summary>
    public partial class NCapstoneContainer : Control
    {
        private Action? _changed;
        public int AddedCount { get; private set; }
        public int RemovedCount { get; private set; }
        public event Action? Changed
        {
            add { AddedCount++; _changed += value; }
            remove { RemovedCount++; _changed -= value; }
        }
        public Control? CurrentCapstoneScreen { get; set; }
        public void NotifyChanged() => _changed?.Invoke();
    }
}

namespace MegaCrit.Sts2.Core.Nodes.Vfx
{
    using MegaCrit.Sts2.Core.Entities.Creatures;

    /// <summary>以真实 Godot 控件代替素材气泡，并记录 Resolver 的输出文本。</summary>
    public partial class NSpeechBubbleVfx : Control
    {
        public static readonly List<NSpeechBubbleVfx> Created = [];
        public string Text { get; private set; } = "";
        public static NSpeechBubbleVfx? Create(string text, Creature speaker, double hold)
        {
            var bubble = new NSpeechBubbleVfx { Text = text, MouseFilter = MouseFilterEnum.Pass };
            Created.Add(bubble);
            return bubble;
        }
    }
}

namespace STS2_Tomorin_Mod.Powers.Dialogue
{
    /// <summary>为 Harmony 演出态判断提供与游戏能力同名的播放状态 stub。</summary>
    public sealed class BaseTurnDialoguePower
    {
        public bool IsPlaying { get; set; }
        public bool WasCancelledForCombatExit { get; private set; }
        public int CombatExitCancelCount { get; private set; }
        /// <summary>记录生产生命周期补丁调用并结束本地播放状态。</summary>
        public void CancelForCombatExit()
        {
            CombatExitCancelCount++;
            WasCancelledForCombatExit = true;
            IsPlaying = false;
        }
    }
}

namespace STS2_Tomorin_Mod.Audio
{
    /// <summary>记录生产 Overlay 要求播放和停止的可选语音命令。</summary>
    public static class CustomAudioController
    {
        public static readonly SfxPlayer CustomSfxPlayer = new();
        public static int PlayCount { get; private set; }
        public static bool TryPlaySfx(string id) { PlayCount++; return true; }
        public static readonly List<string> BgmRequests = [];
        public static string? CurrentBgm { get; private set; }
        /// <summary>模拟生产音乐停止入口，保留对话切换音乐的状态观察。</summary>
        public static void StopMusic() => CurrentBgm = null;
        public static bool TryPlayEncounterMusic(string id)
        {
            BgmRequests.Add(id);
            if (id == "missing") return false;
            if (id == "broken") throw new InvalidOperationException("Cannot load track.");
            CurrentBgm = id;
            return true;
        }
    }

    /// <summary>提供生产清理代码调用的共享播放器停止入口。</summary>
    public sealed class SfxPlayer
    {
        public int StopCount { get; private set; }
        public void Stop() => StopCount++;
    }
}
