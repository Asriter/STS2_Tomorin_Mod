namespace STS2_Tomorin_Mod.Enemy.CardIntents;

/// <summary>候选素材不足，要求重建纯事务；不是可公开的执行截断。</summary>
internal sealed class EnemyMaterialSupplyRequiredException : Exception { }

/// <summary>素材补足重试重放已有随机选择，不让同一候选因补足再次抽奖。</summary>
internal sealed class EnemyPlanningReplayRandom(IEnemyCardRandomSource source) : IEnemyCardRandomSource
{
    private readonly List<(int Bound, int Value)> _choices = [];
    private int _position;
    public void Rewind() => _position = 0;
    public int NextIndex(int count)
    {
        if (_position < _choices.Count)
        {
            (int bound, int value) = _choices[_position++];
            if (bound != count)
                throw new InvalidOperationException("素材补足重试改变了已冻结的随机选择范围。");
            return value;
        }
        int result = source.NextIndex(count);
        _choices.Add((count, result));
        _position++;
        return result;
    }
}
