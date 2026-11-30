# Tomorin Mod Decks, Builds, and Bosses

[简体中文](%E7%81%AFmod.md) · [Installation and build instructions](README.en.md)

This guide covers Tomorin Mod v0.5.0 for *Slay the Spire 2*. Card names follow the in-game English localization. Boss numbers are for base difficulty, with Tough Enemies HP in parentheses. The builds below can be mixed and matched according to the resources your deck produces and uses.

## 1. Tomorin's deck mechanics

Tomori Takamatsu (Tomorin) starts with **75 HP and 99 Gold**. Her starting deck has **5 Strikes, 4 Defends, and 1 Hitoshizuku**. Her starter relic, **Ordinary Pencil**, draws 2 cards after the first successful Compose in each combat. Hitoshizuku Exhausts 1 Attack to create **Step Forward with the Rain**, a two-hit Attack. Even a starter Strike can pay for it.

### Compose, Inspiration, and Epiphany

1. **Compose** Exhausts the specified number and types of cards from your hand. The Compose card itself cannot pay for its own requirements. You need enough materials to play the card manually. After a successful Compose, the source card also Exhausts and triggers effects that reward Compose with card draw, Energy, or Heart Wall. Other effects on the source card, such as attacks or card draw, resolve in that card's own order.
2. **Tokens and Replay.** The game searches your hand, draw pile, and discard pile, in that order, for an existing token with the same name and upgrade state. A matching token stays where it is and gains 1 Replay. Otherwise, a new token enters your hand and inherits the source card's upgrade state. Retrieval cards can bring back tokens from the Exhaust pile.
3. **Inspiration** resolves a card's own effect for free when it Exhausts. This can happen through Compose, other deliberate Exhaust effects, or eligible automatic Exhaust effects. The game chooses a random valid target if one is required. An Inspiration card can pay for Compose and resolve its own effect in the same play.
4. **Epiphany** lets a card in your hand stand in for any type of Compose material. An Unplayable Status with Retain, **Star Stone**, is a common source. A card can have both Inspiration and Epiphany.

| Compose card | Materials from hand | Token or effect |
| --- | --- | --- |
| Hitoshizuku | 1 Attack | Step Forward with the Rain hits one enemy twice. |
| Mayoiuta | 1 Attack | We Call Out from Here hits all enemies five times. Mayoiuta also applies Vulnerable to all enemies. |
| I Want to Be Your God | 1 Skill | A Song That Saves Others gives living allies Block and Heart Wall in multiplayer. The source card draws cards and gives Heart Wall. |
| Tanebi | 2 Attacks | Song Becomes a Light lets you choose a card from your Exhaust pile and return it to your hand. |
| Nameless Manuscript → Song of Becoming Human → Haruhikage | 1 Attack, then 2 Skills, then 2 Statuses | The Precious One Who Blooms with Pride hits one enemy ten times, then puts a Nameless Manuscript into your discard pile. |
| Shiori | 1 Status | The Ordinary and the Taken-for-Granted lets you choose a collectible. It returns to your hand when Exhausted. |
| Senzaihyoumei | 1 Status | Live On with This Song is an X-cost, single-target multi-hit Attack. It hits twice as many times if your Exhaust pile contains at least 5 distinct cards. |
| Utakotoba | 3 Statuses | Singing Our Song hits all enemies and draws cards based on how many materials you have spent on Compose this combat. The source card carries over your remaining Energy and starts an extra turn. |
| Silhouette Dance | 1 Status | =Eternal Future puts copies of future Compose source cards into your discard pile. |
| Hekiten Bansou | 1 Status | Walk Beside You attacks one enemy. Hekiten Bansou also puts a copy of itself into your hand. |
| Fierce Solitude Onslaught | 1 Skill | Cracked Heart increases how much Heart Wall you gain each time. The source card retrieves a card from your discard pile. |

**Singing Our Song** counts the cards spent as **Compose materials**. Each material adds one hit for 5 damage to all enemies and one card drawn. The upgrade adds five hits and leaves the draw count tied to materials spent. Each play lowers its cost by 1 for the rest of combat. **Unknown Tomorrow** counts **all cards Exhausted this turn**, including Compose source cards and cards Exhausted by other effects, to determine how many times it attacks at random.

### Heart Wall

