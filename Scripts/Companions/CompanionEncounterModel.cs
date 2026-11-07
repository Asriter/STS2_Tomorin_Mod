using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Rooms;

namespace STS2_Tomorin_Mod.Companions;

/// <summary>将关卡队友清单接入本体入场预加载；原生 CombatRoom 会等待加载完成后才建立战斗界面。</summary>
public abstract class CompanionEncounterModel(RoomType roomType, bool isBoss = false)
    : CustomEncounterModel(roomType, isBoss), ICompanionEncounter
{
    public abstract CompanionRoster AllowedCompanions { get; }

    public override IEnumerable<string> ExtraAssetPaths => base.ExtraAssetPaths
        .Concat(AllowedCompanions.AssetPaths).Distinct(StringComparer.Ordinal);
}
