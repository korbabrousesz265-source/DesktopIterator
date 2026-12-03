# Rain World v1.11.8 迭代器互动调研

版本取自本机 Steam 安装的 `StreamingAssets/GameVersion.txt`。REA 识别的 `Assembly-CSharp.dll` SHA-256 为 `b6be1d4e18ce219d21091b51564cb6a11c1e4106b41de903eb8e58849cb16fdb`，MVID 为 `90dcf104-fbdf-4d42-b147-5089d56af681`。发行程序集、内置基础房间数据和 More Slugcats（MSC）房间数据是本轮的证据。ILSpy 11.2.0.10050 的反编译行号随工具版本而变。文中的距离是游戏房间坐标单位，计数是状态更新次数。本轮只做静态核对，动作构图、镜头内的时长、模组加载后的行为和音效音量仍待实机验证。

## 房间与战役

| 角色与状态 | 场景与代码入口 | 互动边界 |
|---|---|---|
| 五块卵石，标准时期 | `SS_AI` · `SSOracleBehavior` | Survivor、Monk、Hunter、Gourmand、Artificer、Spearmaster 等按故事角色、来访次数、印记与物品状态走不同子行为。标准会面包括授予印记、展示投影或要求离场。Artificer 另有通用珍珠检查入口。 |
| 仰望皓月，坍塌后 | `SL_AI` · `SLOracleBehaviorHasMark` / `SLOracleBehaviorNoMark` | 由玩家印记决定有无文字交流，MSC 的 Saint 直接用有印记类。Rivulet 恢复供能后与 Saint 时间线均可进入可活动的皓月状态，正常存档还须有神经元。 |
| 仰望皓月，全盛期 | `DM_AI` · `SSOracleBehavior` | Spearmaster 在这里进入 `Moon_SlumberParty`、授印记、普通读珠及专属信物剧情。角色 ID 为 `DM`，读珠和防御调用这一时期的专用条件。 |
| 五块卵石，腐化时期 | `RM_AI` · `MoreSlugcats.SSOracleRotBehavior` | Rivulet 战役的会面关注能量电池、音乐珠和神经元。电池的取得发生在 `RM_CORE`。 |
| 五块卵石，晚期 | `CL_AI` · `MoreSlugcats.CLOracleBehavior` | Saint 战役中主要关注音乐珠、玩家拜访和玩家造成的痛苦。Rubicon 另走结局分支。 |

行为构造分派见 `Oracle.cs.txt` 610、634、677、693、701、719、732 行。来访分流见 `SSOracleBehavior.cs.txt` 3282–3368 行。活动状态见 `RainWorldGame.cs.txt` 2874–2888 行。原版房间清单核对了基础版 `world/{ss,sl}/world_{ss,sl}.txt`，以及 MSC 的 `world/{dm,rm,cl}/world_*.txt` 和各自 `*_ai_settings.txt`。房间数据中的 `RM_AI` 含 `SSSwarmers` 与 `RM` 类型珍珠，`CL_AI` 也放置 `RM` 类型珍珠。[Oracle](../Builds/Research-FivePebbles-20261201/Oracle.cs.txt) · [SSOracleBehavior](../Builds/Research-FivePebbles-20261201/SSOracleBehavior.cs.txt) · [RainWorldGame](../Builds/Research-IteratorInteractions-20261202/RainWorldGame.cs.txt)

## 珍珠

### 标准五块卵石与 Artificer

