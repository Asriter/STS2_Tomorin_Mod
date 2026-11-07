namespace STS2_Tomorin_Mod.Companions;

/// <summary>可由不同关卡脚本选用的资源定义；全局定义本身不会加载资源或授权其他关卡。</summary>
public static class CompanionCatalog
{
    public static CompanionRoster GoodEnding { get; } = new(
    [
        new("good-ending:anon", "res://STS2_Tomorin_Mod/scenes/companions/good_ending_anon.tscn",
            "res://STS2_Tomorin_Mod/sound/sfx/mygo/a-1.wav"),
        new("good-ending:soyo", "res://STS2_Tomorin_Mod/scenes/companions/good_ending_soyo.tscn",
            "res://STS2_Tomorin_Mod/sound/sfx/mygo/s-1.wav"),
        new("good-ending:taki", "res://STS2_Tomorin_Mod/scenes/companions/good_ending_taki.tscn",
            "res://STS2_Tomorin_Mod/sound/sfx/mygo/taki-1.wav"),
        new("good-ending:raana", "res://STS2_Tomorin_Mod/scenes/companions/good_ending_raana.tscn",
            "res://STS2_Tomorin_Mod/sound/sfx/mygo/r-1.mp3")
    ]);
}
