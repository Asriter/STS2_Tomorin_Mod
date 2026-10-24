using BaseLib.Config;
using Godot;

namespace STS2_Tomorin_Mod;

[ConfigHoverTipsByDefault]
internal class TomorinModConfig : SimpleModConfig
{
    public static bool UseModBgm { get; set; } = true;
    public static bool LoadModBoss  { get; set; }  = false;
    // 仅在 LoadModBoss 开启时生效：保留原版 Boss，将 Mod Boss 加入候选池。
    public static bool RandomLoadModBoss { get; set; } = false;
}
