# Five Pebbles 人偶 AI 行为源码调研

## Watcher 本机播放与珍珠放电

本机 Rain World v1.11.8 的既有 REA 成员证据 `ev_927ce1eee5dc73ee4ea400ba0e43ee0740f0ed66266a85bcd9668b5f737b7a22` 与本地 ILSpy 方法体对照了 `Watcher.PearlContent`、`PearlReader`、`SLOracleBehavior`、`OracleSwarmer`、`Spark` 和 `ElectricDeath.SparkFlash`。Saint 冥想使用七颗 `SLOracleSwarmer`；每颗按 90±20 游戏像素半径、40 Hz、每步 5% 追随运动，120 tick 后按 0.0015/tick 放电概率触发，ping 冷却 40 tick。放电复用 `ElectricDeath.SparkFlash` 的绿色三层光、随机三角火花和青色爆闪。房间珍珠环绕放电是桌面版新增的行为路由：每次选择五颗未被拿起的房间珠，使用同一轨道参数与原版 `SparkFlash` 表现；原版证据没有“控制珍珠并放电”的独立 AI 状态。神经元外观直接使用本机游戏中的 `JetFishEyeA`、`deerEyeA2` 和 `JetFishEyeB` 图片资源；`Futile_White` 是纯白底图，桌面版用柔光纹理及 `OracleElectricFlash.shader` 适配房间光效，不声称 Unity 材质逐像素等同。连续 Saint 实机帧尚缺。

### 2026-12-21 · 神经元环绕与珍珠放电

- 神经元活动独立生成七个 swarmer 视觉代理，沿用 Saint 版 `SLOracleBehavior.Move()` 的正弦/余弦半径、环绕相位和 0.05 平滑跟随；`OracleSwarmer.DrawSprites()` 的部件定位、摆动公式和原图也映射到桌面渲染。120 tick 后每个对象各自抽取放电，触发点由当前位置确定；一次触发后 ping 置 40。此活动闭眼凝视人偶下方，抓取仍可中断，不依赖房间珍珠选择。
- 珍珠放电选择五颗房间珠，让它们按同一轨道方式运动并从各自当前位置触发放电。原有珍珠检查、放映与投影流程继续分开。右键菜单新增“神经元环绕放电”和“珍珠环绕放电”两个独立开关。
- `JetFishEyeA`、`deerEyeA2` 和 `JetFishEyeB` 图片取自本机 Rain World 安装。爆闪 tick、life、尺寸、绿火花速度/重力/寿命/拖尾及 cyan `ExplosionLight` 半径依照本机程序集方法体实现；透明桌面没有原版房间 terrain/lightmap，三层游戏 shader 以 `OracleElectricFlash.shader` 适配，不能称为原版材质逐像素复用。REA MCP 本轮两次返回 `Transport closed`；本轮使用已有 REA 证据与本机 ILSpy 方法体，不把连接失败描述为重新验证成功。

播放优先读取用户的 PearlContent，再查本机 Steam 库。使用安装目录的只读脚本、图片和音频接口，发布包不包含 DLC 文件。校对矩形双端坐标、逐层播放时钟、图集、文字及静音波形。以四个固定珠号逐项检查播放，随后检查环绕、闪光、中断与回轨。

## 桌面静置活动 · 实现设计

