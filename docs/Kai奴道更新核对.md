# Kai 版《蛊真人》奴道更新核对

**结论：一张本命蛊带出一支能跨战的队伍。** 当前扩展已接入 Kai 的奴隶蛊。单人想稳定看到它，可在「模组设置 → 蛊真人扩展包 → 共鸣流派（单人）」选「奴道」再新开一局。以下玩法按 2026-12-25 实装静态核对；选牌与奖励另做了离线回归。

## 与 12 月 17 日相比

- 对照本机 12 月 17 日保留的 Kai 中文索引与 12 月 25 日实装包，新增卡牌 **奴隶蛊**、状态 **奴役** 和 **奴隶**。遗物标题未增删。另有「血月蛊」标题不再出现，因此卡牌标题总数仍为 187；没有证据表明两张牌的变动有因果关系。
- 当前实装包含「奴道」流派标签。检查 `MyGuZhenRenTags.NuDao` 的直接读取，卡牌里只有 `NuLiGu.get_Tags`。未见独立的奴道道痕或一批配套奴道牌。旧索引只保存卡牌、遗物、状态的标题，不能用来断定旧版的规则或按钮。
- 依据：旧 `obj/locate/index.bin` 内 `Packages.MyGuZhenRen`（包时间 2026-12-17 20:29:49，63,646,496 字节；索引会刷新），对照新 `MyGuZhenRen.pck` 的 `localization/zhs/` 下三张标题表，以 ID 比对。读取方式见 [Parents.cs](../tools/Locate/Parents.cs#L41-L103)。两份清单版本都写 `0.1.0`，不能只看版本号。

## 怎么玩

以下类名均指 Steam 工坊 `2868840/3841944180` 的 `MyGuZhenRen.dll`，可用 `ilspycmd --disable-updatecheck -t MyGuZhenRen.类名` 后接该程序集路径复核；中文名称取自同包简中本地化。

| 环节 | 实装效果 | 核对入口 |
| --- | --- | --- |
| 选本命 | 从 8 张本命蛊里抽 3 张；可重掷一次，从排除当前选择的池中再抽 3 张。奴隶蛊在池中，也通过选择校验。 | `Systems.BenMingGuSelectionCoordinator` 的 `GetInitialPool`、`TrySelect`、`RerollChoices`、`IsInitialChoice` |
| 叠奴役 | 奴隶蛊是 1 费技能，每次给单个敌人施加「转数 × 3」层奴役。一转 3 层，六转 18 层并获固有，八转 24 层再获保留，九转 27 层。 | `Cards.NuLiGu`、`Cards.AbstractBenMingGuCard` 及游戏的 `CardKeyword` 枚举 |
| 收服 | 敌方回合开始，目标仍存活且当前生命 ≤ 奴役层数才收服。血条有黄色提示。可先叠再压血；打死就没了。龙公是代码明确排除的目标。 | `Powers.NuYiPower`、`Systems.EnslaveSystem.IsUnconvertible` 和 `ConvertAsync` |
| 战斗 | 我方回合开始时奴隶按自身招式自动行动，攻击随机选敌；不适合转为友军的招式会跳过。最先入队且存活的奴隶替我方承受没被格挡的攻击，奴隶自己的格挡也可抵扣。不是所有失血都会转移。 | `Powers.NuLiPower`、`Patches.SlaveAttackTargetingPatch`、`Systems.EnslaveSystem` 的 `PerformSlaveMoveAsync`、`GetAbsorber` |
| 留队 | 战后把活着的奴隶及剩余血量记在奴隶蛊上，下场自动上阵。最多 5 只，满员再抓会替换最早入队者，把它的剩余生命加给新奴隶，不超过新奴隶的血量上限。 | `Cards.NuLiGu`、`Systems.EnslaveSystem` 的 `HarvestRosterInternal`、`SpawnRosterFromCardAsync`、`EvictSlavesToMakeRoomAsync` 和 `ConvertAsync` |
| 休养 | 篝火的「休养」按各自生命上限的 30% 治疗所有受伤奴隶，向下取整，不复活。 | `RestSite.HealSlavesRestSiteOption`、`Systems.EnslaveSystem.HealAllSlaveRosters`、`rest_site_ui.json` |

## 首选漏牌和奖励重复的修复

- 旧版扩展首选池写死了七张本体本命蛊，漏掉新加的奴隶蛊。现在 [BenMingGuBridge.cs](../src/Core/BenMingGuBridge.cs) 取 Kai 的原生名单，合并扩展后按 ID 去重。重掷保留 Kai 的规则，不会再强塞首轮出现过的奴隶蛊。自 0.9.0 本地试玩版起，原版的同一选项改为驭狼蛊；不含奴隶蛊的旧 Kai 不显示奴道选项。
- [共鸣与奖励](../src/Core/MainDaoResonanceSystem.cs) 在没有合适同道牌时保留正常掉落。游戏的等概率抽牌还能绕开稀有度筛选，曾在测试中抽出三张本命蛊；现在抽前排除本命。若调用方另有限制，合格牌不足就按实际张数返回，不重复抽取。
- 复核：`./tools/check_compat.ps1 -CombatOnly exhaust` 用隔离的临时账号调用实际选牌、奖励、商店与战斗生成入口。该测试不验证奴隶的攻击、继承或真人联机。

## 工坊公开记录（2026-12-25 核对）

- [Steam 工坊 3841944180](https://steamcommunity.com/sharedfiles/filedetails/?id=3841944180&l=schinese)：[Steam 公开接口](https://api.steamchina.com/ISteamRemoteStorage/GetPublishedFileDetails/v1/)返回标题「蛊真人 (MyGuZhenRen)」，游戏 AppID 为 `2868840`。简介只说明角色是古月方源、基于 PetStzx 和 Mistline 的版本修改、依赖 RitsuLib，未列奴道内容。
- 同一接口显示，条目创建于北京时间 2026-11-18 22:11:25，核对时最后更新于 **2026-12-25 00:40:30**。这是整个工坊条目的更新时间，不代表奴道首次上线。[作者改动说明](https://steamcommunity.com/sharedfiles/filedetails/changelog/3841944180?l=schinese)本次未能读取，无法据此区分首次新增和后续改动。

复核方法：向上述接口发送 POST 表单 `itemcount=1&publishedfileids[0]=3841944180`，读取 `response.publishedfiledetails[0]`。本次 `time_created=1795011085`、`time_updated=1798130430`，均为 Unix 秒；内容清单 `hcontent_file=7465132011164310716`，可与本机工坊清单对照。
