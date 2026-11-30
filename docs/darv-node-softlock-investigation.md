# 达弗节点卡死调查与修复方案

调查日期：2026-11-07。依据为本机安装的 `sts2.dll`、已部署 BaseLib、当前 Mod 源码和已部署 Mod DLL；调查阶段未修改生产代码、游戏文件或存档；后续实施状态见文末。

## 结论

修复前部署版本确实会因为第四层新增的终结牌 `UtakotobaAncient`，在刚进入原版先古之民达弗节点时中断初始化。直接原因是尘封魔典强制创建该牌的升级版预览，而该牌禁止升级。

这里存在可执行复现，非仅凭稀有度推测。它足以解释“刚进入节点就卡住”。本机现有游戏日志最后更新于 2026-11-01，没有包含此次达弗失败的异常栈，因此不能声称已将用户那一次失败与日志逐条对应。

## 原版机制

`MegaCrit.Sts2.Core.Models.Events.Darv.GenerateInitialOptions()`：

1. 从 11 组原版遗物中保留适合当前玩家/章节的组，每组抽一件，并打乱结果。
2. 潘多拉魔盒在本局没有清空初始牌组的 Modifier 时才允许出现；灵体外质、添水仅在章节索引 1 出现；贤者之石、天鹅绒颈圈在索引至少为 1 时出现。其他组为星盘、黑星、召唤铃铛、空鸟笼、符文金字塔、异蛇之眼。
3. `Rng.NextBool()` 为真时取两个普通选项，并创建尘封魔典，立即调用 `DustyTome.SetupForPlayer(Owner)`，再添加第三个选项；否则取三个普通选项。
4. 魔典初始化发生在展示选项之前，无需点击魔典就能触发失败。

`DustyTome.SetupForPlayer()` 的候选条件只有：

```csharp
player.Character.CardPool
    .GetUnlockedCards(player.UnlockState, player.RunState.CardMultiplayerConstraint)
    .Where(c => c.Rarity == CardRarity.Ancient
             && !ArchaicTooth.TranscendenceCards.Contains(c));
```

它不检查 `ShouldShowInCardLibrary`、`CanGetInBattleOrShop`、`CanBeGeneratedInCombat` 或 `IsUpgradable`。

抽取后设置 `DustyTome.AncientCard`，该 setter 立即调用：

```csharp
HoverTipFactory.FromCard(cardModel, upgrade: true)
```

此方法创建 mutable clone，随后直接调用 `UpgradeInternal()`，并不会先检查 `IsUpgradable`。`UpgradeInternal()` 提高 `CurrentUpgradeLevel` 时，属性 setter 会验证 `MaxUpgradeLevel` 并抛异常。

已部署 BaseLib 的 `DustyTomePatch` 仅在角色有 `ITomeCard` 实现时替换候选池。当前 Mod 没有实现该接口，因而走上述原版路径。

## 当前 Mod 的具体问题

位置：`Scripts/Cards/GoodEnding/UtakotobaAncient.cs:12–17`。

```csharp
[Pool(typeof(TomorinCardPool))]
public sealed class UtakotobaAncient()
    : BaseCardModel(0, CardType.Attack, CardRarity.Ancient,
        TargetType.AllEnemies, shouldShowInCardLibrary: false)
{
    public override int MaxUpgradeLevel => 0;
    public override bool CanGetInBattleOrShop => false;
    public override bool CanBeGeneratedInCombat => false;
    // ...
}
```

这张剧情终结牌进入了灯的角色池。实际魔典候选有三张：

| 卡牌 | 能否升级 | 结果 |
| --- | --- | --- |
| `Mayoiuta` | 是，最大等级 1 | 魔典预览成功 |
| `OnceHome` | 是，最大等级 1 | 魔典预览成功 |
| `UtakotobaAncient` | 否，最大等级 0 | 魔典 setter 抛异常 |

其他第四层队友召唤牌、支援牌已经注册在 `TokenCardPool`，不进入原版魔典的角色池抽选，因此本次问题精确定位到 `UtakotobaAncient`。

