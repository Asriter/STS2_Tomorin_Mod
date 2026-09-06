namespace STS2_Tomorin_Mod.Enemy.CardIntents;

/// <summary>一回合伤害额度耗尽后，影灯在 Idle 安全点推进伤害计划的结果。</summary>
public enum ShadowTomorinDamageScheduleResult
{
    None,
    NextTurn,
    PhaseComplete
}

/// <summary>
/// 把一个阶段的总伤害额度尽量均匀地拆到多个玩家回合。
/// 每段额度仍由 EnemyMaxDamageReceivedPower 执行；这里只记录下一段应补充多少额度。
/// </summary>
public sealed class ShadowTomorinDamageSchedule
{
    private IReadOnlyList<decimal> _turnAllowances = [];

    public IReadOnlyList<decimal> TurnAllowances => _turnAllowances;
    public int CurrentTurnIndex { get; private set; }
    public decimal CurrentAllowance => _turnAllowances.Count == 0
        ? throw new InvalidOperationException("影灯阶段伤害计划尚未生成。")
        : _turnAllowances[CurrentTurnIndex];
    public bool IsCurrentTurnFinal =>
        _turnAllowances.Count != 0 && CurrentTurnIndex == _turnAllowances.Count - 1;
    public bool IsCurrentAllowanceDepleted { get; private set; }

    public void Begin(decimal totalAllowance, int turnCount)
    {
        if (totalAllowance <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(totalAllowance));
        }

        if (turnCount < 1 || totalAllowance < turnCount || totalAllowance != decimal.Truncate(totalAllowance))
        {
            throw new ArgumentOutOfRangeException(nameof(turnCount));
        }

        decimal baseAllowance = decimal.Floor(totalAllowance / turnCount);
        int remainder = decimal.ToInt32(totalAllowance - baseAllowance * turnCount);
        _turnAllowances = Array.AsReadOnly(Enumerable.Range(0, turnCount)
            .Select(index => baseAllowance + (index < remainder ? 1m : 0m))
            .ToArray());
        CurrentTurnIndex = 0;
        IsCurrentAllowanceDepleted = false;
    }

    public void MarkDepleted()
    {
        if (_turnAllowances.Count == 0)
        {
            throw new InvalidOperationException("影灯阶段伤害计划尚未生成，不能标记额度耗尽。");
        }

        IsCurrentAllowanceDepleted = true;
    }

    public ShadowTomorinDamageScheduleResult SettleEnemyAction()
    {
        if (!IsCurrentAllowanceDepleted)
        {
            return ShadowTomorinDamageScheduleResult.None;
        }

        IsCurrentAllowanceDepleted = false;
        if (IsCurrentTurnFinal)
        {
            return ShadowTomorinDamageScheduleResult.PhaseComplete;
        }

        CurrentTurnIndex++;
        return ShadowTomorinDamageScheduleResult.NextTurn;
    }
}
