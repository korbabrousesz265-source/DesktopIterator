# 五块卵石光环与背墙合成

2026-12-05。原版静态证据来自本机 Rain World v1.11.8 的 `Assembly-CSharp.dll` 与 `StreamingAssets`。画面对照使用五块卵石 `SS_AI` 的用户自录片段和桌面版 12 月 3 日 Windows 捕获。自录片段的游戏版本未单独确认。

## 录像里看到的层次

| 画面 | 可见现象 |
| --- | --- |
| 原版 [01:00](ref/ss-arm/native/frames/t060.png) | 橘红双环和刻度位于人偶与臂杆后方。左上方的细曲线落在格板区域内，主缆经过曲线附近时轮廓仍然清楚。 |
| 原版 [01:01](ref/ss-arm/native/frames/t061.png) | 人偶上移，光环跟着头部换位置，房间格线留在原处。新脉冲沿左下方向展开，经过主缆的地方由主缆遮挡，亮纹留在房间范围内。 |
| 桌面版 12 月 3 日 [CandidateFinal](../Builds/VisualPass-20261203/CandidateFinal/capture.png) | 人偶、机械臂、缆线和珍珠已经叠在光环前面。黑底捕获中，几条金橙曲线直接跨越空白区域，较深的墙面颜色与纹理不在这一帧里。 |

原版录像索引记录 2560×1440、120 fps。这里使用既有的逐秒取样帧观察层次，两帧不用于估算脉冲衰减或断续时长。桌面截图同为 2560×1440，记录的是 Unity 捕获画面。透明窗经 Windows 与壁纸或应用合成后的最终亮度待实机对照。见[录像索引](ref/ss-arm/native/index.md)。

## 原版怎样做出背墙上的光

