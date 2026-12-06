# Rain World v1.11.8：五块卵石人偶与机械臂的运动因果链

调查对象：标准 `SS_AI` / `OracleID.SS` 分支。下文的“原版”只指本机 `RainWorld_Data/Managed/Assembly-CSharp.dll`，`StreamingAssets/GameVersion.txt` 为 `v1.11.8`，SHA-256 为 `b6be1d4e18ce219d21091b51564cb6a11c1e4106b41de903eb8e58849cb16fdb`。`Oracle.cs.txt` 来自该程序集的 ILSpy 11.2.0 导出；`SSOracleBehavior.cs.txt` 是同一程序集的既有导出。`PhysicalObject` 和 `BodyChunk` 的行号按本次 `ilspycmd -t PhysicalObject` / `-t BodyChunk` 输出，重新导出时可能变化。以下是静态源码结论，未把它称作逐帧实机观测。

## 结论

**VERIFIED**：常规清醒 SS 的主要运动链是 **行为层给目标 → `OracleArm.Update` 对身体块施加速度修正并独立选择滑轨基座 → `Joint.Update` 以已算出的基座和身体块位置解算关节**。机械臂类确实驱动身体块的 `vel`，因此“机械臂完全只跟随”不准确；但关节没有作为主体位置的物理源头，`Joint.Update` 的末端分支读取身体块位置并修正末端关节自身，没有把关节位置或速度回写给身体块。机械臂基座也由行为层的独立 `BaseGetToPos` 选边，不是身体拖着基座走。[Oracle.cs.txt](arm-evidence/Oracle.cs.txt) 749–780、278–299、339–344、380–383、151–169 行。

**CANDIDATE（架构归纳）**：桌面版若要保留原版因果关系，应用行为目标驱动人偶身体运动，以身体当前位置约束机械臂末端，再让基座沿屏幕边缘追随独立的基座目标；其中“目标驱动”应是速度/位置约束的渐进过程，不应理解为每帧把身体瞬移到目标。原版的实参、碰撞和帧率与桌面版不同，具体弹性与时间常数仍需渲染回放调节。

## 逐帧调用顺序

1. **VERIFIED**：`Oracle` 构造标准 SS 时建立两个 `BodyChunk`、一条长度 `9f`、`Type.Normal`、`elasticity=1f`、`weightSymmetry=0.5f` 的 **身体块之间** 的 `BodyChunkConnection`，再创建 `SSOracleBehavior` 和 `OracleArm`。[Oracle.cs.txt](arm-evidence/Oracle.cs.txt) 597–601、633–654、701–718 行。
2. **VERIFIED**：`Oracle.Update(bool eu)` 先调用 `base.Update(eu)`；`PhysicalObject.Update` 在其中依次运行两个 `BodyChunk.Update()`、再运行 `BodyChunkConnection.Update()`。`BodyChunk.Update` 在通常分支用 `pos += vel` 积分；连接类按两块距离对**两块身体的** `pos` 和 `vel` 做对称修正。这条连接不是机械臂关节与人偶间的连接。[Oracle.cs.txt](arm-evidence/Oracle.cs.txt) 749–751、651–654 行；本机 `ilspycmd -t PhysicalObject` 的 `Update` 478–489 行及 `BodyChunkConnection.Update` 60–74 行；`ilspycmd -t BodyChunk` 的 `Update` 186–198、233–247 行。
3. **VERIFIED**：随后 `Oracle.Update` 在清醒时运行 `oracleBehavior.Update(eu)`，再运行 `arm.Update()`；`arm.Update()` 最后按索引依次运行四个 `joints[l].Update()`。这说明新加到 `bodyChunks[*].vel` 的常规目标牵引在该次 `PhysicalObject.Update` 后发生，身体位置通常在下一次实体更新才积分；`Joint.Update` 本次已读取当前身体位置。[Oracle.cs.txt](arm-evidence/Oracle.cs.txt) 760–780、380–383 行。
4. **VERIFIED**：`SSOracleBehavior.Update` 根据子行为和移动模式维护轨迹。`SetNewDestination` 保存 `lastPos=currentGetTo`、`nextPos` 与 Bezier 控制柄；`Update` 推进 `pathProgression` 并写 `currentGetTo=Custom.Bezier(...)`，稍后调用 `Move()` 选择/刷新下一目的地和 `baseIdeal`。`OracleGetToPos` 读取 `currentGetTo`（特定 floaty 条件可换 `nextPos`）并执行房间约束；`BaseGetToPos` 返回 `baseIdeal`；`GetToDir` 由移动模式决定。[SSOracleBehavior.cs.txt](../Builds/Research-FivePebbles-20261201/SSOracleBehavior.cs.txt) 3122–3150、3551–3569、3888、4167–4307、4338–4344 行。