在只有这三张候选且均匀抽取、没有外部补丁改变抽选的条件下，每次达弗初始化的理论风险为 `1/2 × 1/3 = 1/6`。种子和 RNG 状态确定，因此同一存档反复继续可能反复命中同一失败。

异常调用链：

```text
Darv.GenerateInitialOptions
  -> DustyTome.SetupForPlayer
  -> DustyTome.AncientCard setter
  -> HoverTipFactory.FromCard(upgrade: true)
  -> CardModel.UpgradeInternal
  -> CardModel.CurrentUpgradeLevel setter
  -> InvalidOperationException:
     CARD.UTAKOTOBA_ANCIENT cannot be upgraded past its MaxUpgradeLevel.
```

离线探针未应用 BaseLib 模型 ID 前缀补丁，因此异常中的 ID 不含 Mod 前缀；原版方法体与 Mod 卡牌属性均使用真实 DLL。

## 验证证据与边界

隔离程序：`tests/.artifacts/darv-inspection/Program.testcs`。
结果：`tests/.artifacts/darv-inspection/results.log`。

```powershell
dotnet run --project tests/.artifacts/darv-inspection/DarvInspection.csproj
```

程序直接加载仓库 Debug 输出的真实游戏、BaseLib、Mod 程序集，注册模型和实际 PoolAttribute；仅隔离本地化文本读取、能力图标加载及 SaveManager 访问，以便无需 Godot 原生进程和用户存档即可运行。没有替换达弗选项生成、魔典抽选/预览、升级或升级上限逻辑。

- 单独令魔典引用 `UtakotobaAncient`：稳定复现上述异常。
- 对原版 `Darv.GenerateInitialOptions()` 连续运行种子 0–119：106 次生成三个选项，14 次抛出上述同一异常。复现种子包括 17、19、36、40、42、56、58、68、73、83、90、92、93、104。
- 只在诊断进程内从角色池移除该终结牌，保留其他逻辑和相同 120 个种子：120 次全部生成三个选项。
- 该模拟验证的是角色池排除后的行为；属于修复前调查结果；修复后的真实编译产物验证见文末。未做游戏界面端到端验收或其他 Mod 的组合测试。

测试 DLL 和游戏已部署 DLL 的 SHA-256 完全相同：

```text
271350D85784259F1870D5EC1B4C05D61D83ADA9A814F88EA7EFC3B19A079046
```

## 推荐修复

最小根因修复：将 `UtakotobaAncient` 的注册池迁入 `TokenCardPool`，沿用现有队友牌的做法，保留先古稀有度、隐藏图鉴、禁止普通获取、禁止升级与剧情终结效果。

```diff
-[Pool(typeof(TomorinCardPool))]
+[Pool(typeof(TokenCardPool))]
 public sealed class UtakotobaAncient() : BaseCardModel(...)
```

该文件已经导入 `MegaCrit.Sts2.Core.Models.CardPools`，修改后可移除不再使用的 `STS2_Tomorin_Mod.CardPools` 导入。迁池不会改变卡牌类型与模型 ID；剧情生成仍应通过 `ModelDb.Card<UtakotobaAncient>()` 和战斗创建接口完成，不需要该牌位于角色随机池。

如果需要保留灯的角色牌框，可额外覆写 `VisualCardPool` 指向 `TomorinCardPool`，将视觉与实际抽选池分开，并在游戏中验收牌框。

不要仅将 `MaxUpgradeLevel` 改为 1：这会让可强制击杀全部敌人的剧情牌通过达弗永久进入普通牌组，掩盖异常并破坏玩法边界。也无需全局修改 `HoverTipFactory` 或吞掉达弗异常。

可选的后续加固：让真正允许由魔典赠送的 `Mayoiuta`、`OnceHome` 实现 BaseLib 的 `ITomeCard`，并显式指定 `TomeCharacter => ModelDb.Character<Tomorin>()`。这样可使用 BaseLib 自带白名单机制；不应把剧情终结牌列入白名单。此项不是修复本次缺陷的必要条件。

