namespace STS2_Tomorin_Mod.Enemy;

/// <summary>真影灯剧情攻击的唯一数值来源；意图与原生命令必须读取同一不可变配置。</summary>
public sealed record TrueShadowStoryConfig(
    decimal MultiAttackDamage = 99m,
    int MultiAttackHitCount = 9,
    decimal BufferAttackDamage = 99999m,
    int BufferStacks = 1,
    int MinimumHp = 1)
{
    public static TrueShadowStoryConfig Default { get; } = new();

    /// <summary>在入房前拒绝无效配置，避免意图生成后才发现攻击无法执行。</summary>
    public void Validate()
    {
        if (MultiAttackDamage < 0m || BufferAttackDamage < 0m)
            throw new ArgumentOutOfRangeException(nameof(MultiAttackDamage), "剧情基础伤害不能为负数。");
        if (MultiAttackDamage > int.MaxValue || BufferAttackDamage > int.MaxValue ||
            MultiAttackDamage != decimal.Truncate(MultiAttackDamage) ||
            BufferAttackDamage != decimal.Truncate(BufferAttackDamage))
            throw new ArgumentOutOfRangeException(nameof(MultiAttackDamage), "原生意图要求基础伤害为 Int32 范围内的整数。");
        if (MultiAttackHitCount < 1 || BufferStacks < 1 || MinimumHp < 1)
            throw new ArgumentOutOfRangeException(nameof(MultiAttackHitCount), "剧情命中数、缓冲层数及生命下限必须为正数。");
    }
}
