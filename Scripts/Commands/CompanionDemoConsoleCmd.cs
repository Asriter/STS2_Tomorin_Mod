using MegaCrit.Sts2.Core.DevConsole;
using MegaCrit.Sts2.Core.DevConsole.ConsoleCommands;
using MegaCrit.Sts2.Core.Entities.Players;
using STS2_Tomorin_Mod.Companions;

namespace STS2_Tomorin_Mod.Commands;

/// <summary>本地验收入口，由本体控制台扫描发现，不改战斗初始化或正式剧情。</summary>
public sealed class CompanionDemoConsoleCmd : AbstractConsoleCmd
{
    public const string DemoScenePath = "res://STS2_Tomorin_Mod/scenes/companions/anon_companion.tscn";
    private const string DemoId = "tomorin-companion-demo";
    public override string CmdName => "tomorin_companion";
    public override string Args => "[summon|anim <name> [loop]|say <text>|dismiss]";
    public override string Description => "召唤纯视觉队友，测试场景站位、动画及原生对话气泡。";
    public override bool IsNetworked => false;
    public override bool DebugOnly => false;

    public override CmdResult Process(Player? issuingPlayer, string[] args)
    {
        if (issuingPlayer is null) return new CmdResult(false, "请进入战斗后使用。");
        string action = args.Length == 0 ? "summon" : args[0];
        if (action == "summon" && args.Length <= 1)
        {
            var definition = (issuingPlayer.Creature.CombatState?.Encounter as ICompanionEncounter)
                ?.AllowedCompanions.Definitions.FirstOrDefault();
            if (definition is null) return new CmdResult(false, "当前遭遇未配置可召唤队友；请先在关卡脚本声明名单。");
            var summoned = CompanionCmd.Summon(issuingPlayer, definition.ScenePath, DemoId);
            if (summoned is null) return new CmdResult(false, "当前没有可用战斗节点，或队友资源尚未完成预加载。");
            summoned.PlayAnimation("idle_loop", loop: true);
            summoned.Say("我会陪在你身边。");
            return new CmdResult(true, $"已召唤 {definition.Id}；站位读取队友场景根节点 Position。");
        }
        var companion = CompanionCmd.Find(issuingPlayer, DemoId);
        if (companion is null) return new CmdResult(false, "请先执行 tomorin_companion summon。");
        if (action == "dismiss" && args.Length == 1)
        {
            companion.Dismiss();
            return new CmdResult(true, "已移除队友。");
        }
        if (action == "say" && args.Length >= 2)
        {
            companion.Say(string.Join(" ", args.Skip(1)));
            return new CmdResult(true, "已显示原生气泡。");
        }
        if (action == "anim" && args.Length is 2 or 3 && (args.Length == 2 || args[2] == "loop"))
            return new CmdResult(companion.PlayAnimation(args[1], args.Length == 3), "已请求动画；失败表示动画不存在。");
        return new CmdResult(false, "用法：tomorin_companion " + Args);
    }
}
