using STS2_Tomorin_Mod.Powers;

namespace STS2_Tomorin_Mod.Enemy.CardIntents;

/// <summary>真·影灯的玩家长期损失与状态污染估值；其他敌人的默认 Debuff 权重仍为 3。</summary>
public static class TrueShadowRisk
{
    private static readonly IReadOnlyDictionary<string, decimal> Weights = new Dictionary<string, decimal>
    {
        [typeof(TrueShadowDrawPower).FullName!] = 12,
        [typeof(TrueShadowEnergyPower).FullName!] = 15,
        [typeof(TrueShadowDamagePower).FullName!] = 20,
        [typeof(TrueShadowSevenCardsPower).FullName!] = 15,
        [typeof(TrueShadowDrawPower).FullName!] = 6,
        [typeof(TrueShadowEnergyPower).FullName!] = 8,
        [typeof(TrueShadowDamagePower).FullName!] = 10,
        [typeof(TrueShadowHandLimitPower).FullName!] = 6,
        [typeof(TrueShadowLockedHandPower).FullName!] = 8,
        [TrueShadowEffects.MuteCards] = 6,
        [TrueShadowEffects.EchoCards] = 3,
        [TrueShadowEffects.ExhaustReturn] = 3,
        [TrueShadowEffects.HandShuffle] = 6
    };
    public static decimal TargetPowerWeight(string id) => Weights.GetValueOrDefault(id, 3);
}