参考 Rain World v1.11.8，REA 程序集摘要 `ev_099bc64d2b10c51a285c2ba1d187cfa7080b0798a11cdb5ff3321ef7d89dbe62`，成员摘要 `ev_7ce1fea6a49e03944049cc9a359df444c368d5d6a81e29873951eea6b23fe96a`。本次选择七个类型，全部匹配，186 个方法。静态证据确认 [DM_AI 标记事件](../Builds/Research-FivePebbles-20261201/SSOracleBehavior.cs.txt#L206) 的 120 次更新、珠心 FlatLight 和 20 个火花。定向激光仍待实机核对。参照 [SS 投影选点](showmedia-settings-concept.md)、[Watcher 实机位置与图层](watcher-pearl-visual-research.md)、[学习投影](study-pearl-projection.md)。

Watcher 在 WAUA_PEARL 的 22:26:12、15、25 截图显示右下发射点稳定，左上图案变化，边缘有碎纹。桌面以手中或悬浮的珠心替换夹爪锚点。[桌面动作参照](../Builds/Dialogue-20261216/motion-review.png) 中人偶在臂端，底座贴屏幕边缘，主缆独立从下边引出。原版无人观看和皓月处理信物的连续帧仍缺。已有桌面图像负责墙面内容，前景复用 StudyPearlLight 和 20 束光；外部内容由用户素材目录提供。

输入静止 10 秒后才从 Idle 启动，保留冥想恢复偏好。普通观察、墙面、检查、珍珠投影、菜单的权重为 45/20/15/15/5。禁用类别跳过并按剩余总数抽选。特殊活动后冷却 30–90 秒，低、标准、高分别乘 2、1、0.5。一次活动串接 2–4 个动作，注视先于移动，思考时闭眼 2–5 秒。墙面 15–40 秒，菜单 8–20 秒，只读且允许穿透。房间珠沿用编号，20 个档案槽按四组各五颗、9 个快捷方式槽和 9 个前台应用槽，头部轨道珠只供手动拾取。每次观看固定内容，历史随进程释放。

手动操作优先。右键接管设置，拖拽立刻移交控制，任意珠递交进入今日页。仅匹配的学习珠传入优先卡片。提醒与学习避让自主活动，自主动作通过凝视与姿势表达。验收覆盖静置、侧移、停稳、抢珠、还珠、快速拖拽、手动入口和窗口边界。

### 2026-12-20 · 桌面实现和实测

[AmbientActivity](../Assets/Scripts/AmbientActivity.cs) 在珍珠输入之后、脑部移动之前处理静置、冷却和中断。静置计时使用 Windows 最后输入时间，首次抽到普通观察时也进入冷却。冥想期间停抽。右键人偶 → 行为可以调节三档频率和七个开关，活动音效默认关闭。原有对白逻辑独立运行。自动浏览和抽选权重属于桌面交互设计。

- [NativeShowMedia](../Assets/Scripts/NativeShowMedia.cs) 读取项目已有的 aiimg1、aiimg2、aiimg3a、aiimg3b 和 SS_AI 深度图，第三组每 15 tick 切帧。屏幕取景按相机高度和宽高比夹在可见区域内。局部注视点、停顿和小幅换位由桌面调度器控制。手动右键接管保留只读浏览时的页签。
- [SSRoomPearls](../Assets/Scripts/SSRoomPearls.cs) 保持原有轨道时钟，暂时将目标改为掌心或头侧。松手后回轨。抓取优先级同时覆盖 PuppetDrag.OnMouseDown 和逐帧输入。[PearlMark](../Assets/Scripts/PearlMark.cs) 参照 [OracleGraphics](../Builds/Research-FivePebbles-20261201/OracleGraphics.cs.txt#L2123) 中的缩放和透明度曲线，复用已有光斑和星点。三秒后发散 20 个粒子。材质和粒子轨迹仍有差异。信物专属全息图没有移植到普通珠。
- [AmbientPearlDisplay](../Assets/Scripts/AmbientPearlDisplay.cs) 复用学习投影材质和光束。[DesktopPearlIcons](../Assets/Scripts/DesktopPearlIcons.cs) 读取桌面快捷方式指向的本地 exe 图标或当前前台窗口图标，前台图标缺失时回到桌面列表。只读取图标，不启动应用。21–29 号为桌面槽，30–38 号为前台槽。
- [PearlProgram](../Assets/Scripts/PearlProgram.cs) 只查找播放器同级的 `PearlContent`，并按同目录 PNG 和 16 位 PCM WAV 的约定读取关联资源。1–20 号按编号循环映射，1–8 号只手动拾取。文字层依赖配套栅格图，部分时间指令仍为近似，holdpoint 尚未执行。缺文件跳过。只用[临时测试图](../Builds/AmbientActivities/ReaderTest/probe.png)验证读取和绘制，已移出发布目录。
- 本机 Steam Build 22785462 已安装 Watcher。[脚本目录](D:/SteamLibrary/steamapps/common/Rain%20World/RainWorld_Data/StreamingAssets/mods/watcher/pearls/) 的 22 个 TXT 中包含 `calibration_sequence.txt`、`waua.txt`、`hi.txt`、`audio_jam1.txt`。[图像目录](D:/SteamLibrary/steamapps/common/Rain%20World/RainWorld_Data/StreamingAssets/mods/watcher/pearlslides/) 有 39 个 PNG。四组脚本均有声音指令。现有桌宠没有扫描 Steam 安装位置，正式包也没有 `PearlContent`。四组原版内容均未在桌宠中验证播放。

Windows 透明窗口实测，2560 × 1440。除静置测试外可用 `-previewCapture 路径 -previewSequence 2 -previewDelay 38 -previewActivity Wall` 定向检查，也可换为 Menu、Inspect 或 Project。用 `-previewPearl 21` 固定编号，Inspect 配合 `-previewTag` 检查标记。

| 项目 | 实测结果 |
| --- | --- |
| 静置 | 仅指定 Idle，首次抽选在 10.00391 秒，打开[只读菜单](../Builds/AmbientActivities/QuietFinal/after.png)。[轨迹](../Builds/AmbientActivities/QuietFinal/trace/arm-pose.csv) |
| 墙面和设置 | [初始图](../Builds/AmbientActivities/WallFinal/open.png) → [移位、闭眼](../Builds/AmbientActivities/WallFinal/move.png)，闭眼从 6.719 秒开始。[接管行为页](../Builds/AmbientActivities/MenuVerify/manual-takeover.png) → [Esc 关闭](../Builds/AmbientActivities/MenuVerify/closed.png) |
| 珍珠 | 30 号珠[光斑](../Builds/AmbientActivities/MarkFinal/light.png) → [火花](../Builds/AmbientActivities/MarkFinal/sparks.png)，闭眼区间 2.405–5.407 秒。21 号珠[图标放映](../Builds/AmbientActivities/GrabFinal/show.png) → [抢珠](../Builds/AmbientActivities/GrabFinal/taken.png) → [今日复习](../Builds/AmbientActivities/GrabFinal/study.png) → [收起](../Builds/AmbientActivities/GrabFinal/returned.png) |
| 侧移和快速拖拽 | [静置](../Builds/AmbientActivities/DragFinal/idle.png) → [侧移](../Builds/AmbientActivities/DragFinal/moving.png) → [停稳](../Builds/AmbientActivities/DragFinal/settled.png) → [反向拖动](../Builds/AmbientActivities/DragFinal/reverse.png) → [松手](../Builds/AmbientActivities/DragFinal/rest.png)。底座沿下沿移动，末端保持连接，主缆有余量并出现回环。[1558 帧记录](../Builds/AmbientActivities/DragFinal/trace/arm-pose.csv) 中 socketError 最大 0，maxChordRatio 最大 1。 |

Unity 6000.4.8f1 [编译和构建记录](../Builds/AmbientActivities/Build-IteratorAmbient_20261220_181228.log)。[比对 187 个文件](../Builds/AmbientActivities/Install.log)后从 Iterator_Build [启动复测](../Builds/AmbientActivities/Installed/wall.png)。[退出日志](../Builds/AmbientActivities/Installed/Player.log) 有 ComputeBuffer 由垃圾回收器释放的警告，来源待定位。

## 原版调查

调查日期：2026-12-01
目标：Rain World v1.11.8 的 Steam 安装版 `Assembly-CSharp.dll`   
SHA-256：`b6be1d4e18ce219d21091b51564cb6a11c1e4106b41de903eb8e58849cb16fdb`  
MVID：`90dcf104-fbdf-4d42-b147-5089d56af681`  
目标场景：标准 Five Pebbles 人偶房间 `SS_AI`；另外标出 More Slugcats (MSC) 和异常房间分支。

本轮只读检查了程序集，没有更改游戏或 Unity 代码。主要依据是 REA 对指定程序集的托管元数据/方法成员分析和 ILSpy 对同一程序集的静态反编译。REA 不执行目标程序集；本报告描述源码定义，不把静态结果冒充实机运行观察。

## 桌面版实现约定

- 当前阶段实现 `Idle`、`Meditate`、`KeepDistance`、`Investigate` 四种默认空间行为；后续交互触发的 `Talk`、`ShowMedia` 暂不纳入本阶段。
- 用户已确认桌面版用鼠标指针代理原版玩家位置，`KeepDistance` 与 `Investigate` 都以该指针作为参照目标。
- 行为节奏和选点逻辑以本报告记录的原版 `SSOracleBehavior` 为依据；屏幕边缘、输入和房间坐标适配使用桌面版实现。

## 结论

原版人偶 AI 不是一个孤立类，而是分成五层协作：

1. **`OracleBehavior`**：通用 Oracle 行为基类，选择当前关注的玩家、维护语音/玩家列表，并提供公共工具函数。
2. **`SSOracleBehavior`**：Five Pebbles 的主要脚本式状态机。它管理动作、子行为、玩家初见/复访分支、房间移动目标、工作状态、珍珠和神经元互动、驱逐/杀伤等。
3. **嵌套会面子行为**：`SSOracleMeetWhite`、`SSOracleMeetRed`、`SSOracleMeetYellow`、`SSOracleGetGreenNeuron`、`ThrowOutBehavior` 等，逐帧执行具体剧情流程。MSC 增加 Spearmaster、Artificer、Gourmand、Inv、Rubicon 等专属行为。
4. **`Oracle` / `OracleArm`**：把行为层给出的目标位置、方向和姿态转成身体受力、手臂基座沿房间轨道移动和关节解算。
5. **`OracleGraphics`**：把 `lookPoint`、闭眼状态、语音和工作值转成头部朝向、表情、Halo、光和其他渲染结果；图形层本身不是决策状态机。

所以，**“人偶 AI”完整定义的主体是 `SSOracleBehavior` 加它的子行为，而不只是 `OracleBehavior`**。它属于带随机选点和计时器的脚本状态机：剧情动作明确控制行为阶段，移动模式独立给出目标策略，物理/渲染类再执行结果。它不是一个会自由规划所有动作的单一黑盒。

## 源码入口与职责边界

### 1. Oracle 选择哪套行为

`Oracle` 初始化会按 Oracle ID、MSC 状态和房间区域选择行为实现：普通 `SS` / Five Pebbles 路径创建 `SSOracleBehavior`，同时建立投影屏幕、marble 集合和 `OracleArm`。MSC 的 `RM` 变体使用 `SSOracleRotBehavior`；Rubicon 有额外特殊处理。Moon (`SL`) 使用另一套 `SLOracleBehavior`。因此，要重建标准人偶房间，应以 `SS_AI` + `SSOracleBehavior` 为主，不能把 Moon 或 Rot Pebbles 的逻辑混进标准分支。

对应位置：[Oracle.cs.txt](../Builds/Research-FivePebbles-20261201/Oracle.cs.txt) 中构造函数约第 677–739 行；`Oracle.Update` 约第 749 行。

### 2. 通用行为基类 `OracleBehavior`

基类主要处理：

- `FindPlayer()`：扫描房间玩家，记录存活/非捷径中的玩家、房间内任意玩家，以及携带绿神经元的玩家；故事角色优先于合作模式里的其他玩家。Five Pebbles 的 Red 特殊路线在尚未看过绿神经元时优先跟踪携带该神经元的玩家。
- 更新玩家选择后请求 Oracle cutscene camera 跟随。
- 维护语音 emitter，提供 `PlayersInRoom`、文本翻译、通用驱逐提示、检查房间 slugpup/游荡生物等工具。
- `UnconciousUpdate()` 仍刷新玩家选择；真正的昏迷视觉/房间反应由 `SSOracleBehavior.UnconciousUpdate()` 扩展。

这个类没有 Five Pebbles 初见状态、位置挑选或机械臂控制。对应反编译：[OracleBehavior.cs.txt](../Builds/Research-FivePebbles-20261201/OracleBehavior.cs.txt)。

### 3. Oracle 每帧如何调度 AI 和硬件

`Oracle.Update(bool eu)` 先执行实体更新；清醒时调用 `oracleBehavior.Update(eu)`，昏迷时调用 `oracleBehavior.UnconciousUpdate()`。之后首次建立图形模块时预热图形更新，并调用 `arm.Update()`。因此行为目标先更新，机械臂随后读取它；头部凝视则由图形模块读取行为给出的 `lookPoint`。

标准 SS 目标接口包括：

- `OracleGetToPos`：当前身体目标 `currentGetTo`，并限制在轨道房间矩形内；接近目标且 `floatyMovement` 生效时可直接返回 `nextPos`。
- `BaseGetToPos`：人偶期望的基座目标 `baseIdeal`。
- `GetToDir`：Idle/Investigate 时跟随 `investigateAngle`，其他模式通常向上；Oracle/Arm 用它保持身体与手臂方向关系。
- `EyesClosed`：只在 `Meditate` 模式为真。

`OracleArm.Update()` 使用 `OracleGetToPos`、`BaseGetToPos` 和 `GetToDir` 给身体块与底座施加加速度；随后用自己的轨道、关节、碰撞和 IK 逻辑解算机械臂。这部分机制可参照既有 [机械臂与缆线 REA 记录](rain-world-arm-cable-reconstruction.md)。

## `SSOracleBehavior` 的状态模型

它有三个互相配合、但语义不同的状态量：

- **`action`**：剧情/行为脚本的具体阶段，比如 `MeetWhite_Curious`、`General_GiveMark` 或 `ThrowOut_KillOnSight`。
- **`currSubBehavior`**：当前负责该会面/驱逐/神经元互动的行为对象；行为对象可缓存于 `allSubBehaviors`，切换时触发 `Activate` / `Deactivate`。很多 `General_*` action 会继续留在当前会面子行为下，因此 action 与子行为不是一一映射。
- **`movementBehavior`**：当前的空间移动策略，作为另一个正交状态选择目标。

基础 action 定义包括：

- 通用：`General_Idle`、`General_MarkTalk`、`General_GiveMark`。
- White 初遇：`MeetWhite_Shocked`、`MeetWhite_Curious`、`MeetWhite_Talking`、`MeetWhite_Texting`、`MeetWhite_Images`、`MeetWhite_SecondCurious`。
- Red/Yellow 初遇：`MeetRed_Init`、`MeetYellow_Init`。
- 绿神经元互动：`GetNeuron_Init`、`GetNeuron_TakeNeuron`、`GetNeuron_GetOutOfStomach`、`GetNeuron_InspectNeuron`。
- 驱逐：`ThrowOut_ThrowOut`、`ThrowOut_SecondThrowOut`、`ThrowOut_KillOnSight`、`ThrowOut_Polite_ThrowOut`。

MSC 另外引入 action：`MeetWhite_ThirdCurious`、`MeetWhite_SecondImages`、`MeetWhite_StartDialog`、`MeetPurple_*`、`Moon_*`、`Pebbles_SlumberParty`、`ThrowOut_Singularity`、`MeetArty_*`、`MeetGourmand_Init`、`MeetInv_Init`、`Rubicon` 等。完整名称在反编译的 action 处理与引用中；它们不是标准白色 slugcat 初遇链的一部分。

行为类清单（本次 REA 选择范围）：

| 行为类 | 主要用途 |
|---|---|
| `NoSubBehavior` | 默认/通用子行为基类实例 |
| `SSOracleMeetWhite` | 标准白色 slugcat 初见、声音/文字/图片通信；同时包含 MSC 特殊白色会面扩展 |
| `SSOracleMeetRed`、`SSOracleMeetYellow` | 红/黄 slugcat 初遇及后续 mark talk |
| `SSOracleGetGreenNeuron` | 红色路线绿神经元发现、取出、检查和持有玩家流程 |
| `ThrowOutBehavior` | 首次/再次驱逐、telekinetic throwout、kill-on-sight |
| `SSOracleMeetPurple`、`SSSleepoverBehavior` | MSC Spearmaster/特殊月亮情节与珍珠流程 |
| `SSOracleMeetArty`、`SSOracleMeetGourmand`、`SSOracleCommercial`、`SSOracleRubicon` | MSC 专属故事情节 |
| `PebblesConversation` | 对话事件解析与时间暂停；文本和事件数据由 conversation ID/文件继续提供 |

## 玩家发现与剧情入口

标准行为在 `General_Idle` 中检查玩家位置与 `discoverCounter`。触发 `SeePlayer()` 的条件还受玩家所在高度、与 Oracle 的距离、相对入口的距离影响；第一次进入和已见过的状态走不同分支。`SeePlayer()` 先处理绿神经元，再按故事角色和存档状态切到具体 action：

- 未见过的绿神经元进入时，保存 `pebblesSeenGreenNeuron` 并切到 `GetNeuron_Init`。
- 首次接触：Red → `MeetRed_Init`，Yellow → `MeetYellow_Init`，其余标准角色 → `MeetWhite_Shocked`。
- MSC 扩展首次接触会分流至 Spearmaster 的 `MeetPurple_Init`、Artificer 的 `MeetArty_Init`、Gourmand 的 `MeetGourmand_Init`、Inv 的 `MeetInv_Init`，也可能依区域进入 Rubicon 行为。
- 复访会根据故事角色、`SSaiThrowOuts` 和已见次数进入 SlumberParty、kill-on-sight 或再次驱逐。
- `SSaiConversationsHad`、`SSaiThrowOuts`、the Mark、绿神经元等存档字段影响分流；这不是只看当前画面距离的通用反应。

进入 White 标准链后，常规顺序大致是：

`Shocked → Curious → Talking → Texting → Images → SecondCurious → GiveMark → MarkTalk`

其中已拥有 Mark、特定记录标志或其他剧情情形会跳过阶段或直接开始对话。对话、玩家移动和 Oracle 自己的停稳状态会影响阶段推进：例如 Talking/Texting 等阶段等待 `CurrentlyCommunicating == false` 和 pause 归零，部分通信还要求 `allStillCounter > 20` 才推进下一条。

## 六种空间移动模式

`Move()` 每个清醒帧根据 `movementBehavior` 选择行为。每种模式设置 `lookPoint`、`nextPos` 或切换条件；随后随机试选 `baseIdeal`。若有子行为提供 `LookPoint`，它会覆盖基础移动模式生成的凝视目标。

| `MovementBehavior` | 目标与运动逻辑 |
|---|---|
| `Idle` | 随机选择 marble/珍珠作为调查对象；靠近时停在对象附近约 50 px，并朝向对象。到位后有小概率结束调查。 |
| `Meditate` | 目标为房间 tile `(24,17)`，头部看向自身下方约 40 px；MMF 下有低概率转回 Idle。 |
| `KeepDistance` | 看向玩家；随机采样房间位置，要求非实心、地形接近度合适，并比当前目标离玩家更远。 |
| `Investigate` | 以玩家 `DangerPos` 为中心，在 `investigateAngle` 方向约 150 px 处选择可达空间；沿角度扫动，触墙或角度越界时重新随机角度/方向。 |
| `Talk` | 看向玩家，随机采样候选点，以 `CommunicatePosScore` 选择更合适的交谈点；目标距离通常朝 250 px 优化，兼顾地形。 |
| `ShowMedia` | White 或 Gourmand 会面子行为提供专用位置选择：投影距玩家约 250 px，考虑 terrain proximity、与人偶目标、arm joints 和脐带的距离；位置稳定后才渐进移动到投影点。 |

`BaseGetToPos` 是单独优化的滑轨基座目标。`BasePosScore` 会按模式改变评分：冥想时回房间下方锚点附近；展示媒体时倾向离玩家更远；其他模式倾向离身体目标约 200 px，同时避开离玩家太近的位置。`room.readyForAI` 后每帧随机采样非实心候选点，只有分数改善超过阈值才更新 `baseIdeal`。

身体路径不是每帧直线追逐目标：`SetNewDestination()` 保存当前点和新点，按两点距离生成随机控制手柄；`pathProgression` 沿一段 cubic Bezier 从 `lastPos` 过渡到 `nextPos`。正在通信时通常冻结路径进度；进度速度同时参考剩余路程和进度。`ClampVectorInRoom()` 将目标限制在 arm corner positions 形成的可移动范围内。

展示媒体位置是另一条轨迹：`ShowMediaMovementBehavior()` 独立挑 `idealShowMediaPos`，稳定累计超过 300 tick 后才令 `showMediaPos` 向理想位置移动，并用 `setPos` 更新画面对象。AI 移动目标和图片投影目标因此不同步、也不是同一坐标点。

## 工作态、重力和光/表情耦合

- `getToWorking` 是期望工作状态，`working` 每帧以 `LerpAndTick` 平滑跟随它。
- camera palette blend 通常跟随 `working`；标准房间重力通常为 `1 - working`。子行为可关闭重力或提供 `LowGravity` 覆盖值。
- `OracleGraphics` 读取 `oracleBehavior.lookPoint` 得到 `lookDir`，并把 `EyesClosed` 映射到闭眼；语音还会加入微小头部偏移。Halo 的连接触发概率也可由会面代码修改，例如 White Texting 时关掉脉冲连接。
- 初次会面、离开工作模式、给 Mark、昏迷/惊吓等会改变工作值、音效、调色板、重力和特效。它们是脚本阶段的输出，不应在桌面版塞进单一的“idle animation”开关。

## 互动与反应类别

`SSOracleBehavior.Update` 不只控制移动：

- MSC 的 `inspectPearl` 会牵引珍珠到 Oracle 附近，控制说话/冥想移动状态并启动 pearl conversation；珍珠归档/ glyph labels 由单独集合维护。
- `General_GiveMark` 用 action tick 控制束缚、玩家受力、打击音效、粒子、Mark/存档状态和后续行为；Spearmaster 分支还有 body pearl、营养/疲劳状态和 core pearl 处理。
- `SSOracleGetGreenNeuron` 与 `SSOracleMeetPurple` 操作玩家、神经元、Spearmaster pearl 和 Overseer；使用子行为 `LookPoint` 驱动 Oracle 凝视。
- `ThrowOutBehavior` 包含 polite/repeat/kill-on-sight、重力操控、传送离场/施力、对神经元的特殊处置，以及计时后恢复 Idle 或切换 kill action。
- 携带 Pebbles pearl、丢掷物接近、玩家死亡、离开房间、被攻击等都在主 Update 或子行为中有额外响应。MSC 和 MMF 会改变其中部分规则。

昏迷时进入 `UnconciousUpdate()`：重力回到常规值；SS 的 palette 做脉冲变化。清醒 AI action 则暂停执行。它是一个独立生命周期分支。

## 代码映射速查

| 方法/类 | 调查定位 | 作用 |
|---|---|---|
| `OracleBehavior.FindPlayer` / `Update` | `OracleBehavior.cs.txt` | 玩家选择与通用更新 |
| `SSOracleBehavior.SeePlayer` | `SSOracleBehavior.cs.txt` 约 3209 行 | 首见/复访/角色/存档状态分流 |
| `SSOracleBehavior.Update(bool)` | 同文件约 3376 行 | 主 tick、交互、剧情 action、working/palette/gravity |
| `SSOracleBehavior.NewAction` | 同文件约 4020 行 | action 转子行为、缓存、Activate/Deactivate、计时器重置 |
| `SSOracleBehavior.Move` | 同文件约 4167 行 | 六种空间策略及基座候选位置评分 |
| `SSOracleBehavior.SetNewDestination` | 同文件约 4338 行 | 生成随机控制手柄与 cubic Bezier 目标轨迹 |
| `SSOracleMeetWhite.Update` / `NextCommunication` | 同文件约 2038 / 2305 行 | 标准初遇时间线、text/media 通信 |
| `SSOracleMeetWhite.ShowMediaMovementBehavior` | 同文件约 2415 行 | 选择投影图展示位置，避让 arm/cable |
| `Oracle.Update` | `Oracle.cs.txt` 约 749 行 | 调度清醒/昏迷行为，再更新 arm |
| `OracleArm.Update` | `Oracle.cs.txt` 约 262 行 | 把行为目标转为身体、轨道和关节运动 |
| `OracleGraphics.Update` | `OracleGraphics.cs.txt` 约 1627 行 | 将目标凝视/闭眼/语音转成图形表现 |

## 调研范围与限制

- **REA 已验证的选择范围**：一份分析选择 `OracleBehavior`、`SSOracleBehavior`、`Oracle`、`OracleArm`，覆盖 4 types、82 fields、73 methods；另一份选择了基类、主 AI、动作/移动状态和 15 个主要子行为类型，类型选择无 unmatched names，报告 111 fields、135 methods、143 user strings。Evidence IDs 见下文。
- `OracleGraphics` 与 `OracleArm` 的渲染/物理是 AI 的输入输出邻接层；本报告列出影响 AI 结果的接口，不重复逐顶点算法。机械运动细节另有既有 REA 记录。
- MSC、MMF、Expedition、Rubicon、RM 等有大量条件分支。标准 SS_AI 逻辑可以从上述主体重建；不同 DLC/角色/存档剧情不能压成同一条首次会面时间线。
- 对话台词与事件数据一部分由 `PebblesConversation` 和 conversation ID/事件文件读取；想做到每个剧情的完整对白复刻，需要另查资源文件及角色/存档维度，不能只从主状态机的类型定义得出。
- REA 静态分析不证明某个当前存档实际执行过哪条分支，也不证明动画的实时观感。下一步实现前仍应为标准角色记录原版“静置 → 进入房间 → 停稳 → 对话/投影 → 离开”的带版本录像。

## REA 与本地证据索引

- REA 程序集 SHA-256 / MVID 与本轮主体类型成员摘要：`ev_03d68bf5c9bad60e56e990f5c2c03674e3b08b30fe4d71a6880ea06e583f4433`（其 managed-members parent Evidence：`ev_126e4a225e37771c0aad226c8f20a655a0958e41c5e0e5fd0856a25b738970c4`）。
- REA 子行为与状态成员摘要：`ev_d2200375d15e3a19042cfc9a0c18f54ffe9ba00ee80552a7d2d4f5040ea69b84`（parent Evidence：`ev_811585398abb4a29aabf5039e862787a55666a212e4264cbddf6828316d13e7c`）；选定类型包含 18 个嵌套/顶层定义且无 unmatched names。
- 与前次投影调研同程序集的 REA 记录还覆盖 `ProjectedImage`、`ProjectionScreen`、`OracleProjectionScreen`、`GlyphLabel` 等；详见 [背景效果与投影调研](five-pebbles-background-effects-research.md)。
- 本轮 ILSpy 静态输出：`Builds/Research-FivePebbles-20261201/OracleBehavior.cs.txt`、`SSOracleBehavior.cs.txt`、`Oracle.cs.txt`、`OracleGraphics.cs.txt`。
- 既有臂杆与缆线 REA 记录：[rain-world-arm-cable-reconstruction.md](rain-world-arm-cable-reconstruction.md)。

## 无玩家时自带珍珠与自主移动补充（2026-12-02）

### 证据边界

目标仍为本机 Rain World v1.11.8 的标准 `SS_AI` 五块卵石分支。REA 本轮重新识别了安装程序集：SHA-256 `b6be1d4e18ce219d21091b51564cb6a11c1e4106b41de903eb8e58849cb16fdb`，MVID `90dcf104-fbdf-4d42-b147-5089d56af681`；托管成员选择覆盖 `SSOracleBehavior`、`Oracle`、`OracleArm`、`OracleBehavior`、`PebblesPearl`、`DataPearl`，六个类型均匹配。对应 REA 摘要 Evidence：`ev_1f83011c3c18a057bd59f57bba78d058454a791e57735c93c7430cad3de5d22a`，成员覆盖统计 6 types、107 fields、93 methods。

REA 返回完整方法体的响应超过当前 10 MiB MCP 响应上限，之后 REA transport 关闭。本节逐项控制流依据是项目内 ILSpy 对同一哈希程序集的反编译文本；REA 已确认本次程序集身份和类型选择，方法体级 CIL 的本轮复核仍待 REA 会话恢复。没有可用于核对“无人入房”状态的原版连续录像，因此下面确认的是源代码策略，动作时长和实机观感仍待录像核对。

### 房间自带的珠是哪类对象

标准 SS 人偶初始化时调用 `Oracle.SetUpMarbles()`，创建 `PebblesPearl` 并登记到 `oracle.marbles`。这是房间布置/轨道系统用的五块卵石珠子集合；它和 MSC 中被玩家捡起、检查并讲解的普通 `DataPearl` 流程分开。入口见 [Oracle.cs.txt](../Builds/Research-FivePebbles-20261201/Oracle.cs.txt) 的 SS 构造分支、`SetUpMarbles()` 与 `CreateMarble()`（约 677–740、862–969 行）。

### 无玩家时人偶的默认动作

`SSOracleBehavior` 构造时把身体目标初始化在当前身体位置，并以 50/50 概率选 `Idle` 或 `Meditate`（`SSOracleBehavior.cs.txt:3157–3176`）。因此刚进入房间时有两类自主状态：

- **Idle：随机观察房间珠子。** `Move()` 每次从 `oracle.marbles` 随机抽一个目标；若珠子正绕人偶运行（`orbitObj == oracle`），或位于房间坐标 `(250,150)` 的 100 像素范围内，就清掉本次选择。其余目标会成为凝视点，人偶的身体目标设在珠子周围约 50 像素处。路径使用 `SetNewDestination()` 的三次贝塞尔段。到达路径终点后，每个更新步有 `0.005` 概率结束当前观察，随后再抽目标；`investigateAngle` 同时每步增加 1 度，所以观察位置会沿珠子外围缓慢调整，而非永久钉在单一坐标。见同文件 `4167–4200`、`4338–4350` 行。
- **Meditate：前往固定位置并闭眼。** 身体目标为房间格点 `(24,17)`，凝视点设在身体下方约 40 像素；图形层据 `EyesClosed` 进入闭眼表现。只有启用 MMF 时，才有每步 `0.001` 概率转回 Idle。标准 SS 没有 Idle→Meditate 的周期转换；该转换仅出现在 MSC 的 DM 人偶分支。见同文件 `4202–4213` 行。

`General_Idle` 的玩家发现逻辑需要当前房间内存在已实现玩家。若玩家缺席，初始 `Idle` / `Meditate` 会照常执行；此前为玩家行为设置的 `KeepDistance`、`Investigate`、`Talk` 会在 `Move()` 中因 `player == null` 回落到 Idle。通用 `FindPlayer()` 只选当前 Oracle 房间内的玩家，无人时把 `player` 设为 null。见 `SSOracleBehavior.cs.txt:3608–3675, 4215–4275` 与 [OracleBehavior.cs.txt](../Builds/Research-FivePebbles-20261201/OracleBehavior.cs.txt) `72–143` 行。

### 身体目标以外，底座也会自行移动

`Move()` 还为机械臂底座独立挑目标：房间 AI 就绪后，每步随机抽房间点；只有候选点非实心且 `BasePosScore` 至少改善 40 时，才更新 `baseIdeal`。处于 Meditate 或没有玩家时，评分朝房间格点 `(24,5)` 优化。`OracleArm.Update()` 再把这个位置投影到最近的房间边轨；底座目标稳定超过 30 步且偏离当前轨道位置 350 像素以上才开始滑动，接近 50 像素内停止。因此人偶身体可以停在冥想位置，机械臂底座仍沿墙移动。见 `SSOracleBehavior.cs.txt:4294–4320` 与 `Oracle.cs.txt:297–343`。

### 其余会改动人偶移动目标的输入

1. **玩家靠近与发现**：首次发现、距离变化和调查阶段会切换 `KeepDistance`、`Investigate`、`Talk` 等玩家相关目标；玩家离房后这些模式回到 Idle。具体分支受角色、是否已有 Mark、历史会面次数影响。
2. **剧情子行为**：授予 Mark、神经元流程、驱逐、会话与图片投影会直接切换移动模式或调用 `SetNewDestination()`。这是剧情脚本指定的位置目标，应与普通 Idle 漫游区分。子行为也能单独覆盖 `LookPoint`。
3. **MSC 珍珠检查**：`inspectPearl` 属于玩家物品检查/对话支线，触发扫描要求特定人偶/战役、Mark、动作阶段和玩家在房间等条件。标准 SS 分支过滤房间自带的 `PebblesPearl`；因此自带珠驱动的是 Idle 凝视与靠近，不会因为无人而启动珍珠讲解。入口见 `SSOracleBehavior.cs.txt:3903–3958`。
4. **物理扰动**：武器命中会对身体施加冲量并可能切换 SS 的驱逐/敌对动作；昏迷、痉挛等也会改变物理轨迹。这类位移属于受击/物理响应，与寻路目标分开。见 [Oracle.cs.txt](../Builds/Research-FivePebbles-20261201/Oracle.cs.txt) 的 `HitByWeapon()`、`Update()` 与 stun/spasm 处理。

### 对桌面版还原的含义

复刻“无鼠标互动”的默认感时，应把 Idle 的房间珠观察和 Meditate 的长时间定点视作两类可选基线；人偶身体目标与机械臂轨道底座应分开建模。珍珠观察的采样/退出是随机节奏，不应写成每帧追随指针；只要原版证据仍指向房间珠，就让鼠标输入只在互动状态中改变目标。完成数值移植前，需用同版本 SS_AI 连续录像核对初始状态比例、观察停留时长和底座自移动。
