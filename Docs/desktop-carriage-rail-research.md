# 四边滑轨在桌面矩形中的路径连续性：源码核对

## 证据边界

- **VERIFIED（程序集身份）**：本地证据包记录 Rain World `v1.11.8` 的 `RainWorld_Data/Managed/Assembly-CSharp.dll`，SHA-256 `b6be1d4e18ce219d21091b51564cb6a11c1e4106b41de903eb8e58849cb16fdb`，以 `ilspycmd 11.2.0` 导出 `Oracle.cs.txt`。下述“原版”只指这个已记录的程序集，不外推到录像未核实的游戏版本。[证据包](arm-evidence/README.md)、[校验值](arm-evidence/assembly-sha256.txt)、[既有 REA 记录](rain-world-arm-cable-reconstruction.md)。
- **VERIFIED（当前工程）**：本项目的人偶是五块卵石；场景相机为正交投影，`orthographic size = 3.9`；臂杆配置为 `carriageSpeed = 9`、`carriagePivotInset = 0.27`、四段长度 `3/1.5/0.9/0.3`。[MainScene.unity](../Assets/Scenes/MainScene.unity) 第 636–648、1802–1803 行。
- **VERIFIED（实机路径）**：本轮用现有 `Iterator_Build/DesktopIterator.exe` 和 `PreviewCapture` 在 2560×1440 透明窗口中录制了底边 `(0,-3.2)` → 顶边 `(0,3.2)`，以及顶端 `x=0.3` 的对照；帧、逐步 `arm-pose.csv`、播放器日志保存在 `Builds/RailResearch-20261204/`。这两次固定目标回放没有出现持续的往返抽搐，但已显示路线二义性和人偶侧向被拉走。
- **UNRESOLVED（抽搐的具体触发帧）**：当前记录未包含连续抖动的顶端目标或用户操作的原始回放，故还不能把某次目视抽搐归因到单一分支。下文把直接记录、数学推导与待证实触发机制分开。

## 原版 `OracleArm` 的轨道事实

- **VERIFIED**：标准四角依次是房间 tile 中心 `(10,31) → (38,31) → (38,3) → (10,3)`，所以 SS 标准框的横纵跨度同为 28 tile。源码还有 SL、CL、RM、Rubicon 专属分支，不能把标准框概括为所有 Oracle 房间。[Oracle.cs.txt](arm-evidence/Oracle.cs.txt) 第 194–235 行。
- **VERIFIED（长度量纲）**：原版四段 `Joint.totalLength` 依次为 `300/150/90/30` game px，和为 `570 px`；按每 tile 20 px，标准轨道单边是 `28 × 20 = 560 px`。桌面场景四段和为 `5.7 world unit`，更新时最大触及距离还减去 `0.09`，即 `5.61`；相机可见高度是 `2 × 3.9 = 7.8`。桌面轨道高度因此超过整臂标称长度，原版标准框单边则略短于整臂标称长度。[Oracle.cs.txt](arm-evidence/Oracle.cs.txt) 第 55–75、201–205 行；[OracleArm.cs](../Assets/Scripts/MechanicalArm/OracleArm.cs) 第 34–35、99–101 行；[MainScene.unity](../Assets/Scenes/MainScene.unity) 第 644–648、1802–1803 行。
- **VERIFIED**：常规 SS 的 `Update` 从 `oracleBehavior.BaseGetToPos` 出发，分别求四边上的截断投影，选欧氏距离严格更小的一边，再把该边位置编码成 `0..4` 的 `num3`。侧边参数用纵坐标插值，顶、底边参数用横坐标插值。Rubicon 分支会跳过或限制部分边。[Oracle.cs.txt](arm-evidence/Oracle.cs.txt) 第 297–338 行。
- **VERIFIED**：移动启停取决于当前位置到目标投影的直线距离：启动阈值 350 game px，移动中停止阈值 50 game px，且 `consistentBasePosCounter > 30`。移动步进是 `Mathf.MoveTowardsAngle(framePos * 90f, num3 * 90f, 1f) / 90f`，即每次 `Update` 最多走 1° 参数角，`BasePos` 绘制时在前后两次 `framePos` 之间插值。[Oracle.cs.txt](arm-evidence/Oracle.cs.txt) 第 189–192、339–344 行。
- **VERIFIED**：`OnFramePos` 在各边的中段直接线性插值，靠近每个角时使用 `num2 = 0.1` 的参数窗口形成圆角；圆角尺度 `num3` 固定取水平跨度的 10%，在原版标准正方形上也等于竖直跨度的 10%。`BaseDir` 在同样的 `0.1` 参数窗口使用球面插值转向。[Oracle.cs.txt](arm-evidence/Oracle.cs.txt) 第 386–438、441–514 行。
- **CANDIDATE（推导）**：`MoveTowardsAngle` 让原版从底边中点 `framePos ≈ 2.5` 到顶边中点 `≈ 0.5` 同样面临恰好 180° 的路线二选一；源码自身没有专门存储“选定左侧／右侧路径”的字段。是否发生视觉反复，仍取决于 `BaseGetToPos` 的实际波动和 `consistentBasePosCounter`。[Oracle.cs.txt](arm-evidence/Oracle.cs.txt) 第 179–185、297–344 行。