- **Keeping Block.** When Block refreshes, you can keep up to your current Heart Wall in existing Block. Duck and Cover also grants Block based on Heart Wall at the start of your turn.
- **Reflecting damage.** When an eligible attack hits, each hit reflects damage equal to your current Heart Wall. Name of Tears increases the reflected damage by 50%. When blockable damage gets through your Block, you lose Heart Wall equal to the unblocked damage. Scratched Notebook prevents that loss for the turn.
- **Decay and spending.** Heart Wall normally halves, rounded down, at the start of its owner's side's turn. Former Home prevents this decay. Sing with All Your Might scales its damage with Heart Wall. I Want to Become Human spends all of it for Strength that turn, which pairs well with multi-hit attacks.

### Collectibles

Collectibles are Status cards acquired during combat. Oh, Right, Fleeting Moment, and Why Play Haruhikage? give random collectibles. Pill Bug and Hope Founded on Tone give specific ones. The first five collectibles below typically trigger Inspiration when Exhausted. Star Stone pays for Compose. Collectibles also serve as Status materials for cards such as AT Field and Reproduction.

| Collectible | Use |
| --- | --- |
| Cold Black Tea | Apply 2 Weak and 2 Constricted to all enemies. |
| Leftover Parfait | Return 1 random card from the Exhaust pile. Exhausting it also heals you when you have Raana's Guitar. |
| Crumpled Page | Draw 2 cards. |
| Late-Night Canned Coffee | Gain Energy. |
| Scratched Notebook | Gain Block and prevent damage from reducing your Heart Wall this turn. |
| Star Stone | Unplayable, Retain, and can stand in for any Compose material. Recruit Bandmates, Whale Out, and O God, Start Up! can all generate it. |

**Poetry and Song** first Exhausts collectibles in your hand, draw pile, and discard pile. It then grants Dexterity and Heart Wall based on the number of collectibles **actually in the Exhaust pile** at that point. Previously Exhausted collectibles count. Retrieved collectibles count according to where they end up during resolution.

[Tomorin](Scripts/Characters/Tomorin.cs) · [Compose](Scripts/Commands/ComposeCmd.cs) · [Inspiration](Scripts/Patch/HookAfterCardExhaustedPatch.cs) · [Heart Wall](Scripts/Powers/AtFieldPower.cs) · [Poetry and Song](Scripts/Cards/PoetryOrLyrics.cs) · [English card text](STS2_Tomorin_Mod/localization/eng/cards.json)

## 2. Deck builds

| Build | Core cards and how they work | Deckbuilding considerations |
| --- | --- | --- |
| **Attack Compose and multi-hit burst** | Hitoshizuku handles single targets. After an Ancient relic swaps it for Mayoiuta, you can apply Vulnerable before following up with five hits across all enemies. Spend starter Attacks or Star Stones and amplify each hit with Replay, Strength, and Vulnerable. | Keep enough Attacks or Star Stones to pay for Compose. Consider material density before removing Strikes. |
| **Skill Compose and Heart Wall** | Build the Wall of the Heart, I Want to Be Your God, Rain, and Adayume build Heart Wall. Duck and Cover, Former Home, and Cracked Heart help sustain it. Deal steady damage through reflection and Sing with All Your Might, or use I Want to Become Human before a multi-hit burst. | Scratched Notebook and Block protect your Heart Wall. Converting it to temporary Strength spends your defensive reserve. |
| **Collectibles and Inspiration** | Oh, Right, Pill Bug, Hope Founded on Tone, and Radiant Warrior Form keep generating collectibles. Compose, AT Field, and Reproduction turn those Statuses into Energy, card draw, Block, or retrieval. Poetry and Song turns Exhausted collectibles into Dexterity and Heart Wall. | A deck heavy on collectibles needs enough ways to Exhaust them to keep its draws and hand usable. |
| **Exhaust retrieval, draw, and Energy** | Tanebi retrieves key cards. Cat's Den Studio refunds Energy after Compose, and Guided Heartbeat grants Block for each card Exhausted. Silhouette Dance and Ideas Pour Forth supply more Compose cards. Penguin Flying Kick and Unknown Tomorrow reward repeated Compose or Exhaust plays. | Choose what to retrieve based on the materials, draws, and Energy you have left. Repeatedly retrieving key cards can extend a Compose chain. |
| **Long Compose chains and finishers** | Nameless Manuscript trades Attacks, Skills, and Statuses for a ten-hit finisher, then returns the first card in the chain to the discard pile. Utakotoba and Senzaihyoumei offer independent finishers based on total materials spent or distinct cards in the Exhaust pile. | The manuscript chain needs several types of material. Utakotoba needs time to build up Compose materials spent, while Senzaihyoumei needs Energy for its X-cost token. |

