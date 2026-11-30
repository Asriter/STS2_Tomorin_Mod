namespace STS2_Tomorin_Mod.Enemy.AllKill;

/// <summary>保存皆杀车轮战的顺位参数与各成员招式配置。</summary>
public static partial class AllKillBossBalance
{
    private static readonly (int Hp, decimal DamageMultiplier)[] Order =
        [(600, 1m), (720, 1.10m), (860, 1.20m), (1000, 1.25m)];

    public const int ToughEnemyBonusHp = 100;

    /// <summary>取得车轮战所需的成员家族数。</summary>
    public static int MemberCount => Order.Length;

    /// <summary>取得指定顺位原有生命和强悍敌人的生命加成。</summary>
    public static int InitialHp(int position, bool tough) =>
        Order[position].Hp + (tough ? ToughEnemyBonusHp : 0);

    /// <summary>取得指定顺位用于原生攻击伤害链的乘数。</summary>
    public static decimal DamageMultiplier(int position) => Order[position].DamageMultiplier;
}
