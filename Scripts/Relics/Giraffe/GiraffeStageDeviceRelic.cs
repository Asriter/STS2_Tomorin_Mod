using MegaCrit.Sts2.Core.Entities.Relics;

namespace STS2_Tomorin_Mod.Relics;

/// <summary>
/// 为长颈鹿先古之民的全部舞台装置提供统一的先古遗物稀有度。
/// </summary>
public abstract class GiraffeStageDeviceRelic : BaseRelicModel
{
    /// <summary>
    /// 舞台装置均属于先古遗物，供百科收录到长颈鹿的先古遗物分类。
    /// </summary>
    public override RelicRarity Rarity => RelicRarity.Ancient;
}