## 身体、基座、关节各自的作用

- **VERIFIED｜身体牵引**：普通 SS 且 `Consious` 时，`OracleArm.Update` 先把每个身体块 `vel` 乘 `0.4f`；`bodyChunks[0]` 朝 `OracleGetToPos` 加速度（系数 `6.2f * num`），其余身体块按 `OracleGetToPos`、`GetToDir` 和身体块连接长度加速度（`3.2f * num`）。`num` 可受 MSC `dazed` 调制。这是机械臂类中真正改变身体运动的代码，但输入来自行为目标，不来自关节端点或基座的反作用。[Oracle.cs.txt](arm-evidence/Oracle.cs.txt) 278–296 行。
- **VERIFIED｜基座独立目标**：同一 `Update` 读取 `BaseGetToPos`，计算它到四边轨道投影的最近点；超过距离阈值且 `consistentBasePosCounter > 30` 时移动 `framePos`。`SSOracleBehavior.Move` 单独更新 `baseIdeal`，与 `currentGetTo` 是不同字段。`BaseGetToPos` 并非末端关节推算出来。[Oracle.cs.txt](arm-evidence/Oracle.cs.txt) 297–344 行；[SSOracleBehavior.cs.txt](../Builds/Research-FivePebbles-20261201/SSOracleBehavior.cs.txt) 3023–3033、3135、4294–4307 行。
- **VERIFIED｜关节跟随与内部约束**：第 0 关节直接贴 `BasePos(1f)`；中间关节由自身 `vel`、IK 候选、碰撞以及相邻关节长度约束更新。末端关节 `next == null` 时读取 `bodyChunks[1].pos` 生成目标，再读取 `bodyChunks[0].pos` 修正自己的 `pos` 和 `vel`；该分支没有写 `bodyChunks`。约束分支只写当前/下一 `Joint` 的 `pos`/`vel`。[Oracle.cs.txt](arm-evidence/Oracle.cs.txt) 79–169 行。
- **VERIFIED｜反馈边界**：行为并非完全不知道机械臂状态：`allStillCounter` 的条件读取 `!oracle.arm.baseMoving`，ShowMedia 位置评分也读取关节位置。这是行为决策层对臂状态的反馈，不等同于“关节物理直接牵引身体”。[SSOracleBehavior.cs.txt](../Builds/Research-FivePebbles-20261201/SSOracleBehavior.cs.txt) 3598–3605、831–833 行。
- **VERIFIED｜其他分支**：`RM`、`SL`/Moon 等在 `OracleArm.Update` 内有不同身体牵引系数或条件；标准 SS 的 `6.2f/3.2f` 路径不能无条件套用到这些房间。[Oracle.cs.txt](arm-evidence/Oracle.cs.txt) 262–279、365–379 行。

## 待核对的外观问题

- **UNRESOLVED**：这些静态方法只确定力和调用方向；尚无本次新录制的 `SS_AI` 连续帧证明某段录像中人偶、基座和关节各自开始移动的精确先后。若要调桌面版节奏，应另以同一路径连续帧测量。
- **UNRESOLVED**：本次未用运行时 instrumentation 分离碰撞、外部抓取、剧情脚本等额外受力的大小。上述结论限定于已查的方法和标准清醒 SS 路径。

## 与当前桌面版的对照

- **VERIFIED**：`SSOraclePetBrain` 每个 40 Hz 步先由 `AdvanceRoomPath` 推进 Bezier 目标，再由 `SimulateBody` 按目标更新 `bodyVelocity`，并直接写 `transform.position`。`[DefaultExecutionOrder(-100)]` 使其 `Update` 早于机械臂的 `[DefaultExecutionOrder(10)]`。[SSOraclePetBrain.cs](../Assets/Scripts/SSOraclePetBrain.cs) 3、143–150、376–386、434–447 行；[OracleArm.cs](../Assets/Scripts/MechanicalArm/OracleArm.cs) 5、99–103 行。
- **VERIFIED**：桌面机械臂在自己的 `Update` 中读取已推进的身体位置、拖拽请求或 `brain.Destination`；沿轨移动底座并规划末端。若跨边路线正在进行、正在拖拽或末端超伸，它再按 `LimitReach` 写回人偶 `transform.position`。这造成一般运动由脑脚本先写身体、特定状态由机械臂后写身体的双写入路径。[OracleArm.cs](../Assets/Scripts/MechanicalArm/OracleArm.cs) 99–159、329–426、436–502 行；[PuppetDrag.cs](../Assets/Scripts/PuppetDrag.cs) 63–86、99–120 行。
- **VERIFIED**：当前跨边路线是桌面矩形适配：底座保存路线方向和周长终点，人偶末端按可达走廊渐进；这解决长宽比造成的超伸与路线反转，但并不是原版 `SSOracleBehavior` 的逐字逻辑。[OracleArm.cs](../Assets/Scripts/MechanicalArm/OracleArm.cs) 436–502 行；[桌面路线记录](desktop-carriage-rail-research.md)。