## 当前桌面实现与差异

- **VERIFIED**：只要主相机为正交相机，`RefreshRoomFrame` 就直接采用可见 viewport 的四角，而不是把 28×28 tile 框按等比摆在其中；因此在 16:9 窗口，轨道宽高比成为 16:9。未取得相机时才会回退到 tile 坐标。[OracleArm.cs](../Assets/Scripts/MechanicalArm/OracleArm.cs) 第 371–397 行；[MainScene.unity](../Assets/Scenes/MainScene.unity) 第 1802–1803 行。
- **VERIFIED**：`ClosestTrackPosition` 逐边求距离平方最小的投影，遇到严格相等保留先遇到的边；`DistanceOnTrack` 将每一边的 `0..1` 参数按其实际世界长度转成周长距离；`TrackDelta` 将目标差归一到 `[-P/2, P/2)`，因此精确半周时选负方向。[OracleArm.cs](../Assets/Scripts/MechanicalArm/OracleArm.cs) 第 509–581 行。
- **VERIFIED**：桌面版每 1/40 秒以 `carriageSpeed * Step` 限制沿轨位移。常规目标有 0.18 秒候选稳定期和启停阈值；当末端到当前底座超过最大触及长度时，`atReachLimit` 分支直接更新 `carriageGoal`，不经过候选稳定期。这里的 `goal` 是每一步重新投影出来的目标。[OracleArm.cs](../Assets/Scripts/MechanicalArm/OracleArm.cs) 第 64–68、83–120、300–368 行。
- **VERIFIED**：桌面版 `FramePosition` 的轨道接触点走硬直角边；底座枢轴由前后各 0.42 world unit 的轨道接触点推得切线，再沿内法线偏移 0.27 unit。原版 `OnFramePos` 则让底座位置自身绕圆角，`BaseDir` 与之同步转向。因此目前“接触点连续”和“枢轴曲线连续”是两套不同的几何规则。[OracleArm.cs](../Assets/Scripts/MechanicalArm/OracleArm.cs) 第 577–605 行；[Oracle.cs.txt](arm-evidence/Oracle.cs.txt) 第 386–514 行。
- **VERIFIED**：桌面脑逻辑提供独立的静置底座目标和稳定标志；只有在未超伸、静置目标对末端仍可达时，`MoveCarriage` 才采用该目标。静置目标的稳定计数须超过 30 个 40 Hz tick；超伸时优先走末端最近投影。[SSOraclePetBrain.cs](../Assets/Scripts/SSOraclePetBrain.cs) 第 480–504 行；[OracleArm.cs](../Assets/Scripts/MechanicalArm/OracleArm.cs) 第 300–345 行。

