using STS2_Tomorin_Mod.Dialogue;

namespace STS2_Tomorin_Mod.Powers.Dialogue;

/// <summary>由敌人持有的对话演示：获得时双方交谈，首次阵营交换后敌人再次发言。</summary>
public class DemoTurnDialoguePower : BaseTurnDialoguePower
{
    /// <summary>仅按交换回合权的次数配置：获得时双方交谈，首次交换后敌人回应。</summary>
    protected override IReadOnlyList<DialogueTurnBlock> DialogueScript =>
    [
        new(0,
        [
            new(DialogueSpeaker.AllPlayers,
                new DialogueTextId("powers", "STS2_TOMORIN_MOD-DEMO_TURN_DIALOGUE_POWER.line1"),
                VoiceId: null, PauseSeconds: 8, AnimationTrigger: null),
            new(DialogueSpeaker.AllPlayers,
                new DialogueTextId("powers", "STS2_TOMORIN_MOD-DEMO_TURN_DIALOGUE_POWER.line2"),
                VoiceId: null, PauseSeconds: 8, AnimationTrigger: null),
            new(DialogueSpeaker.Self,
                new DialogueTextId("powers", "STS2_TOMORIN_MOD-DEMO_TURN_DIALOGUE_POWER.enemy_line1"),
                VoiceId: null, PauseSeconds: 8, AnimationTrigger: null)
        ]),
        new(1,
        [
            new(DialogueSpeaker.Self,
                new DialogueTextId("powers", "STS2_TOMORIN_MOD-DEMO_TURN_DIALOGUE_POWER.enemy_line2"),
                VoiceId: null, PauseSeconds: 8, AnimationTrigger: null)
        ])
    ];
}