- 人偶房间的 `PebblesPearl` 由 `Oracle.SetUpMarbles()/CreateMarble()` 生成。各颗可绑定人偶或另外一颗珠子的轨道，也可有自身的悬浮点。玩家捡起一颗会触发单次评价，条件包括已经见到玩家超过 300 次更新、玩家有印记、当前允许说话。Spearmaster 跳过这条评价。“看见玩家捡房间珠”与“玩家提交一颗资料珠给五块卵石”对应不同方法。见 `Oracle` 862–969、`SSOracleBehavior` 3454–3490 行。[Oracle](../Builds/Research-FivePebbles-20261201/Oracle.cs.txt) · [SSOracleBehavior](../Builds/Research-FivePebbles-20261201/SSOracleBehavior.cs.txt)
- 通用扫描只在 MSC 的 Artificer/SS 或 `DM` 启用。Artificer 复访使用 `Pebbles_SlumberParty`，驱逐子行为也有收珠特例。候选珠要无人抓持、未收录、未在本次讲过，玩家须在房间内并已有印记。常规 SS 房间自带的 `PebblesPearl` 被排除。选中普通资料珠后，人偶进入冥想移动模式，珠被念力吸近，进入约 100 单位范围才开始解读。读完珠先朝玩家轻推，再纳入收藏，由房间布置收放，附一个随珠移动的字形。玩家拿起收录珠后字形与收录关系撤下。解读沿用 `MoonConversation` 和 `DataPearlToConversation`，解读进度用 Pebbles 记录。见 3383–3448、3492–3529、3903–3959、4472–4519、4612–4665 行。[SSOracleBehavior](../Builds/Research-FivePebbles-20261201/SSOracleBehavior.cs.txt) · [Conversation](../Builds/Research-IteratorInteractions-20261202/Conversation.cs.txt)

### 皓月的两套读珠交互

- 坍塌后 `SL_AI` 的有印记类从 `SocialEventRecognizer.ownedItemsOnGround` 查找玩家放下、距人偶小于 100 的物品。人偶先反应，然后靠近，通常等超过 40 次更新且距离小于 40 再拿取。刚送来、移动较快又很近的物品还有一个近身接住条件。另有碰撞入口：玩家贴到清醒、愿意交流的皓月身上，如果她当前没有对话，可检查玩家手中的合格物品并令其松手。持物期间物件被固定在身体附近，凝视指向物件，正常讲解结束后松手。玩家抢回时中断当前讲解。见 `SLOracleBehaviorHasMark` 1240–1331、1428–1484、2322–2495 行，`SLOracleBehavior` 433–459、549–576 行，`Oracle` 823–859 行。[SLOracleBehaviorHasMark](../Builds/Research-IteratorInteractions-20261202/SLOracleBehaviorHasMark.cs.txt) · [SLOracleBehavior](../Builds/Research-IteratorInteractions-20261202/SLOracleBehavior.cs.txt) · [Oracle](../Builds/Research-FivePebbles-20261201/Oracle.cs.txt) · [SocialEventRecognizer](../Builds/Research-IteratorInteractions-20261202/SocialEventRecognizer.cs.txt)
- `Misc`、`Misc2`、`BroadcastMisc` 和 `PebblesPearl` 各有专门的对话 ID，区域彩珠经 `Conversation.DataPearlToConversation()` 选择对话。物件 ID 与重要珍珠类型分别用于记忆。MMF（Remix）还改变复读规则，包含本次去重和跨次反复讲述时的措辞。Saint 照常解读 `RM`、`LF_west`，其余珠走 `Moon_PearlBleaching`，按 `CC` 写未来档案。见 2360–2495 行与 `Conversation` 518 行后的映射。[SLOracleBehaviorHasMark](../Builds/Research-IteratorInteractions-20261202/SLOracleBehaviorHasMark.cs.txt) · [Conversation](../Builds/Research-IteratorInteractions-20261202/Conversation.cs.txt)
- 全盛期 `DM_AI` 使用与 Artificer/SS 共用的念力吸珠、保持会面条件和读后收录流程。它还容许 `color >= 0` 的本地 `PebblesPearl`，并使用 `DMPearlDeciphered` 进度。普通读珠随控制状态改变，恐慌时停止选新珠。有关 `DM` 来源的独立珠号见 `Oracle.CreateMarble()`，其在 `DM` 区域为负。见 `SSOracleBehavior` 3905–3959、4612–4665 和 `Oracle` 944–969 行。[SSOracleBehavior](../Builds/Research-FivePebbles-20261201/SSOracleBehavior.cs.txt) · [Oracle](../Builds/Research-FivePebbles-20261201/Oracle.cs.txt)