## 透明窗口复测：下边缘到上边缘

- **VERIFIED**：`BottomToTop/arm-pose.csv` 在底端 `(0,-3.2)` 静置约 1.5 秒后将目标设为顶端 `(0,3.2)`；底座接触点从底边中部经左下角、左边、左上角到顶边中部，单次轨迹没有沿屏幕内部走直线。`frame-0019.png` 对应约 2.744 秒，记录 `track=3.00738`、人偶 `bodyX=-2.77773`，即请求的中线位置被触及约束拉向左侧；该次轨迹的最大 `|bodyX|` 为 2.77773 world unit，末端连接误差最大为 0。见[逐帧截图](../Builds/RailResearch-20261204/BottomToTop/frame-0019.png)与[轨迹](../Builds/RailResearch-20261204/BottomToTop/arm-pose.csv)。
- **VERIFIED**：保持同一初始底端位置，把顶端目标仅改成 `x=0.3` 后，`BottomToTopXPlus03/arm-pose.csv` 在约 1.802 秒记录 `contactX=+2.49114`、`track=2.32035`；中心目标那次的同时间记录为 `contactX=-2.51083`、`track=2.68107`。这说明目标位于顶边中线附近时，路线可在左、右两侧之间切换。`x=0.03` 的附加试验仍走左侧，因此**不能**把实际切换阈值断言为精确的 x=0；末端附件偏移和当帧动画会影响输入投影。见[对照轨迹](../Builds/RailResearch-20261204/BottomToTopXPlus03/arm-pose.csv)。
- **VERIFIED（几何约束）**：屏幕半宽为 `13.8667/2=6.9333` world unit；侧边底座枢轴向内偏移 0.27 后，距中线至少约 `6.6633`，而末端可达上限为 `5.61`。底座经过侧边中段时，请求人偶保持在 x=0 与固定杆长、不断开连接三者无法同时满足；至少需要约 `1.0533` world unit 的侧向让位，再加动画余量。原版标准轨道半边为 280 game px、整臂 570 game px，不存在同一宽度缺口。依据：[当前代码](../Assets/Scripts/MechanicalArm/OracleArm.cs) 第 99–101、591–605 行、[场景值](../Assets/Scenes/MainScene.unity) 第 640–648、1802–1803 行、[原版关节及框尺寸](arm-evidence/Oracle.cs.txt) 第 55–75、194–205 行。

## “底边到顶边”抽搐的可检验成因

1. **CANDIDATE（最强）**：在矩形中心线附近，底边中点的周长坐标是 `W + H + W/2`，顶边中点是 `W/2`，相差恰好 `P/2 = W + H`。目标在顶边中点右侧微动 `ε` 时，`TrackDelta` 给负向约 `-P/2 + ε`；左侧微动时给正向约 `P/2 - ε`。若末端处于超伸状态，逐 tick 重写目标使运动方向跨中心线翻转，表现为底座来回小步。16:9 窗口与原版正方形都具有半周二义性；桌面版的 `5.61` 触及上限小于 `7.8` 轨道高度，而且超伸分支跳过候选稳定期，因此从底到顶的操作更可能进入即时改目标状态。依据：[OracleArm.cs](../Assets/Scripts/MechanicalArm/OracleArm.cs) 第 99–101、300–368、509–574 行；[Oracle.cs.txt](arm-evidence/Oracle.cs.txt) 第 55–75、201–205、297–344 行；[MainScene.unity](../Assets/Scenes/MainScene.unity) 第 644–648、1802–1803 行。
2. **CANDIDATE**：当前轨道对靠近角的目标只看四边最近欧氏投影，顶边和侧边的最佳边会在等距界线瞬间切换。运动目标虽在角点空间相接，`goal` 的参数编码及下一步选取的最短周长方向可能突变；若同时接近半周二义线，就会放大为方向切换。依据：[OracleArm.cs](../Assets/Scripts/MechanicalArm/OracleArm.cs) 第 509–542 行。
3. **CANDIDATE**：到角时接触点的路径位置连续，但切线是 `±0.42` 窗口估算，枢轴再偏移 0.27；底座绘制或臂根所看的枢轴速度可能与接触点速度短暂不一致。它适合解释过角附近的小幅姿态突变，单独解释整段上下跨越的往返抽搐证据较弱。依据：[OracleArm.cs](../Assets/Scripts/MechanicalArm/OracleArm.cs) 第 577–605 行。

