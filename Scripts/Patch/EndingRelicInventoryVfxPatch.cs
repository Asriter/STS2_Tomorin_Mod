using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Relics;
using STS2_Tomorin_Mod.Vfx;

namespace STS2_Tomorin_Mod.Patch;

/// <summary>在本地遗物栏用结局特效接管原生获得动画，保留原生命令的发放和记录。</summary>
[HarmonyPatch(typeof(NRelicInventory), nameof(NRelicInventory.AnimateRelic))]
internal static class EndingRelicInventoryVfxPatch
{
    private static readonly Dictionary<RelicModel, Transition> Pending = new(ReferenceEqualityComparer.Instance);

    /// <summary>仅登记本地玩家本次取得的实例；损坏时在旧节点移除前保留原图。</summary>
    internal static Transition? RegisterTransition(Player owner, RelicModel replacement, RelicModel? previous = null)
    {
        if (NonInteractiveMode.IsActive || !LocalContext.IsMe(owner) ||
            NRun.Instance?.GlobalUi?.RelicInventory is not { } inventory ||
            !GodotObject.IsInstanceValid(inventory) || !inventory.IsVisibleInTree()) return null;

        Texture2D? previousTexture = previous is null ? null : FindRelic(inventory, previous)?.Icon?.Texture;
        if (previous is not null && !GodotObject.IsInstanceValid(previousTexture)) return null;

        var transition = new Transition(replacement, previousTexture);
        Pending.Add(replacement, transition);
        return transition;
    }

    internal static Task? GetPlayback(RelicModel relic) => Pending.GetValueOrDefault(relic)?.Playback;

    [HarmonyPrefix]
    private static bool Prefix(NRelicInventory __instance, RelicModel relic)
    {
        if (!Pending.TryGetValue(relic, out var transition) || transition.Playback is not null ||
            FindRelic(__instance, relic) is not { } display ||
            display.Icon is not { } icon || !GodotObject.IsInstanceValid(icon) || !icon.IsVisibleInTree() ||
            icon.Size.X <= 0 || icon.Size.Y <= 0 || icon.Texture is not { } replacement ||
            !GodotObject.IsInstanceValid(replacement)) return true;

        // 原生 Add 预先隐藏了新图标。自定义动画接管后，先恢复这个透明度供节点及其子特效使用。
        Color modulate = icon.Modulate;
        modulate.A = 1;
        icon.Modulate = modulate;
        transition.Playback = Play(display, icon, transition.PreviousTexture, replacement);
        return false;
    }

    private static NRelic? FindRelic(NRelicInventory inventory, RelicModel model) =>
        inventory.RelicNodes.FirstOrDefault(holder => GodotObject.IsInstanceValid(holder) &&
            holder.IsNodeReady() && ReferenceEquals(holder.Relic.Model, model))?.Relic;

    private static async Task Play(NRelic display, TextureRect icon, Texture2D? previous, Texture2D replacement)
    {
        TextureRect outline = display.Outline;
        float? outlineAlpha = null;
        try
        {
            if (GodotObject.IsInstanceValid(outline))
            {
                Color modulate = outline.SelfModulate;
                outlineAlpha = modulate.A;
                modulate.A = 0;
                outline.SelfModulate = modulate;
            }
            await (previous is null
                ? EndingRelicVfx.PlayUpgrade(icon, replacement, replacement)
                : EndingRelicVfx.PlayBreak(icon, previous, replacement));
        }
        catch (Exception exception)
        {
            MainFile.Logger.Error($"Ending relic icon animation failed: {exception}");
        }
        finally
        {
            if (outlineAlpha is { } originalAlpha && GodotObject.IsInstanceValid(outline))
            {
                Color modulate = outline.SelfModulate;
                if (modulate.A == 0)
                {
                    modulate.A = originalAlpha;
                    outline.SelfModulate = modulate;
                }
            }
        }
    }

    internal sealed class Transition(RelicModel replacement, Texture2D? previousTexture) : IDisposable
    {
        internal Texture2D? PreviousTexture { get; } = previousTexture;
        internal Task? Playback { get; set; }

        public void Dispose() => Pending.Remove(replacement);
    }
}