### Spearmaster 信物与音乐珠

- Spearmaster 的 `SpearMasterPearl` 是单独的剧情物件。五块卵石用 `MeetPurple_*` 串起会面、冻结玩家、令信物从身体中取出、用念力吸到身前、查看内容、迁怒监察者及驱逐。寻珠独立于通用扫描。全盛期皓月对未标记信物进入 `Moon_Spearmaster_Pearl`，在 `tag` 对话事件后给信物标上 `broadcastTagged`、启用全息标记并更新存档，完成对话后推还给玩家。已标记的信物会被普通扫描放过。`SSSleepoverBehavior` 继续负责专属后续对话。见 `SSOracleBehavior` 181–268、525–609、3711–3758、3937–3958、4426–4428 行和 `SpearMasterPearl` 12–23、78–103 行。[SSOracleBehavior](../Builds/Research-FivePebbles-20261201/SSOracleBehavior.cs.txt) · [SpearMasterPearl](../Builds/Research-IteratorInteractions-20261202/MoreSlugcats.SpearMasterPearl.cs.txt)
- Rivulet 的五块卵石会在玩家拿着音乐珠、对话空出时主动谈及它，并写入 `discussedHalcyon` 和自己的 `RM` 珍珠解读记录。音乐珠留在房间时清除 `halcyonStolen`，带走会有挽留或打断对话。Saint 的晚期五块卵石也会在专注时凝视并将珠悬停在身旁，珠从房间消失会触发不同措辞，连带影响复访问候。音乐本身由 `HalcyonPearl.MusicControl()` 驱动。皓月把 `RM` 作为资料珠解读时另走 `Moon_Pearl_RM`。见 `SSOracleRotBehavior` 338–369、417–445、577–626 行，`CLOracleBehavior` 127–153、194–229、274–297、474–553 行，`SLOracleBehaviorHasMark` 665–671 行。[SSOracleRotBehavior](../Builds/Research-IteratorInteractions-20261202/MoreSlugcats.SSOracleRotBehavior.cs.txt) · [CLOracleBehavior](../Builds/Research-IteratorInteractions-20261202/MoreSlugcats.CLOracleBehavior.cs.txt) · [HalcyonPearl](../Builds/Research-IteratorInteractions-20261202/MoreSlugcats.HalcyonPearl.cs.txt) · [SLOracleBehaviorHasMark](../Builds/Research-IteratorInteractions-20261202/SLOracleBehaviorHasMark.cs.txt)

## 神经元

| 实体 | 原版行为 |
|---|---|
| `SLOracleSwarmer` · 皓月自己的神经元 | `SL_AI` 按存档数量生成。玩家抓持时，皓月松开抱膝、摇头、身体和手臂抗议。有印记时还能用话打断对话。玩家吞下神经元会发光，皓月收到疼痛回调。神经元爆裂也会调用同一伤痛回调。实体被销毁或离开房间后，房间统计减少，并设置向导对玩家生气的状态。数量与健康、是否能讲话及拒绝检查物品有关。 |
| `SSOracleSwarmer` · 五块卵石设施中的神经元 | 普通进食也能让玩家发光。腐化时期的五块卵石会检测玩家手中已被咬过的神经元，在满足镜头等条件后打断对话并请求停止。坍塌后皓月发现房间内距她小于 500、无人持有的 SS 神经元，可逐步拉向身边，30 内拿取，空闲时持有超过 40 次更新后转换成 SL 神经元。基类提升 `neuronsLeft`、好感度和向导态度，有印记类还可追加接收对话。 |
| `NSHSwarmer` · Hunter 的绿色神经元 | 五块卵石初次发现房间内或玩家腹中有绿神经元，会先于普通会面触发 `GetNeuron_*`，可要求玩家取出或直接念力索取，检查后通过礼貌驱逐子行为返还。皓月处则由 Hunter 的 `SLOracleWakeUpProcedure` 处理，脚本查找实体、拉向皓月、转换为首个 SL 神经元并开启唤醒。 |