## 建议方案：保留贴屏幕边缘的轨道，重做路线决策与人偶路径

1. **轨道仍用屏幕四边**：保留当前可见矩形的接触点、等速弧长参数以及原版四边/过角的外观节奏；不把屏幕裁成正方形，也不在内部设置不可见滑轨。将 `s` 作为连续的周长距离状态，渲染时才取模。目标侧、路径方向和当前进度独立保存。
2. **跨边时锁定左/右绕行路线**：在一次底→顶或顶→底过渡开始时比较两条候选路线的底座行程、末端可达性和人偶侧向位移；对称时继承上次方向，初次用固定偏好。过渡期间保持同侧，不因为顶端目标的微小 x 波动重新选择另一半周。只有目标持续改变到足以改变路线成本、或用户明确反向拖动时才重规划；阈值和驻留时间按**世界距离与秒**定义。`atReachLimit` 仍可立即启动，但不得每 tick 改写为反向路线。
3. **人偶与底座联合规划**：自主移动先生成一条可达走廊，而非让人偶直穿中线后再被 `LimitReach` 突然推走。选择绕行侧后，在侧边段加入平滑的横向让位：理论下限是 `max(0, W/2 - inset - reach)`，当前屏幕约 1.0533 unit；实际走廊再加安全余量。让位应在底座进入侧边前逐渐完成，到顶边后逐渐回归目标 x。每个时间步同时检查枢轴→末端距离、四段长度、屏幕边界和缆线余量。用户快速拖拽时，光标仍是期望目标，但人偶按可达走廊追随，允许有限滞后而保持末端连接。
4. **处理角部姿态**：底座接触点始终贴边，枢轴与支架的切线在角部使用连续曲率插值；单独记录接触点和枢轴的速度，以免“轨道位置连续、外观却跳一下”。这一步在路线锁定后验证，避免掩盖主要的路线翻转。

这套方案改变的是桌面矩形上的**路径规划**，不是原版臂杆长度和贴图。实际绕行方向与让位量应由整段回放校准，不把 1.0533 当作所有分辨率的常数。

## 后续证据判据

- **UNRESOLVED**：需要在同一 Windows 透明窗口构建中记录连续帧的 `currentTrackPos`、`carriageGoal`、`TrackDelta`、`atReachLimit`、请求末端的 `x/y`、接触点和枢轴位置，并与同路径视频帧对应。若 `TrackDelta` 在约 `±P/2` 之间反号且底座每 tick 反向，成因 1 成立；若只有角附近枢轴突变而 `TrackDelta` 符号稳定，优先检查成因 3。验收路径沿用[开发约定](../AGENTS.md)的“静置 → 移到侧边 → 停稳”和快速拖拽/松手。
- **回归路径**：2560×1440 的底中→顶中、顶中→底中，以及顶端目标 x 在中线两侧小幅交替；再测 1920×1080 和 3440×1440、四角跨越、快速拖拽与松手。记录底座是否反向抖动、周长位移是否越过 `carriageSpeed` 上限、人偶是否突然侧跳、末端误差和各杆弦长比，并逐帧核对角部姿态与主缆余摆。版本和屏幕尺寸必须附在每段回放上。

## 2026-12-04 桌面实现与验收

