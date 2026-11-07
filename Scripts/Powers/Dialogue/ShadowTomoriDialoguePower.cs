using STS2_Tomorin_Mod.Dialogue;

namespace STS2_Tomorin_Mod.Powers.Dialogue;

/// <summary>
/// 影灯真结局战斗对话，由影灯持有，在第一回合敌方回合施加。
/// 文稿第 n 回合：玩家侧为 2n-3，敌方侧为 2n-2；第一回合敌方为 0。
/// 前置灯的反驳（t-1）及影灯一、二、三段由前置演出负责。
/// </summary>
public class ShadowTomoriDialoguePower : BaseTurnDialoguePower
{
    private const string TextPrefix = "STS2_TOMORIN_MOD-SHADOW_TOMORI_DIALOGUE_POWER.";

    // 时长按现有录音长度加 0.75 秒配置，至少 4 秒；播放时不读取媒体长度。
    protected override IReadOnlyList<DialogueTurnBlock> DialogueScript =>
    [
        // 第一回合：敌人。
        new(0,
        [
            Shadow(1, 6.03),
            Shadow(2, 11.23)
        ]),
        // 第二回合：玩家 / 敌人。
        new(1, [Tomori(2, 9.57)]),
        new(2,
        [
            Shadow(3, 8.81),
            Shadow(4, 15.17),
            Shadow(5, 9.17)
        ]),
        // 第三回合：影灯也会在玩家回合发言，不能按说话人推断调度阵营。
        new(3,
        [
            Shadow(6, 4.05),
            Shadow(7, 4),
            Tomori(3, 7.01)
        ]),
        new(4, [Shadow(8, 10.65)]),
        // 第四回合。
        new(5,
        [
            Tomori(4, 7.61),
            Shadow(9, 9.77),
            Tomori(5, 7.33)
        ]),
        new(6, [Shadow(10, 4)]),
        // 第五回合。
        new(7,
        [
            Tomori(6, 10.17),
            Tomori(7, 10.17),
            Tomori(8, 11.01),
            Tomori(9, 11.01),
            Tomori(10, 12.93),
            Tomori(11, 12.93),
            Tomori(12, 15.29),
        ]),
        new(8, [Shadow(11, 4.57)]),
        // 第六回合：敌方回合（10）只有战斗演出，没有台词。
        new(9,
        [
            Tomori(13, 6.53),
            Tomori(14, 6.17),
            Shadow(12, 11.65)
        ]),
        // 第七回合：切换bgm
        new(11,
        [
            new DialogueBgmInstruction("詩超絆"),
        ]),
        new(12,
        [
            Shadow(13, 7.97),
            Shadow(14, 4.47)
        ])
    ];

    private static DialogueLineDefinition Shadow(int number, double seconds) =>
        Line(DialogueSpeaker.Self, $"shadow_{number}", $"shadow/shadow-{number}.wav", seconds);

    private static DialogueLineDefinition Tomori(int number, double seconds) =>
        PlayerSide($"tomori_{number}", $"tomori/t-{number}.wav", seconds);

    private static DialogueLineDefinition PlayerSide(string key, string voice, double seconds) =>
        Line(DialogueSpeaker.AllPlayers, key, voice, seconds);

    private static DialogueLineDefinition Line(DialogueSpeaker speaker, string key, string voice, double seconds) =>
        new(speaker, new DialogueTextId("powers", TextPrefix + key), voice, seconds, AnimationTrigger: null);
}