代码位置为 `Oracle` 797–819、972–1016 行，`SLOracleSwarmer` 132–172 行，`OracleSwarmer` 237–260 行，`SLOracleBehavior` 257–269、362–383、433–460、524–532 行，`SLOracleBehaviorHasMark` 1114–1160、1287–1309、1720–1728 行、`SSOracleBehavior` 1731–1933、2580–2626、3282–3300 行，`SSOracleRotBehavior` 257–281、366–369、617–626 行，`SLOracleWakeUpProcedure` 185–280、447–458 行。皓月在重置存档时通常有 5 颗，Hunter 以及 MSC 的 Sofanthiel 为 0，MSC 的 Rivulet 和 Saint 为 7，见 `SLOrcacleState.ForceResetState()` 259–285 行。[Oracle](../Builds/Research-FivePebbles-20261201/Oracle.cs.txt) · [SSOracleBehavior](../Builds/Research-FivePebbles-20261201/SSOracleBehavior.cs.txt) · [SLOracleBehavior](../Builds/Research-IteratorInteractions-20261202/SLOracleBehavior.cs.txt) · [SLOracleSwarmer](../Builds/Research-IteratorInteractions-20261202/SLOracleSwarmer.cs.txt) · [OracleSwarmer](../Builds/Research-IteratorInteractions-20261202/OracleSwarmer.cs.txt) · [SLOracleBehaviorHasMark](../Builds/Research-IteratorInteractions-20261202/SLOracleBehaviorHasMark.cs.txt) · [SSOracleRotBehavior](../Builds/Research-IteratorInteractions-20261202/MoreSlugcats.SSOracleRotBehavior.cs.txt) · [SLOracleWakeUpProcedure](../Builds/Research-IteratorInteractions-20261202/SLOracleWakeUpProcedure.cs.txt) · [SLOrcacleState](../Builds/Research-IteratorInteractions-20261202/SLOrcacleState.cs.txt)

## 其他物品