The four regular instrument relics can round out these builds. Anon's Guitar gives collectibles at the start of combat. Taki's Drums replay the fifth card played each combat. Soyo's Bass grants Heart Wall for every three Skills played. Raana's Guitar heals you when you Exhaust Leftover Parfait. In multiplayer, Wishing You Happiness gives the team Energy, Let's Get Lost Together gives the team Intangible, and A Song That Saves Others gives allies Block and Heart Wall.

## 3. Boss pools and the hidden Stage

`LoadModBoss` enables mod bosses in the first three acts and defaults to off. When enabled, `RandomLoadModBoss` determines whether mod bosses join the vanilla candidate pools or use the mod's own pool for the corresponding act.

| Act model | Bosses |
| --- | --- |
| Underdocks | Anon Chihaya |
| Overgrowth | Taki Shiina |
| Hive | Soyo Nagasaki and Raana Kaname |
| Glory | Phantom of Crychic and Oblivionis, whose hidden form is Full Power Oblivionis |
| Stage, the hidden fourth act | Shadow Tomori, the consecutive Shadow Tomori and True Shadow Tomori fight, or Band Relay |

**Entering Stage** requires defeating Full Power Oblivionis in the current run and having one player hold at least two different intact instrument relics. The game checks eligibility after Glory rewards. Daily runs are excluded. The fixed route goes through The Giraffe → Stage Supplies → a two-member band elite encounter → merchant → Fate's Guidance → rest site → boss. The elite fight prioritizes band members you have yet to encounter and puts one on each side. Defeated members can award their instruments to players who do not already have them.

**Fate's Guidance** offers three routes. **“Reunite the band.”** leads to Shadow Tomori and the **Reprise** ending. **“Face the future.”** leads to the consecutive Shadow Tomori and True Shadow Tomori fight and the **Toward the Future, Still Lost** ending. **“Massacre them all.”** leads to Band Relay and the **Eternal Star** ending. The latter two options require a solo run as Tomori Takamatsu, all four intact instruments in the current run, and a previous **Reprise** victory on the current save profile.

