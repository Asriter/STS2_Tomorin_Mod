using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using STS2_Tomorin_Mod.Audio;
using STS2_Tomorin_Mod.Enemy;
using STS2_Tomorin_Mod.Powers;
using STS2_Tomorin_Mod.Powers.Dialogue;
using STS2_Tomorin_Mod.Vfx;

namespace STS2_Tomorin_Mod.Commands;

/// <summary>当前战斗实例已完成的替换里程碑；不把局部特效取消误记成剧情完成。</summary>
public enum TrueShadowTransitionPhase
{
    Armed,
    WaitingForEnemyTurn,
    PlayingBreak,
    ReplacementAdded,
    EntranceFinished,
    Completed
}

/// <summary>在旧影灯的原生敌人 Move await 链中完成黑屏换景换敌、独立入场与一次性对话。</summary>
public sealed class TrueShadowTransitionCmd
{
    public TrueShadowTransitionPhase Phase { get; private set; }
    public Creature? Replacement { get; private set; }
    public ScreenBreakFx? Effect { get; private set; }
    public bool DialogueApplied { get; private set; }
    private bool _running;

    /// <summary>死亡回调只登记等待；重复或被阻止的死亡不会重置任何已完成步骤。</summary>
    public bool TryWaitForEnemyTurn()
    {
        if (Phase != TrueShadowTransitionPhase.Armed) return false;
        Phase = TrueShadowTransitionPhase.WaitingForEnemyTurn;
        return true;
    }

