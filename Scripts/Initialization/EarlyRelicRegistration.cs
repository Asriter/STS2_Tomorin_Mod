using System.Reflection;
using BaseLib.Patches.Content;
using BaseLib.Utils;
using Godot;
using MegaCrit.Sts2.Core.Models;

namespace STS2_Tomorin_Mod.Initialization;

/// <summary>在 Android 兼容层构造模型前登记遗物类型，避免事件遗物池先于构造阶段关闭注册。</summary>
internal static class EarlyRelicRegistration
{
    /// <summary>桌面平台直接返回，继续沿用 BaseLib 在遗物构造时登记内容的原有流程。</summary>
    internal static void RegisterForAndroid()
    {
        if (OS.GetName() != "Android")
            return;

        // 这里只登记 Type；模型实例与池内容仍由游戏在 ModelDb 初始化时创建和解析。
        Type[] relicTypes = typeof(MainFile).Assembly.GetTypes()
            .Where(type => !type.IsAbstract &&
                !type.ContainsGenericParameters &&
                typeof(RelicModel).IsAssignableFrom(type) &&
                type.GetCustomAttribute<PoolAttribute>() != null)
            .OrderBy(type => type.FullName, StringComparer.Ordinal)
            .ToArray();

        foreach (Type relicType in relicTypes)
        {
            try
            {
                CustomContentDictionary.AddModel(relicType);
            }
            catch (Exception exception)
            {
                // BaseLib 在入池前已标记类型；失败后必须终止初始化，不能在本进程中重试。
                throw new InvalidOperationException(
                    $"[Android] Failed to pre-register relic {relicType.FullName} " +
                    $"in pool {relicType.GetCustomAttribute<PoolAttribute>()!.PoolType.FullName}.",
                    exception);
            }
        }

        MainFile.Logger.Info($"[Android] Pre-registered {relicTypes.Length} relic types before model construction.");
    }
}