[Boss pools](Scripts/Patch/ActModelBossPatch.cs) · [Stage eligibility](Scripts/Stage/StageEligibility.cs) · [Fixed route](Scripts/Stage/StageRouteDefinition.cs) · [Fate's Guidance](Scripts/Events/FateGuidance.cs) · [Ending requirements](Scripts/Stage/StageFutureEndingEligibility.cs)

## 4. Bosses in the first three acts

### Anon Chihaya

- **210 (221) HP.** Her first move prepares her Escape effect and puts Rejection into the players' draw piles. Her regular cycle is 5×3 → 18 damage → 20 Block and another Rejection. Holding Rejection at the end of your turn gives you Weak and Frail.
- The first time her HP reaches zero, Anon enters her escape phase with infinite HP. Her escape counter starts at 3 per player, and she puts “I Need You!”, “Come Play Guitar!”, and “Let's Perform Together!” into the hand, discard pile, and draw pile, respectively. Playing any of them removes 1 stack. Exhausting “Let's Perform Together!” also removes a stack.
- Anon then adds 5 Dazed, makes players draw 2 fewer cards next turn, and attempts to escape. Reduce the counter to zero to defeat her and earn Anon's Guitar.

### Taki Shiina

- **500 (560) HP**, shared across three phases. The first two phases have damage caps of **210 and 200**, or **235 and 225** with Tough Enemies. Once a cap is reached, further damage is blocked until Taki takes her transition action.
- Taki opens by giving herself 2 Vulnerable. Each living player can choose one reinforcement per phase. In phase one, choose a Rare card from your class or three Colorless cards. Generated cards cost 0 that turn. Phase two offers extra Energy, draw, or Block. Phase three offers an Exhaust-triggered double-damage effect, temporary Strength from Heart Wall plus protection against its decay by half, or combat-long Inspiration for cards currently in the four combat piles.
- In phase one, she cycles through 16 damage with Weak, 3×5, and 12×2. Phase two alternates 5×5 with Wounds and 23 Block with Strength. Phase three repeats 10×5 and prevents players' HP from dropping below 1. She escapes once all surviving players reach 1 HP. Defeat her first to earn Taki's Drums.

### Soyo Nagasaki

- **400 (430) HP.** She switches between Masked State and True State. While her Masked State damage reduction is active, she takes 25% of the usual HP loss. Her moves cycle through Block with Weak and Constricted, a two-hit attack, and healing with Strength.
- At the start of each player turn in Masked State, Soyo gains 1 Mask Crack and assigns a team request. In solo play, the requirements are to play 3 Attacks, play 3 Skills, play 4 cards, or end the turn with 4 cards in hand. They scale with player count. Success grants temporary Strength, temporary Dexterity, Energy, or draw on the next turn, respectively, and adds 2 Mask Cracks. The corresponding penalties for failure are Weak, Frail, 3 unblockable damage, or Vulnerable.
- Above 6 Mask Cracks, she enters True State immediately and loses the mask's damage reduction. She alternates between one hit with Wounds and a multi-hit attack based on her Mask Cracks, losing 2 stacks with each action. If the count is 6 or lower at the start of the player turn, she returns to Masked State.
- Three cards have one-time interactions. The Precious One Who Blooms with Pride sets Mask Cracks to 7 and Stuns her. I'll Do Anything applies debuffs and completes the current request. Singing Our Song clears Mask Cracks and the mask's damage reduction. Defeat Soyo to earn Soyo's Bass.

### Raana Kaname

- **395 (425) HP.** By default, or if the team holds Matcha Parfait, she uses her stronger opening and gains Rising Mood, which grants 1 Strength at the end of each enemy turn. If the team holds Empty Parfait and lacks Matcha Parfait, she opens asleep with 18 Block, then deals less damage temporarily due to Unwell.
- Her main cycle is one hit → four hits with Block → remove her removable debuffs, heal for each type removed, and give each player two Leftover Parfaits → use a finisher based on Interest. In solo play, the displayed thresholds are around 18 and 30 and increase with player count. Low Interest gives one hit with Weak, mid Interest gives one hit with Vulnerable, and high Interest gives three hits with Strength. Interest starts accumulating again after the finisher.
- Played cards raise Interest according to rarity, and ordinary Exhaust effects also raise it. Exhausting Leftover Parfait lowers Interest by 2 and retrieves an Exhausted card. Defeat Raana to earn Raana's Guitar.

### Phantom of Crychic

- **500 (550) HP.** The opening move applies Crychic Memory and its card counter. The subsequent cycle is 15 damage, 8×3 with 1 Memories of the Past, and 50 healing plus 30 Block with 2 Memories of the Past.
- Crychic Memory advances before the draw, every five cards played by each player, and when Memories of the Past takes effect. Its seven stages are **take 10 damage at turn end, give Exhaust to cards in hand and newly drawn cards, halve damage taken, lose 1 extra Energy after each card played, give enemies 1 Strength and 5 Dexterity at turn end, deal 50% more damage, and forcibly end the turn**.
- After the first HP bar is depleted, the revival action sets the new HP to `500 + 20 × total Crychic Memory stacks × player count`, then clears the players' memories and counters. All cards in the discard pile and all non-Statuses in the Exhaust pile return to the draw pile. The returned cards cycle through five Memory Vortex afflictions that cause extra Energy loss, add Ethereal and Exhaust, make you discard two extra cards, reduce next turn's draw by one, or deal 6 damage after the card is played.
- After reviving, the Phantom applies 99 Vulnerable to both sides, then cycles through 24 damage, 8×4, and 20 damage with 55 Block.

### Oblivionis and Ave Mujica

- **Oblivionis has 600 (640) HP** and fights alongside Doloris, Mortis, Timoris, and Amoris. Play Position Zero to choose the center. The center is the main damage target and uses its own moves. The other members gain Intangible and provide support. If the center dies, a surviving member takes its place. Defeating a member reduces Oblivionis's maximum HP by 150 and grants their blessing to every player.

| Member | Defense | Blessing on defeat |
| --- | --- | --- |
| Doloris | Starts with 100% damage reduction. Every time the team's extra draws reach the number of players, the reduction drops by 10 percentage points. It resets at the start of the enemy turn. | Each player draws 1 extra card at the start of their turn. |
| Mortis | Halves damage from Attack cards and doubles damage from other sources. | Each player gains 5 Thorns on defeat and 10 Block at the start of each turn. |
| Timoris | Can take damage at most `3 × player count` times per round. Halves damage from sources other than cards. | Each player's first card of the turn deals 50% more damage. |
| Amoris | Caps damage at 10 per hit. Halves damage from sources other than cards. | Each player's third Attack each turn refunds 1 Energy. |

- **Regular phase two.** Defeat at least one member before depleting Oblivionis's HP. Any remaining members retreat and the center mechanic ends. On her revival move, her maximum HP increases by 500 and she heals to full. Players Exhaust a random card from hand at the end of their turn. Her moves cycle through 14 damage with Weak and Vulnerable → 30 damage and 1 fewer card drawn next turn → 10×3, Block based on the team's Exhaust pile sizes, and Strength.
- **Full Power Oblivionis.** Deplete Oblivionis's HP while all four members are alive. The other members retreat and her hidden **1,000 HP** form takes over. At the start of the fight and of each player-side turn, she selects one member's passive. When a player plays cards of the same type consecutively, she gains 5 Block. She cycles through 20 damage with 3 Pressure, 15×3, and 50 damage with 3 Strength. Defeating this form records the victory needed for Stage.

These bosses also register effects for the base game's Dread system. Anon reduces the opening draw by 1. Taki gives both sides 3 Strength on entry. Soyo reduces damage taken by enemies by 25%. Raana takes 10 Gold on each player's eighth card play of the turn and can take their balance below zero. Crychic gives all enemies 5 Heart Wall at the start of the enemy turn. Oblivionis assigns each enemy entering combat a random, weaker version of a member passive.

[Anon](Scripts/Enemy/Anon.cs) · [Taki](Scripts/Enemy/Taki.cs) · [Soyo](Scripts/Enemy/Soyo.cs) · [Raana](Scripts/Enemy/Raana.cs) · [Crychic](Scripts/Enemy/CrychicPhatom.cs) · [Oblivionis](Scripts/Enemy/Oblivionis.cs) · [Center rules](Scripts/Powers/EnemyPowers/OblivionisPowers/CenterPositionManagerPower.cs) · [Dread rules](Scripts/Dread/BossDominions.cs)

## 5. Stage bosses

### Shadow Tomori

Shadow Tomori has **2,000 base HP** and her own enemy deck, Exhaust pile, and collectible inventory. Her intents show the planned cards one by one, including Compose tokens played immediately or held until the next enemy turn and the materials and collectibles she uses. Enemy cards have their own effect definitions. Her Hitoshizuku token, for example, can be played immediately within the same action.

| Phase | Damage allowance | What to expect |
| --- | --- | --- |
| P1 | 360, split into 180 + 180 | The first two enemy actions focus on building up powers. She uses effects such as Rain, Adayume, Guided Heartbeat, Duck and Cover, Name of Tears, and Former Home, with collectibles and Heart Wall for defense. |
| P2 | 721, split into 361 + 360 | She uses AT Field, Poetry and Song, and defensive Compose cards alongside immediate multi-hit attacks from Hitoshizuku. She locks in the round's collectibles while planning and gains at least 10 net Heart Wall each enemy turn. The planned damage range is 30–50. |
| P3 | 919, split into 307 + 306 + 306 | She adds 7 Star Stones upon entry and continues reserving collectibles for each round. Mayoiuta, Senzaihyoumei, the Nameless Manuscript chain, and Sing with All Your Might strengthen her attacks. New actions are planned for 60–100 damage. Retained cards queued ahead of those actions still appear and resolve as usual. |

When you hit the current damage cap, the revealed enemy actions finish before it refreshes or the phase deck changes. Eligible retained tokens can carry over between phases. The fight takes at least seven damage segments at base HP.

### True Shadow Tomori

**“Face the future.”** is a consecutive encounter in one combat. The fight begins under the normal Shadow Tomori rules. Once her final HP segment is depleted, the story transition takes place on the enemy turn.

1. **Story transition.** True Shadow Tomori takes the four intact instruments, applies Recollection restrictions, then clears the four combat piles and positive powers. A scripted attack of 99 damage nine times leaves players at a minimum of 1 HP, and Buffer absorbs the later 99,999-damage hit. The party then receives the ending versions of the instruments and must play their summon cards before ending the turn. The fight restores combat copies of the permanent deck, adds four Ancient support cards, and shuffles. The support cards clear Recollection: Blank, Powerlessness, Silence, and Termination, respectively. The formal damage caps become active after the story sequence.
2. **Main fight.** Her **3,200 base HP** are split into seven segments. The first has a damage cap of 458, and the remaining six have a cap of 457 each. She opens with Finale Countdown, lowering the maximum hand size by 1 for the rest of combat on each of the following five enemy turns. She also uses Heart Wall and Compose, adds Statuses, discards the entire hand and shuffles it back into the deck, and moves random Exhausted cards back to the discard pile.
3. **Recollection Compose chain.** Recollections I–IV reduce the start-of-turn draw by 1, reduce turn Energy by 1, reduce damage dealt by 50%, and force the turn to end after the seventh card resolves, respectively. Each successful Compose creates the next card and puts it at the start of the next enemy turn. Haruhikage follows with random one-turn debuffs, copies itself into the discard pile, and creates Never Let Go. Never Let Go deals 5×5 damage to all players. Subsequent copies add Replay to the existing card.
4. **Finale.** After the last HP segment is depleted, True Shadow Tomori displays infinite HP and telegraphs a 999,999-damage attack. Each living player gets an Ancient Utakotoba that costs 0, Retains, and Exhausts. It can bypass the seven-card limit and other hand locks. Playing it forcibly kills all enemies and ends combat. Clearing Stage plays the custom ending video before the victory screen.

[Shadow Tomori](Scripts/Enemy/ShadowTomorin.cs) · [Shadow Tomori balance and planning](Scripts/Enemy/CardIntents/ShadowTomorin/ShadowTomorinBalance.cs) · [True Shadow Tomori](Scripts/Enemy/TrueShadowTomorin.cs) · [True Shadow Tomori deck](Scripts/Enemy/CardIntents/TrueShadowTomorin/TrueShadowTomorinCatalog.cs) · [Ending relics and support cards](docs/GoodEndingRelics.en.md) · [Stage endings](docs/StageEnding.en.md)

### Band Relay

**“Massacre them all.”** sends all four band members into the same boss room, one after another. Their order follows the instruments in your relic bar when the fight begins. Each member disables their own instrument on entry. On defeat, that instrument breaks in place and the next member takes the same enemy slot. The incoming member reveals their first move and gains 1 Intangible, which ticks down at the end of the enemy turn. A multi-hit attack can defeat the incoming member before their first move. The fight ends after the fourth instrument breaks, leading to the **Eternal Star** ending.

| Band member | Fight mechanic | Broken instrument |
| --- | --- | --- |
| Soyo | Mirrors the Block and Heart Wall you actually gain. Her first attack grants her Vigor based on your discard pile after the hit. | **Broken Bass** gives you Weak and Vulnerable when you shuffle. When your Heart Wall naturally halves, living enemies gain the number of stacks you lost. |
| Anon | After the opening draw, applies **Focus** to up to two random unafflicted cards. After you play an original Focus card, you lose up to 1 remaining Energy and discard the top card of your draw pile. Unplayed originals become **Isolated**. The current turn's Focus effects can outlast Anon. | **Anon's Broken Guitar** reduces your hand limit and raises the cost of your first draw each turn. An Unplayable Status can use up the first-draw check. |
| Taki | Counts manual plays toward **Beat**, including each Replay of a manual play. At the threshold, she attacks immediately and gains Strength. A second interruption in the same player turn reveals **Encore** before resuming the previously shown move. | **Broken Drum** drains Energy and gives living enemies Vigor at intervals based on manual plays that turn. |
| Raana | Exhausted Skills give her Block, Attacks give her Vigor, and Statuses add a random eligible Status to your discard pile. Her turn-end effect checks whether you played Attacks or Skills. Her finisher heals her based on HP actually lost to it. | **Raana's Broken Guitar** makes you lose unblockable HP when you Exhaust a card and transforms another Status in hand into **Bored** at turn end, with Retain for that turn. |

Reloading an unfinished room restarts the fight from its pre-combat relic state. A completed room restores the broken instruments in their original relic slots.

[Band Relay encounter](Scripts/Encounters/BandAllKillBoss.cs) · [Band Relay balance](Scripts/Enemy/AllKill/AllKillBossBalance.cs) · [v0.5.0 notes](docs/releases/v0.5.0.en.md) · [Stage endings](docs/StageEnding.en.md)