    /// <summary>仅从真实死亡后的敌人行动执行；换敌前局部取消重试，换敌后在同一行动补完。</summary>
    public async Task RunAsync(Creature owner)
    {
        if (_running || Phase is TrueShadowTransitionPhase.Armed or TrueShadowTransitionPhase.Completed ||
            !owner.IsDead || owner.CombatState?.CurrentSide != CombatSide.Enemy) return;
        ICombatState combat = owner.CombatState;
        CombatId? combatId = CombatManager.Instance.CurrentCombatId;
        NCombatRoom room = NCombatRoom.Instance ??
                           throw new InvalidOperationException("真影灯转场需要已挂载的战斗房间。");
        SceneTree tree = room.GetTree();
        using CancellationTokenSource lifetime = new();
        room.TreeExiting += CancelLifetime;
        _running = true;
        try
        {
            EnsureLive();
            if (Replacement is null)
            {
                // 原版 PlayAsync 会复用 Active，必须先完整等完外部演出再启动自己的实例。
                while (ScreenBreakFx.Active is { } previous)
                {
                    try
                    {
                        await ObserveAsync(previous.Completion);
                    }
                    catch (OperationCanceledException) when (!lifetime.IsCancellationRequested &&
                                                             previous.Completion.IsCanceled)
                    {
                        EnsureLive();
                    }
                }

                Phase = TrueShadowTransitionPhase.PlayingBreak;
                Task playback = ScreenBreakFx.PlayAsync(room, lifetime.Token);
                CustomAudioController.StopMusic();

                Effect = ScreenBreakFx.Active ??
                         throw new InvalidOperationException("破屏启动后缺少本次表现实例。");
                try
                {
                    while (Effect.Phase != ScreenBreakFx.PlaybackPhase.Blackout)
                    {
                        EnsureLive();
                        if (playback.IsCompleted)
                        {
                            await playback;
                            throw new InvalidOperationException("破屏完成前没有到达 Blackout。");
                        }

                        await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                    }

                    EnsureLive();
                    // Escape/尺寸变化可能在 Blackout 内取消并释放遮罩；取消任务不可再作为黑屏换敌依据。
                    if (playback.IsCompleted)
                    {
                        await playback;
                        throw new InvalidOperationException("Blackout 换敌前本次破屏已经结束。");
                    }
                }
                catch (OperationCanceledException) when (!lifetime.IsCancellationRequested && playback.IsCanceled)
                {
                    EnsureLive();
                    Phase = TrueShadowTransitionPhase.WaitingForEnemyTurn;
                    return;
                }

                // 两张背景随遭遇场景预加载；只在本次破屏仍有效的全黑阶段切换，恢复时直接显露星空。
                Sprite2D previousBackground = room.Background.GetNode<Sprite2D>("ShadowTomorinRoom");
                Sprite2D nextBackground = room.Background.GetNode<Sprite2D>("TrueShadowTomorinRoom");
                previousBackground.Hide();
                nextBackground.Show();
                TrueShadowTomorin boss = (TrueShadowTomorin)ModelDb.Monster<TrueShadowTomorin>().ToMutable();
                boss.ConfigureStoryEntrance();
                Replacement = combat.CreateCreature(boss, CombatSide.Enemy, owner.SlotName);
                // Add 在首个 await 前挂载新模型和视觉；此调用必须发生在观察到的本次 Blackout 内。
                Task addition = CreatureCmd.Add(Replacement);
                owner.GetCreatureNode()?.Hide();
                await ObserveAsync(addition);
                Phase = TrueShadowTransitionPhase.ReplacementAdded;
                try
                {
                    await ObserveAsync(playback);
                }
                catch (OperationCanceledException) when (!lifetime.IsCancellationRequested && playback.IsCanceled)
                {
                    EnsureLive();
                    // 已换敌不能释放原生行动；不把已取消的特效 token 传给后续入场和对话。
                }
            }

            EnsureLive();
            TrueShadowTomorin replacementBoss = (TrueShadowTomorin)Replacement!.Monster!;
            if (Phase < TrueShadowTransitionPhase.EntranceFinished)
            {
                await ObserveAsync(replacementBoss.PlayEntranceAsync(lifetime.Token));
                Phase = TrueShadowTransitionPhase.EntranceFinished;
            }

            if (!DialogueApplied)
            {
                await ObserveAsync(DialoguePowerCmd.ApplyOnce<ShadowTomoriDialoguePower>(
                    new ThrowingPlayerChoiceContext(), Replacement, Replacement));
                DialogueApplied = true;
            }

            EnsureLive();
            Phase = TrueShadowTransitionPhase.Completed;
            ((ShadowTomorin)owner.Monster!).CompleteFutureEndingTransition();
            if (owner.GetCreatureNode() is { } oldNode)
            {
                oldNode.Hide();
                room.RemoveCreatureNode(oldNode);
                oldNode.QueueFree();
            }

            CombatManager.Instance.RemoveCreature(owner);
            await PowerCmd.Remove<ShadowTomorinFutureTransitionPower>(owner);
            // 不提前清空 owner.CombatState：原版 PerformMove 还需写入行动历史并移除逻辑尸体。
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
        {
            // 真正退出战斗只清理本次表现与等待，不生成替身、不重试、不提交剧情完成。
            if (ReferenceEquals(ScreenBreakFx.Active, Effect)) ScreenBreakFx.CancelCurrent();
        }
        finally
        {
            if (GodotObject.IsInstanceValid(room)) room.TreeExiting -= CancelLifetime;
            _running = false;
        }

        /// <summary>场景退出使用独立战斗寿命取消，局部特效取消不能触发它。</summary>
        void CancelLifetime() => lifetime.Cancel();

        /// <summary>在每个表现帧核对房间和 CombatId，拒绝恢复到下一场战斗。</summary>
        void EnsureLive()
        {
            if (!GodotObject.IsInstanceValid(room) || !room.IsInsideTree() ||
                !ReferenceEquals(NCombatRoom.Instance, room) ||
                !ReferenceEquals(owner.CombatState, combat) ||
                !CombatManager.Instance.IsInProgress || CombatManager.Instance.IsAboutToLose ||
                CombatManager.Instance.CurrentCombatId != combatId)
                lifetime.Cancel();
            lifetime.Token.ThrowIfCancellationRequested();
        }

        /// <summary>主线程逐帧等待原生命令任务，同时及时观察战斗退出；保留原任务异常。</summary>
        async Task ObserveAsync(Task task)
        {
            while (!task.IsCompleted)
            {
                EnsureLive();
                await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            }

            EnsureLive();
            await task;
        }
    }
}