## 对下一轮实现的约束与选择

1. **CANDIDATE（贴近原版的实现）**：保留行为层分别输出身体目标和底座目标，由单一固定步控制器先计算底座可行位移、再更新身体速度与可达位置、最后解算并绘制关节。身体速度可以沿用原版阻尼与目标加速度的节奏，但桌面矩形的可达走廊要在积分前参与规划。这样人偶不会先走到机械臂达不到的地方，再被末端硬拉回；同时不把“关节对人偶施力”冒充原版机制。
2. **CANDIDATE（按机械臂作唯一动力源）**：把身体位置完全由末端关节正向求得，轨道电机与关节电机决定运动。此设计符合“臂驱动人偶”的物理直觉，但与已查 `OracleArm.Joint.Update` 的数据流不同；它会改变加速、滞后及碰撞表现，属于桌面版新机制，实施前需要明确选择。
3. **UNRESOLVED（视觉验收）**：既有仰望皓月录像在 `00:09.50–00:10.00` 可见人偶附近杆件运动而底座尚静止，`00:10.50–00:12.00` 底座才转向并沿底边移动；这是不同角色/房间且视频游戏版本未核实的可见顺序，不能证明原版身体所受力的来源。[既有录像记录](rain-world-arm-cable-reconstruction.md) 第 33 行。下一轮应用标准 SS 片段与桌面同路径回放逐帧对齐身体、根座、末端的位移和速度。

## 复核命令

```powershell
$dll = 'D:\SteamLibrary\steamapps\common\Rain World\RainWorld_Data\Managed\Assembly-CSharp.dll'
Get-FileHash -LiteralPath $dll -Algorithm SHA256
Get-Content -LiteralPath 'D:\SteamLibrary\steamapps\common\Rain World\RainWorld_Data\StreamingAssets\GameVersion.txt'
ilspycmd -t PhysicalObject $dll
ilspycmd -t BodyChunk $dll
ilspycmd -t SSOracleBehavior $dll
```

## 2026-12-04 桌面版运动链实现与回放

- **VERIFIED（实现）**：`SSOraclePetBrain.Update` 现在只推进 Bezier 行为目标、选择互动和独立基座候选；`BodyGoal` 暴露原来的 floaty/`currentGetTo` 选择，常规运动不再写根节点位置。[SSOraclePetBrain.cs](../Assets/Scripts/SSOraclePetBrain.cs)。
- **VERIFIED（运动顺序）**：`OracleArm.Update` 在每个 40 Hz 步先按原版的旧速度积分，再把身体速度乘 `0.4f` 并朝行为目标加 `6.2` game-pixel/tick 的有界加速度；随后用实际身体位置更新关节。人偶位置由此控制器统一写入，拖拽作为桌面输入走有界速度路径。[OracleArm.cs](../Assets/Scripts/MechanicalArm/OracleArm.cs)。
- **VERIFIED（桌面约束）**：四边轨道仍贴可见屏幕；跨上下边时保留已验证的路线锁定和可达走廊。底座下一步还检查人偶真实末端的可达性；渲染根座与固定步根座错位时，最终末端被约束到当前可达范围。[OracleArm.cs](../Assets/Scripts/MechanicalArm/OracleArm.cs)。
- **VERIFIED（Windows 回放）**：Unity `6000.4.8f1` 的临时播放器构建日志为[Build.log](../Builds/SourceMotion-20261204/Build.log)，包含 `Build Finished, Result: Success.`。四组透明窗口实机录制分别在[底→顶](../Builds/SourceMotion-20261204/BottomToTopNoCursor/)、[顶→底](../Builds/SourceMotion-20261204/TopToBottomClearCursor/)、[侧边停稳](../Builds/SourceMotion-20261204/SideRouteClearCursor/)和[拖拽松手](../Builds/SourceMotion-20261204/DragRelease/)；每组保留逐帧 PNG、`arm-pose.csv` 与 `Player.log`。代表帧：[侧边停稳](../Builds/SourceMotion-20261204/SideRouteClearCursor/frame-0039.png)、[跨边中段](../Builds/SourceMotion-20261204/BottomToTopNoCursor/frame-0028.png)、[松手后](../Builds/SourceMotion-20261204/DragRelease/frame-0035.png)。
- **VERIFIED（轨迹验收）**：`python Tools/verify_source_motion.py Builds/SourceMotion-20261204` 退出 0。四组末端误差最大 0、杆段弦长比最大 1、跨边反向步数 0、可见轨道速度上限约 9.036 world units/s；自动运动单帧位移最大 0.135，拖拽最大 0.325。四组录制均在 2560×1440 上完成。[验证脚本](../Tools/verify_source_motion.py)。
- **UNRESOLVED（严格等价边界）**：桌面版身体仍以单个根 Transform 承载；原版的两个 `BodyChunk`、它们之间的 `BodyChunkConnection`、实际房间碰撞及原版独立 `BasePosScore` 的所有模式尚未逐项复刻。机械臂关节不向身体回写反作用力这一核心因果关系已对齐，矩形屏幕轨道与鼠标拖拽属于桌面适配。原版录像版本及本轮其他分辨率的逐帧对照仍待确认。
- **VERIFIED（发布）**：验证过的临时 Windows 构建已移入 `Iterator_Build/DesktopIterator.exe`，上一版构建保存在 `C:/Users/47317/AppData/Local/Temp/DesktopIterator-before-source-motion-20261204/`。安装位置的播放器再次以透明窗口运行，退出码 0，截图、CSV 和日志保存在[ReleaseCheck](../Builds/SourceMotion-20261204/ReleaseCheck/)；项目内只保留一个 `DesktopIterator.exe`。