- 坍塌后的有印记皓月有 `TypeOfMiscItem()` 分类。基础版有水坚果、石头、长矛/爆炸矛、业力花、果实、闪光弹、秃鹫面具、孢子团、水母、灯笼、蘑菇、爆竹草、黏菌、拾荒者炸弹、监察者遗骸和泡泡草。MSC/DLC 分支再区分电矛、Spearmaster 针矛、拾荒者酋长及精英拾荒者面具、种子、活跃前的火卵、监察者眼、奇点炸弹、能量电池、披风及 DLC 食物。检查入口还有清醒、已注意到玩家、未抗议、空手等门槛。按类型选择 `Moon_Misc_Item` 事件，未知类型可被拿起再放下，`MiscItemType.NA` 不启动讲解。见 2183–2357、2466–2495 行及 `MoonConversation.AddEvents()` 相关段落。[SLOracleBehaviorHasMark](../Builds/Research-IteratorInteractions-20261202/SLOracleBehaviorHasMark.cs.txt)
- **披风**。皓月拿起 `MoonCloak` 后可由 `cloak` 对话事件移除实体、记录 `moonGivenRobe`，同时重建皓月图形并替换摄像机绘制对象。这是物品影响可见外观和存档的明确例子。见 571–574、2535–2556 行。[SLOracleBehaviorHasMark](../Builds/Research-IteratorInteractions-20261202/SLOracleBehaviorHasMark.cs.txt)
- **能量电池**。Rivulet 从五块卵石的 `RM_CORE` 取走 `EnergyCell` 后写入 `pebblesEnergyTaken`。腐化五块卵石可感知玩家手中和房间里的电池。向皓月展示电池触发道具讲解并写入 `shownEnergyCell`。皓月真正恢复供能发生在 `MS_CORESTARTUPHEART` 部署脚本写 `moonHeartRestored` 时，之后 `IsMoonActive()` 还会检查存活神经元。Rivulet 再赴皓月房间可进结局对话和投影，角色移动与回合结局由专属流程控制。见 `MSCRoomSpecificScript` 851–899、2049–2077，`SSOracleRotBehavior` 276–281、523–541，`SLOracleBehaviorHasMark` 538–542、2567–2615，`SLOracleRivuletEnding` 26–116 行。[MSC 房间脚本](../Builds/Research-IteratorInteractions-20261202/MoreSlugcats.MSCRoomSpecificScript.cs.txt) · [SSOracleRotBehavior](../Builds/Research-IteratorInteractions-20261202/MoreSlugcats.SSOracleRotBehavior.cs.txt) · [SLOracleBehaviorHasMark](../Builds/Research-IteratorInteractions-20261202/SLOracleBehaviorHasMark.cs.txt) · [SLOracleRivuletEnding](../Builds/Research-IteratorInteractions-20261202/MoreSlugcats.SLOracleRivuletEnding.cs.txt)
- **危险道具与命中**。针对游戏中的投掷物，`DM` 可在约 100 范围内念力拦下并触发特效。标准五块卵石被武器击中通常进入敌对分支，Artificer 有专属口头制止/中断对话，腐化时期按照此前是否已经容忍命中决定警告或结束对话。`SL_AI` 通常有受击声。奇点弹的特殊入口会让皓月抗议与松开抱膝，也有 `SSOracleBehavior` 的特殊驱逐状态。见 `Oracle.HitByWeapon()` 1019–1081、`SSOracleBehavior` 2884–3001、3913–3927、4539–4569、`SLOracleBehavior` 596–642 行。[Oracle](../Builds/Research-FivePebbles-20261201/Oracle.cs.txt) · [SSOracleBehavior](../Builds/Research-FivePebbles-20261201/SSOracleBehavior.cs.txt) · [SLOracleBehavior](../Builds/Research-IteratorInteractions-20261202/SLOracleBehavior.cs.txt) · [SingularityBomb](../Builds/Research-IteratorInteractions-20261202/MoreSlugcats.SingularityBomb.cs.txt)

## 玩家位置、在场状态与关系

- 共用 `FindPlayer()` 负责从当前房间的玩家选择目标，优先故事玩家。Hunter 在五块卵石处且绿神经元尚未登记时，优先选携带者。这一层也为合作模式保留玩家列表。五块卵石先用入口距离与持续计数判断发现玩家，再由剧情子行为决定保持距离、调查、讲话、展示、授印记或驱逐。标准 White 的会面顺序和房间选点详见前一份报告。见 `OracleBehavior` 71–132 行。[OracleBehavior](../Builds/Research-FivePebbles-20261201/OracleBehavior.cs.txt) · [五块卵石 AI 调研](five-pebbles-ai-reconstruction-research.md)
- 无印记皓月发现玩家后凝视并用短声音问候。玩家过近时可松开抱膝，按距离轻退或被推向远离玩家的方向。这一路还可联动监察者教程。拿住她的神经元时扫描房间内玩家手中物件并发出抗议声。该分支沿用基类的 SS 神经元吸收能力。见 `SLOracleBehaviorNoMark` 89–145、186–279 行和 `SLOracleBehavior` 362–460 行。[SLOracleBehaviorNoMark](../Builds/Research-IteratorInteractions-20261202/SLOracleBehaviorNoMark.cs.txt) · [SLOracleBehavior](../Builds/Research-IteratorInteractions-20261202/SLOracleBehavior.cs.txt)
- 有印记皓月会根据玩家是否离开座位区、持续近身移动、抓住神经元，保存不同的对话暂停原因。重新靠近、平静下来或放开神经元后，先说恢复语，再重播当前对话事件。活跃皓月的近身烦扰与 Rivulet 的神经元提示存在例外。抢走人偶当前讲解的物件走终止讲解分支。关系由 `likesPlayer`、神经元余量、是否说话和来访/打断计数共同表现。失去说话状态会结束当前对话，受损或拒绝时可将地上送来的道具作为拒绝反馈处理。见 `SLOracleBehaviorHasMark` 1094–1238、1428–1484、1925–2016、2644–2747 行及 `SLOrcacleState` 220–226 行。[SLOracleBehaviorHasMark](../Builds/Research-IteratorInteractions-20261202/SLOracleBehaviorHasMark.cs.txt) · [SLOrcacleState](../Builds/Research-IteratorInteractions-20261202/SLOrcacleState.cs.txt)

