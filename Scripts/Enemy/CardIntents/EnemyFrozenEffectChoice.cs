namespace STS2_Tomorin_Mod.Enemy.CardIntents;

/// <summary>只在准备阶段选择一个效果；投影、执行及重连复用其冻结程序标识。</summary>
public sealed class EnemyRandomChoiceEffect : IEnemyCardEffectNode
{
    public EnemyRandomChoiceEffect(string id, params IEnemyCardEffectNode[] choices)
    {
        if (choices.Length == 0 || choices.Select(x => x.ProgramId).Distinct().Count() != choices.Length)
            throw new ArgumentException("随机效果必须有非空且唯一的候选程序。");
        Choices = Array.AsReadOnly(choices);
        ProgramId = id + ":" + string.Join(";", choices.Select(x => x.ProgramId));
    }
    public string ProgramId { get; }
    public IReadOnlyList<IEnemyCardEffectNode> Choices { get; }
    public void Simulate(EnemyCardSimulationContext context) => throw new InvalidOperationException("随机效果尚未冻结。");
    public Task ExecuteAsync(EnemyCardExecutionContext context) => throw new InvalidOperationException("随机效果尚未冻结。");
}

public static class EnemyFrozenEffects
{
    public static IEnumerable<string> Freeze(IEnumerable<IEnemyCardEffectNode> effects, IEnemyCardRandomSource random) =>
        effects.Select(effect => effect is EnemyRandomChoiceEffect choice
            ? choice.Choices[random.NextIndex(choice.Choices.Count)].ProgramId : effect.ProgramId);

    public static IReadOnlyList<IEnemyCardEffectNode> Resolve(IReadOnlyList<IEnemyCardEffectNode> effects,
        IReadOnlyList<string> ids)
    {
        if (effects.Count != ids.Count) throw new InvalidOperationException("冻结效果数量与定义不一致。");
        return effects.Select((effect, index) => effect is EnemyRandomChoiceEffect choice
            ? choice.Choices.SingleOrDefault(x => x.ProgramId == ids[index]) ??
              throw new InvalidOperationException("冻结随机分支不是合法选项。")
            : effect.ProgramId == ids[index] ? effect :
              throw new InvalidOperationException("冻结效果程序与定义不一致。")).ToArray();
    }
}

/// <summary>独立于作词结果，生成一个全新卡牌实例到弃牌堆。</summary>
public sealed record EnemyGenerateDiscardCardEffect(string ProgramId, EnemyCardId CardId) : IEnemyCardEffectNode
{
    public void Simulate(EnemyCardSimulationContext context) { }
    public Task ExecuteAsync(EnemyCardExecutionContext context) => Task.CompletedTask;
}