本轮脚本备份在 `Builds/SourceMotion-20261204/Backups/`。恢复 `OracleArm.cs.bak` 和 `SSOraclePetBrain.cs.bak` 可撤销本轮运动代码；上一版播放器目录可从上面的系统临时备份恢复。

## 2026-12-05 满伸与持续外移的抽搐修复

- **VERIFIED（参考边界）**：原版依据仍为本机 Rain World `v1.11.8` 标准 `SS_AI` / `OracleID.SS` 程序集（SHA-256 见文首）。`OracleArm.Update` 通过身体速度牵引人偶，基座独立选择四边滑轨位置，`Joint.Update` 读取身体位置解关节；原版关节没有把物理反作用写回身体。已有仰望皓月录像 `00:09.50–00:12.00` 仅补充可见的杆件先动、基座后动顺序，其游戏版本与 SS 房间配置未确认。故桌面版的满伸余量是矩形屏幕适配，不能称作原版常数。
- **VERIFIED（故障定位）**：旧桌面版的侧向长距离路线在底座继续移动时，只用路线目标检查下一轨道位置；真实身体连接点有时已超出新根座的可达圆，随后 `LimitReach` 将人偶投回，形成一帧可见突跳。故障回放与修复回放保存在 `Builds/ReachLimit-20261205/`，包括每帧图像、`arm-pose.csv` 和 `Player.log`。
- **VERIFIED（实现）**：`OracleArm.MoveCarriage` 在常规轨道移动和跨边路线两条分支，都先检查**真实末端**对下一根座的可达性。`OracleArm.Update` 把控制半径设为杆长总和减去一固定步底座行程及姿态余量；`AdvanceBody` 先把目标限制在内层可达圆，再积分速度、约束身体位置，最后解算并绘制关节。渲染根座与固定步根座仍保持独立，渲染时如有超界则修正实际末端。`PreviewCapture` 记录身体可达投影和渲染修正次数。
- **VERIFIED（Windows 回放）**：Unity `6000.4.8f1` 临时播放器构建日志 `Builds/ReachLimit-20261205/Build-final.log` 含 `Build Finished, Result: Success.`。`Final2` 中 2560×1440 透明窗口的底→顶、顶→底、侧边停稳、拖拽松手四组连续帧均通过 `Tools/verify_source_motion.py` 与 `Tools/verify_reach_margin.py`；根座到末端最大距离分别为 `5.3454 / 5.3314 / 5.2828 / 4.0684`，总杆长 `5.7`，近硬极限帧数均为零。侧向回放最大身体单帧位移 `0.065`，四组末端分离为零，跨边反向步数为零；侧向回放的 `bodyReachProjections` 和 `renderReachCorrections` 最终值均为零。代表帧：`Final2/SideRouteClearCursor/frame-0028.png`，运动与停稳帧及 CSV 保留在同目录。
- **VERIFIED（发布）**：已将临时目录 `C:/Users/47317/AppData/Local/Temp/DesktopIterator-ReachLimitFinal-20261205/` 中核对过的播放器覆盖到 `Iterator_Build/`；旧目录备份在 `C:/Users/47317/AppData/Local/Temp/DesktopIterator-before-reach-limit-20261205/`。安装后透明窗口的截图、连续帧、CSV 与日志位于 `Builds/ReachLimit-20261205/ReleaseCheck/`。项目内仅 `Iterator_Build/DesktopIterator.exe` 为可运行播放器。
- **UNRESOLVED（严格外观等价）**：本次验证了杆长、连接和轨道运动约束，尚未逐帧对齐原版 SS_AI 的同一路径录像；原版碰撞、双身体块和特殊行为模式仍按文首边界处理。