## 实施与验收

1. 迁移终结牌卡池。
2. 补真实 ModelDb 回归：灯的魔典候选准确包含合法先古牌，不含任何第四层终结/队友/支援牌；候选均能完成魔典升级预览。
3. 以修复后的真实编译产物重复原版达弗选项生成，覆盖有魔典和无魔典的分支，以及单人/多人卡牌约束；新增正式回归不要继续要求复现旧异常。
4. 验证真影灯最终阶段仍能生成并打出 `UtakotobaAncient`，且其强制击杀效果正常。若覆写视觉池，同时验收牌框。
5. 只有 C# 定义变化，执行 `dotnet build` 部署 DLL 即可；无需为本次修复重新导出资源包。
6. 完全退出并重启游戏后继续卡住的存档/重新进入达弗，避免沿用已缓存的角色池和模型。先备份存档，不直接删除进度。若仍不能恢复，采集该次新日志和存档，再检查事件保存状态或其他 Mod 补丁。

## 后续实施（2026-11-07）

已按用户要求实施：

- `UtakotobaAncient` 注册到 `TokenCardPool`，避免进入魔典的角色先古牌抽选。
- 覆写 `VisualCardPool => ModelDb.CardPool<TomorinCardPool>()`。原版 `CardModel.FrameMaterial` 和能量图标均读取视觉池，保留灯的牌框与能量图标。
- 原有隐藏图鉴、禁止普通奖励/商店获取、禁止随机战斗生成及禁止升级配置全部保留。
- `dotnet build` 成功，并已部署修复 DLL；没有资源修改，无需 publish。
- 使用实际修复产物运行原版达弗选项生成：种子 0–119 全部通过，实际魔典候选仅有 `Mayoiuta`、`OnceHome`。本次没有在内存中模拟迁池。结果见 `tests/.artifacts/darv-inspection/fixed-results.log`。
- 新增 `tests/TrueShadowStoryHarness/UtakotobaAncientAvailabilityTests.testcs`，覆盖单人/多人角色池排除、灯的视觉池及获取限制。精简宿主使用自定义卡池不读取的空 epoch 解锁状态，不加载全游戏解锁信息；完整解锁状态由上面的完整 ModelDb 诊断覆盖。
- 两项新增用例和现有终结牌出牌锁用例通过。
- 完整剧情套件还有 6 项失败：3 项旧终结用例要求 Retain 关键词、2 项死亡演出与 1 项影灯遗物序列用例遇到未初始化的台词本地化。恢复改动前的卡牌定义重复运行后，同样 6 项失败、78 项通过，已确认并非迁池/视觉池修改引入。未扩大本次范围修复这些既有问题。

验证命令：

```powershell
dotnet run --project tests/.artifacts/darv-inspection/DarvInspection.csproj -- --verify-fixed
dotnet test tests/TrueShadowStoryHarness/TrueShadowStoryHarness.csproj -p:Sts2DataDir="D:/SteamLibrary/steamapps/common/Slay the Spire 2/data_sts2_windows_x86_64" -p:BuildProjectReferences=false --filter "FullyQualifiedName~UtakotobaAncientAvailabilityTests|FullyQualifiedName~FinaleMoveActuallyAttacksFor999999AndAncientBypassesHandPlayLock"
```

需完全退出并重启游戏后继续存档，以重建模型与卡池缓存。实际游戏界面视觉尚未端到端验收。


## 过时测试清理（2026-11-07）

用户确认上述 6 个失败用例对应其手动调整后的过时预期，并明确要求删除。已删除对应的 3 个测试方法（2 + 1 + 3 个参数化用例），保留同文件其他测试及达弗修复回归。重跑完整 TrueShadowStoryHarness：80 项通过，0 失败，0 跳过。日志：`tests/.artifacts/darv-inspection/tests-after-removal.log`。