- **VERIFIED（代码）**：[OracleArm.cs](../Assets/Scripts/MechanicalArm/OracleArm.cs) 在对边过渡开始时选定沿周长的方向和未取模终点，过渡期间沿同一方向推进；同一段路线的人偶引导也锁定该终点。目标大幅改变的主动拖拽可以重规划。轨道接触点仍在可见矩形边缘，四段长度与贴图保持原值。
- **VERIFIED（可达走廊）**：人偶位置按当前和下一步底座枢轴的可达圆盘逐步移动；当下一步枢轴仍超出触及范围，底座等待人偶进入走廊。自动路径每 40 Hz 步最多移动 0.15 world unit，拖拽追随上限为 0.325；渲染前先激活跨边状态，避免固定步间隔的首次跳帧。渲染底座按 `Time.unscaledDeltaTime` 限速，接触点和根枢轴仍使用已有角部切线插值。参数按 world unit 和秒计算，随视口宽高自动变化。
- **VERIFIED（诊断）**：[SSOraclePetBrain.cs](../Assets/Scripts/SSOraclePetBrain.cs) 暴露活动路径终点；[PreviewCapture.cs](../Assets/Scripts/Diagnostics/PreviewCapture.cs) 可复现自主路由和顶端左右扰动，CSV 追加路线状态与请求位置。静置/拖拽原有参数仍可使用。
- **VERIFIED（构建）**：Unity `6000.4.8f1` Windows 透明窗口播放器的最终构建日志为 `Builds/CarriageRoute-20261204/Build-locked-body.log`；更新渲染时间限速后重新构建的日志为 `Builds/CarriageRoute-20261204/Build-unscaled-render.log`，均记录 `Build Finished, Result: Success`。最终播放器的五组回放在 `Builds/CarriageRoute-20261204/VerifiedBottomToTop/`、`VerifiedTopToBottom/`、`VerifiedJitterTop/`、`VerifiedAutonomous/`、`VerifiedDragRelease/`，各目录保留逐帧 PNG、`arm-pose.csv` 和 `Player.log`。
- **VERIFIED（轨迹）**：`python Tools/verify_carriage_route.py Builds/CarriageRoute-20261204` 对五组实机 CSV 退出 0。每组末端连接误差最大 0、杆段弦长比最大 1、跨边阶段反向步数 0；以 CSV 舍入后的轨道坐标计算，最大可见周长速度约 9.033 world units/s。上下路径到达 `(0,±3.2)`；顶端目标以 ±0.3 world unit、每秒 8 次交替时路线仍锁定同一方向。底→顶代表帧为[侧边让位](../Builds/CarriageRoute-20261204/VerifiedBottomToTop/frame-0025.png)，反向代表帧为[侧边下降](../Builds/CarriageRoute-20261204/VerifiedTopToBottom/frame-0025.png)，松手代表帧为[连接与缆线](../Builds/CarriageRoute-20261204/VerifiedDragRelease/frame-0035.png)。
- **UNRESOLVED（覆盖范围）**：目前实机屏幕为 2560×1440。1920×1080、3440×1440 及真实鼠标连续跨屏拖动尚无同等级回放；数学参数按当前 viewport 动态计算，但这些分辨率的视觉节奏仍需现场核对。原版录像的具体游戏版本仍未确认。
- **VERIFIED（发布检查）**：最终播放器已移到 `Iterator_Build/DesktopIterator.exe`；原运行构建备份在系统临时目录 `C:/Users/47317/AppData/Local/Temp/DesktopIterator-release-backup-20261204/`。`Builds/CarriageRoute-20261204/ReleaseCheck/capture.png` 与同目录 `Player.log` 来自安装后的透明窗口启动；播放器退出码 0，项目内仅余一个 `DesktopIterator.exe`。

回退文件保存在 `Builds/CarriageRoute-20261204/Backups/`；恢复对应 `.bak` 即可撤销本轮三个脚本的改动。