回滚代码：将 `Builds/ReachLimit-20261205/Backups/OracleArm.cs.bak` 还原到 `Assets/Scripts/MechanicalArm/OracleArm.cs`，将同目录的 `PreviewCapture.cs.bak` 还原到 `Assets/Scripts/Diagnostics/PreviewCapture.cs`。回滚播放器：将上述系统临时备份目录覆盖到 `Iterator_Build/`。

## 2026-12-05 底座接近满伸时的停走修复

- **参考与适配边界**：游戏代码仍以本机 Rain World `v1.11.8` 标准 `SS_AI` / 五块卵石程序集为准（哈希与方法证据见文首）；其身体块先积分，`OracleArm.Update` 随后更新基座并解关节。仰望皓月录像 `00:09.50–00:12.00` 可见杆件先动、底座后动，但录像的游戏版本及房间参数未确认。桌面录制为 Unity `6000.4.8f1`、2560×1440 透明窗口；实际可见屏幕四边对应桌面滑轨。底座的一步位移被可达圆截短属于矩形桌面适配，不是原版逐字参数。
- **故障帧与原因**：上一版 `Builds/ReachLimit-20261205/Final2/BottomToTopNoCursor/arm-pose.csv` 中，约 `0.80–1.05 s` 的人偶仍向上移动，底座却多步停在同一轨道位置。脚本 `Tools/verify_carriage_smoothness.py` 在接近满伸、底座应移动的样本中测得最长连续停步 `7`。原因是底座以前只接受一整个 `9/40` 世界单位的下一步：即使当前仍有一小段可达行程，整步末端不合格便完全停止，待身体移动后又走完整步。
- **修复**：`OracleArm.Update` 的 40 Hz 步先使身体按既有速度与可达走廊更新，再尝试移动底座，符合上述原版身体积分先于基座的顺序。`MoveCarriage` 对跨边路线和常规轨道移动都计算本步实际可达的最大行程；整步可行时照常走，超界时用二分求可行的部分行程。真实末端连接检查及满伸姿态余量继续生效，关节仍以最终根座和实际身体位置解算。
- **回放与验收**：`Builds/CarriageSmooth-20261205/Verified10/` 保留底→顶、顶→底、侧边停稳、快速拖拽松手四组 10 fps PNG、逐帧 `arm-pose.csv` 与 `Player.log`。三条自主路径接近满伸时的最长连续停步均为 `0`；四组均通过 `Tools/verify_source_motion.py` 和 `Tools/verify_reach_margin.py`，末端误差 `0`、杆段弦长比 `1`、轨道最大速度约 `9.033` 世界单位/秒、硬杆长附近采样 `0`。代表帧：`Verified10/BottomToTopNoCursor/frame-0018.png`、`Verified10/SideRouteClearCursor/frame-0010.png`。此验收针对底座停走、连接与可达性；没有声称原版录像的每帧节奏已完全重合。
- **构建与发布**：`Builds/CarriageSmooth-20261205/Build.log` 含 `Build Finished, Result: Success.`；临时播放器位于 `C:/Users/47317/AppData/Local/Temp/DesktopIterator-CarriageSmooth-20261205/`。已覆盖 `Iterator_Build/`，其程序集 SHA-256 为 `46A017066C23D468A8EECD7A4E310F99D1CA98956089B419FF8027F431972AC3`；安装后透明窗口截图和日志在 `Builds/CarriageSmooth-20261205/ReleaseCheck/`。旧播放器备份在 `C:/Users/47317/AppData/Local/Temp/DesktopIterator-before-carriage-smooth-20261205/`，本轮代码备份在 `Builds/CarriageSmooth-20261205/Backups/`。项目内仅保留一个可运行的 `Iterator_Build/DesktopIterator.exe`。