## 桌面版可复用的互动

以下是适配推导，当前项目的 `SSOraclePetBrain` 使用四种空间移动策略，鼠标代理玩家位置。见 [SSOraclePetBrain](../Assets/Scripts/SSOraclePetBrain.cs)。

| 原版证据 | 桌面行为 |
|---|---|
| 入口发现与位置计数，保持距离、探查和凝视，然后回到工作状态 | 把指针附近停留、快速接近、离开一定时间作为输入事件。凝视指针、保持距离、移向工作目标可作为不同输出。现有四种空间行为沿用各自的移动目标。 |
| 房间珠的捡起反应、跟随人偶或固定点的悬浮 | 做一颗由玩家抓起、松手仍可追踪的独立珠。给标准五块卵石加入取珠时的短凝视或短点评，珠可回原来的悬浮位置。 |
| Artificer/SS 与全盛期皓月明确具备 `接受 → 吸近 → 查看 → 释放或收录` | 可作为五块卵石的 Artificer 选项或将来的皓月变体。使用松手事件作为提交，检查过程中区分 `悬浮` 与 `手边持有`。读完可把珠退回指针附近，或放到桌面上已有的收藏位置。 |
| 皓月捡起物品、先凝视再讲话、退回物件。玩家中途拿回触发另一种反馈 | 可共用检查流程与对话中断信号，保留 `离开或松手可恢复` 和 `取回道具后取消` 两种结果。石头等普通道具的讲解文本跟随皓月配置。 |
| 接收可转换的外来神经元、保护自有神经元。特殊物件触发场景变化 | 若引入神经元，先定义是否属于当前迭代器及是否允许转换。赠送、抢取和丢弃是不同事件。电池、披风、Spearmaster 信物与音乐珠应由各自的角色或场景触发。 |

桌面交互的顺序可通过连续帧验证。依次检查鼠标呈递物件、人偶看向物件、物件开始移动并停在可见持物点、播放反馈和提交结束。另测玩家在持物中取回和指针移出屏幕，检查凝视能恢复，机械臂保持接合。原版对应交互尚无本轮实机帧。上述顺序是桌面设计草案，需和原版录像及本项目透明 Windows 构建对照。

## 证据复查

- REA 托管程序集父记录 `ev_5599f8a4c1668f69ea7cc27b9bf1e479e6c95cfdb2924a12128883abaaa48f72`，Oracle 系列选定成员父记录 `ev_8ba5b7aa6072d126d919f54e5d6e4efd536d147e4f724f04088d591cba1b830b`，后续道具与战役类父记录 `ev_a3ce203de094cd3c18e9b84b542cf3f062def366ebb4649437462c029d49a5e1`。皓月神经元、电池与 Spearmaster 信物的补充 REA 记录为 `ev_c5150500b966dfb3e3e549ff1cfbc4c78723a03a650e2045cdfef320fd250de3`。REA 方法索引只覆盖查询选中的声明类型。上文的流程与数值是对同一程序集反编译控制流的判断。
- `Builds/Research-FivePebbles-20261201` 和 `Builds/Research-IteratorInteractions-20261202` 下的链接供本机复查，属于项目忽略的构建资料目录。跨工作区可用 `ilspycmd -t <TypeName> <Assembly-CSharp.dll>` 按类名重新获取定位文本。程序集中的状态类实际拼作 `SLOrcacleState`。本轮未逐项解码所有对话文件，也未检查 Workshop 注入后的分支。