1. **画出动态遮罩。** `OracleGraphics.Halo.InitiateSprites` 为双环、20 条连接曲线和 100 枚刻度创建黑色图元。双环使用 `VectorCircle`，其顶点 alpha 决定圆边厚度，保留的像素输出不透明。曲线是 20 点长网格，`DrawSprites` 用插值后的 `lightUp` 控制半宽，峰值半宽为 2 游戏像素。曲线和刻度使用默认 `Futile/Basic`，按普通 alpha 混合输出覆盖。见 [Halo 初始化和绘制](arm-evidence/OracleGraphics.cs.txt#L710)。
2. **把遮罩画在实体前景之前。** `OracleGraphics.AddToContainer` 把整组 Halo 放入 `BackgroundShortcuts`。相机的层次索引依次是 `Shadows=0`、`BackgroundShortcuts=1`、`Background=2`、`Midground=3`、`Items=4`、`Foreground=5`。人偶、臂杆和缆线主体走 `Midground`，珍珠等物件与地形走自己的层。标准房间的 `levelGraphic` 使用 `LevelColor`。见 [Oracle 图层分配](arm-evidence/OracleGraphics.cs.txt#L2045)。
3. **由房间材质读遮罩。** 基础 `ss_ai_settings.txt` 指定 `Palette: 26`、`Clouds: 0`、`SunBlock`。 `Room` 为 `SunBlock` 创建 `SunBlocker`，将一个 1500×900、颜色为 `(1/255, 0, 0)` 的像素矩形放进 `Shadows`。这个接近黑色的红通道值标记阴影，Halo 后绘制的黑色图元把覆盖处归零。`LevelColor.shader` 抓取此前的画面，按房间纹理编码的深度和光照方向偏移采样。在允许投影的深度，采到非零 RGB 就切到阴影色，归零的图案则可以保留受光色。地形纹理决定哪里能出现这层图案，也解释了为什么头部旁先画的黑色图元最终在背墙上呈橘红。
4. **房间色决定最终观感。** `ss_ai_1.png` 的一块后墙内部区域（纹理像素 `x=450..919`、`y=200..579`）以编码值 `(144,0,0)`、`(145,0,0)` 为主，按 `LevelColor` 解出深度 23、24。 `palette26.png` 对应列的基础受光/阴影行各有橘红和暗紫样本，例如 `(255,89,62)` 与 `(21,11,31)`。这些是输入调色板值。实际帧还包含距离雾化、房间灯和录像压缩。

这套机制复用了 Rain World 的阴影合成。固定在房间坐标中的是墙面与材质，Halo 的几何仍由移动的头部驱动。基础 `SS_AI` 房间效果清单为 `SunBlock`、`ZeroG`、`SSMusic`。

剧情图片沿用另一条路径。`ProjectedImage` 把图片放进 `Foreground`，`Projection.shader` 读取 `_LevelTex`、前序画面和深度，对图片取样做遮挡及偏移。另有独立的工作态暖色 `LightSource`，其 alpha 取 `working`。Halo 的材质合成可以独立于这两种效果讨论。见[投影行为调查](five-pebbles-background-effects-research.md)。

## 改动前的桌面版

- `950a054`（12 月 3 日）把 Halo 尺度统一到当前头部的像素比例，使用当前动画头部位置作为圆心，并将该中心提供给环绕珍珠。 `63d0b00`（12 月 5 日）更新机械臂与人偶运动。本轮读到的未提交改动也在机械臂及运动记录范围。见[最近光环更新记录](five-pebbles-halo-reconstruction.md#2026-12-03-center-and-scale-pass)。
- 改动前 `OracleHaloGraphics` 使用 `sortingOrder=-20`，低于实体。它把环、刻度与射线合进同一网格，颜色来自 `(1,0.6,0).linear`。双环常态顶点 alpha 为 0.70 和 0.65，刻度为 0.95，曲线为 `0.8 * light`。 `DesktopIterator/AdditiveGlow` 用 `Blend SrcAlpha One` 直接累加颜色。两条曲线相交时，对同一区域的 RGB 贡献会叠加。旧材质可在 `950a054` 的 `Assets/ShadersAdditiveGlow.shader` 查看。
- `MainScene` 相机清成透明黑，Windows 玩家使用置顶透明窗。窗内没有 `LevelColor` 的接收面、深度遮挡和房间调色板。因此前后顺序虽然已建立，亮纹仍会直接出现在空白桌面区域。原版的橘红来自接收面调色板，旧记录中的 `HSL(0.1,1,0.5)` 对应独立工作态光源。见[相机设置](../Assets/Scenes/MainScene.unity#L1777)、[透明窗](../Assets/Scripts/TransparentWindow.cs#L43)和[原版工作态光源](arm-evidence/OracleGraphics.cs.txt#L1920)。

## 桌面适配依据

桌面可把现有双环、刻度和连续脉冲先写入同一覆盖遮罩，然后在实体后按单层、有上限的透明度合成。这样保留头部锚点、现有单段三次曲线、通到视口外的几何和闪灭节奏，让多条曲线重合时也共用亮度上限。投影颜色和亮度上限属于桌面适配参数，应使用浅色与深色桌面上的透明窗口画面定标。

如需进一步体现固定背墙，可加与视口对齐的接收范围和低对比度材质遮罩，让光纹随头移动，接收面的纹理坐标保持固定。接收范围覆盖视口才能满足此前“脉冲到屏幕边缘”的要求。接收面的可见程度、桌面最终峰值亮度与最合适的遮挡强度，需用后续实机画面确定。

## 桌面实现与验收

Halo 网格先写到覆盖整个视口的遮罩，相交时取覆盖值的最大值。再在相机绘制实体前合成一层暗珊瑚色的投影。固定在视口上的浅格缝只改变光纹经过处的明暗，未照到的区域保持透明。双环、刻度以及从环边延伸到视口外的 20 点三次曲线仍由原有模拟生成。见 [Halo 绘制](../Assets/Scripts/OracleHaloGraphics.cs)和[接收面着色器](../Assets/Resources/HaloProjection.shader)。

- **编译与构建**：Unity 6000.4.8f1 构建 Windows 玩家成功。候选输出验收后替换为 `Iterator_Build`，安装路径再次启动并保存 [捕获帧](../Builds/HaloReceiver-20261205/Installed/capture.png)。见 [构建日志](../Builds/HaloReceiver-20261205/Build.log)。
- **透明窗口画面**：2560×1440 的 Windows 桌面放置深紫和浅灰两色底板。检查了中央到右侧停稳，以及预览驱动的拖拽和松手。画面可见长脉冲连续越过底色分界并延伸到视口边缘，机械臂和缆线盖在光纹前。两组姿态 CSV 中光环与头部中心的最大偏差为 0（记录精度），机械臂末端与连接点的偏差也为 0。见[移动接触表](../Builds/HaloReceiver-20261205/Move/desktop-contacts.jpg)、[拖拽接触表](../Builds/HaloReceiver-20261205/Drag/desktop-contacts.jpg)及[射线代表帧](../Builds/HaloReceiver-20261205/Move/frame-0042.png)。

## 证据入口

- REA 托管程序集证据 `ev_9e2e7700431f22ba5b640af1d7f47ec3a050f9edd4bbe61c137990761d75c43e`，所选包括 `OracleGraphics`、嵌套 `Halo`、`RoomCamera`、`FShader`，均匹配。字符串页 `ev_c808c9664fcee5f5e7b45b651ba161f2a7d3b4cf08b848e9ffc578392b887dca`。 `SunBlocker`、`LightSource` 的证据为 `ev_e944e15ac094f909006deaf8c9b702aa2b7452795e673a1ea9b1b1439d24ebc4`。程序集 SHA-256 为 `b6be1d4e18ce219d21091b51564cb6a11c1e4106b41de903eb8e58849cb16fdb`。
- 同一程序集用 ILSpy 核对 `RoomCamera` 构造、`RestoreSprites`、`SunBlocker.InitiateSprites` 和 `SunBlocker.AddToContainer`。原装 `StreamingAssets/shaders` 下的 `LevelColor.shader` 第 40、226–259、315–317、416–430 行分别给出抓取、投影采样、墙面色混合与前景遮挡判定。 `VectorCircle.shader`、`Basic.shader` 核对光环图元的输出，`world/ss-rooms/ss_ai_settings.txt`、`ss_ai_1.png` 与 `palettes/palette26.png` 给出具体房间输入。上述机制依据静态文件及已有录屏，尚未逐渲染阶段抓取原版 GPU 帧。

## 五块卵石与仰望皓月的颜色

本机 v1.11.8 的标准 `SS_AI` 与 More Slugcats 全盛期皓月 `DM_AI` 都启用 `SunBlock`，基础 `Palette` 都为 26。两者复用同一个 `OracleGraphics.Halo`，其双环、刻度、曲线都输出黑色遮罩。 `DM_AI` 另有 Bloom、不同房间灯参数、跟随身体的蓝色 `MoonLight`，以及独立的蓝色淡光和头部 `MoonSigil`。五块卵石的近身灯使用暖色，强度由其工作态驱动。坍塌后的 `SL_AI` 使用另一套房间调色，`OracleGraphics.IsMoon` 分支也不创建通用 Halo。见 [Oracle 的蓝色局部灯](arm-evidence/Oracle.cs.txt#L670)、[Halo 构造条件](arm-evidence/OracleGraphics.cs.txt#L1560)、[皓月独立淡光](arm-evidence/OracleGraphics.cs.txt#L2027)。REA 成员证据 `ev_cbed90d614e8748fe596ebcddc459f39d6576a99c42b768ab165886391578e60`，所选 `Oracle`、`OracleGraphics`、`Halo`、`SunBlocker` 与 `RoomCamera` 均匹配。

既有皓月参考录像 `videoplayback-_2_-_1_-_1_ (online-video-cutter.com).mp4` 的 00:34 和 00:42 画面与全盛期 `DM_AI` 分支一致，录制版本未确认。00:42 可同时看到人偶附近蓝紫底光及向上延伸的暖红脉冲。桌面场景为五块卵石，受光和阴影的颜色来自场景配置，着色器按接收面的明暗混合它们。暖红受光色是为透明窗口标定的近似值。见 [皓月 00:42](../Builds/HaloPalette-20261205/Reference/42-52876126.png)和[桌面场景配色](../Assets/Scenes/MainScene.unity#L600)。

本次 [Windows 构建](../Builds/HaloPalette-20261205/Build.log)成功。深浅底板下的[移动与模拟拖拽](../Builds/HaloPalette-20261205/desktop-palette-review.jpg)显示调色后的光环及脉冲。两组回放中，光环中心和机械臂连接点的偏差在记录精度内均为零。右侧停稳画面的环刻度典型 RGB 从 `(140,70,61)` 变为 `(165,74,51)`，取自 Unity 截图。正式构建已安装，并从安装路径重拍了[确认帧](../Builds/HaloPalette-20261205/Installed/capture.png)。
