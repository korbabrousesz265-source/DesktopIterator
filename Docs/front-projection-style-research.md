# 原版前景投影样式：代码与画面对照调研

调查日期：2026-12-11  
范围：Rain World v1.11.8 / SS_AI / Five Pebbles；核对 `OracleProjectionScreen`、`ProjectionScreen`、`ProjectedImage`、`OracleGraphics` 与 SS_AI ShowMedia 选点代码。仅调查和记录；未修改 Unity 代码或场景。

## 结论

用户记得的“投影可以盖过人偶图层”有代码层面的依据：Rain World 的 `ProjectedImage` 加入 `Foreground` 绘制层（index 5），Five Pebbles 主体默认进入 `Midground`（index 3）。按静态层级顺序，投影 sprite 在人偶主体之后绘制。

但原版 SS_AI 并没有查到另一套独立的“人偶前方屏幕模式”。`OracleProjectionScreen` 是 `ProjectionScreen` 的薄子类；真正画图的是统一的 `ProjectedImage`。常规 ShowMedia 会把投影位置动态选在空旷区域，约距访客 250 房间像素，并降低靠近 Oracle、臂杆和缆线的位置评分。现有原版画面也把 AIimg1 放在人偶另一侧，没有显示影像盖住 Five Pebbles。

因此，准确说法是：**原版具备位于角色绘制层前方的房间投影层；常规原版画面没有证实“屏幕固定在人偶前方并覆盖人偶”的专用效果。** 学习界面可以采用前景覆盖方式，同时沿用原版投影的颜色、线稿、边框和淡入手感；若让面板跟着人偶并盖住主体，这属于桌面版的新呈现布局。

## 原版机制（VERIFIED）

目标程序集为本机 Rain World 安装目录下的 `Assembly-CSharp.dll`，SHA-256 `b6be1d4e18ce219d21091b51564cb6a11c1e4106b41de903eb8e58849cb16fdb`，MVID `90dcf104-fbdf-4d42-b147-5089d56af681`。REA 对 `OracleProjectionScreen`、`ProjectionScreen`、`ProjectedImage`、`OracleGraphics`、`SSOracleMeetWhite` 的托管成员选择覆盖完整，未匹配类型。对应 Evidence：`ev_7208752b6c7281b3a22118fb499051a6bbdecdfe0087827533a41e4d3b2d233c`、`ev_98ca645da72bc57c5368bd8f988d09b28a9a30a6ea61bff30f415a951f1d3f3f`。

| 结构 | 已确认实现 | 对层级的含义 |
|---|---|---|
| OracleProjectionScreen | 继承 `ProjectionScreen`。反编译类体只有 `desktop`、`horizons` 字段，构造和 `Update` 交给基类，没有独立 sprite 初始化/绘制路径。 | “Screen”在这里是投影对象的管理器，不表示另有一套固定在角色前的显示器渲染器。 |
| ProjectionScreen | `AddImage` 创建 `ProjectedImage` 并通过 `room.AddObject` 加入房间对象更新。 | 这是世界中的投影图像列表，不是 HUD/Canvas。 |
| ProjectedImage | SS_AI 分支使用 `Projection` shader；sprite 加入 `Foreground`；图像位置使用房间坐标并减去 camera 坐标，透明度与位置插值。 | 是有房间位置的投影 sprite，仍遵循原版房间投影路径。 |
| OracleGraphics | 默认主体 sprite 容器为 `Midground`；Halo、臂座等部分 sprite 分别放入其他容器。 | Oracle 主体在 `Midground`，不是所有人偶部件都属于同一层。 |
| RoomCamera | `Midground` 的 `SpriteLayerIndex` 为 3，`Foreground` 为 5；Futile 按该层顺序挂载容器。 | `ProjectedImage` 的静态绘制顺序高于 Oracle 主体。静态排序不足以证明实机遮挡帧效果。 |
| SSOracleMeetWhite.ShowMediaScore | 排除实心 tile；距离目标约为访客 `DangerPos` 250 像素；分数会偏好离 `owner.nextPos`、臂关节和缆线节点较远的位置。 | 原版通常把放映图放在空旷的房间区域，而不是故意盖住 Oracle。 |

对应本地反编译记录：[OracleProjectionScreen](../Builds/Research-FivePebbles-20261129/OracleProjectionScreen.cs.txt#L1)、[ProjectionScreen](../Builds/Research-FivePebbles-20261129/ProjectionScreen.cs.txt#L12)、[ProjectedImage](../Builds/Research-FivePebbles-20261129/ProjectedImage.cs.txt#L61)、[OracleGraphics 绘制容器](../Builds/Research-FivePebbles-20261129/OracleGraphics.cs.txt#L2045)、[ShowMediaScore](../Builds/Research-FivePebbles-20261129/SSOracleBehavior.cs.txt#L2446)、[RoomCamera 层序](../Builds/NativeShowMedia-20261206/RoomCamera.cs.txt#L542)。同一程序集与原版投影路径的既有记录见[背景/投影研究](five-pebbles-background-effects-research.md#房间图片投影资源绘制与剧情调用链)和[ShowMedia 界面研究](showmedia-settings-concept.md#调研结果)。

## 可见画面证据

存档画面 [`SS_AI-reference.jpg`](../Builds/NativeShowMedia-20261206/SS_AI-reference.jpg) 显示一张大型青绿色 AIimg1 投影占据房间左侧，Five Pebbles 位于画面右侧。该帧支持“图像作为房间空间中的大幅投影”，不支持“图像实际盖住人偶”。文件时间为 2026-12-06 13:31:24；旁边没有记录该帧的游戏版本、角色/战役和视频时间码，因此这些视觉元数据标为未知。

![SS_AI 房间中的 AIimg1 原版参考帧：投影在左侧，人偶在右侧](../Builds/NativeShowMedia-20261206/SS_AI-reference.jpg)

同目录的 `showmedia-frames.jpg` 和 `PlayerFrames/` 是 Unity 桌面版验证截图，不作为原版前景遮挡证据。仓库中没有找到原版 AI 投影覆盖 Five Pebbles 的连续视频。

## 与学习界面的关系（CANDIDATE）

| 显示方式 | 坐标/遮挡 | 适合用途 |
|---|---|---|
| 当前设置界面 | 在桌宠仿制房间内按房间坐标选点，沿原版 ShowMedia 的世界投影路径；当前桌面着色器还读取房间深度和前景场景覆盖。 | 显示“投影到人偶背后墙面”的设置页。 |
| 原版 Foreground 投影 | 同样是房间坐标中的 `ProjectedImage`，层序高于主体，但原版 ShowMedia 位置选择刻意避开 Oracle。 | 说明前景排序与原版投影风格可以共存；没有证明它是一块随 Oracle 移动的独立显示屏。 |
| 学习界面目标 | 可设计为固定尺寸的透明投影屏，锚在人偶前方的屏幕空间，排序放在躯干/臂杆之后，以便覆盖它们；交互区域与画面坐标共用。 | 卡片阅读与按钮交互。此布局是桌面版新增设计，不应标成已确认的原版固定屏幕效果。 |

若直接复用当前设置页的房间深度投影着色器，身体轮廓/墙面深度可能改变画面覆盖结果；“盖住人偶”应由独立的前景排序/遮挡策略决定。现有项目的 [`ImageProjection.shader`](../Assets/Resources/NativeShowMedia/ImageProjection.shader) 是桌面端复刻着色器，并非原版 `Projection` shader 的逐像素源码。

可沿用的可见语言候选：AIimg1/AIimg2 的青绿技术线稿、青蓝/洋红标记、浅色细线和投影位置/透明度的平滑变化。图像由单个 sprite 绘制；现有截图未显示独立投影仪光束或可分离的显示器模型，因此边框是否对应屏幕硬件仍未证实。

## 证据界限（UNRESOLVED）

- REA 对本机 `Assembly-CSharp.dll` 的检查是静态托管元数据/CIL 检查，没有运行游戏或验证实时合成；身份匹配为 Rain World v1.11.8 / Steam Build 22785462 的既有项目记录。
- 容器顺序证明 `Foreground` 在 `Midground` 之后绘制；但可用原版帧没有让 AIimg 与 Five Pebbles 重叠，且原版 Projection shader 源码不在项目中。因此，角色轮廓处的像素遮挡结果仍待原版运行画面确认。
- 目前可见证据没有表明常规 SS_AI ShowMedia 提供“固定在人偶身前的屏幕”参数或独立屏幕对象。若用户记得特定角色、剧情或一段影像直接盖住 Five Pebbles，需拿到那段原版录像/截图和时间点，再进一步映射触发分支与材质。

## 主要来源

- 本机程序集身份摘要：REA Evidence `ev_c6d4f88749cf2271d9e9f41a2f488d24ae19db7ec3089e34a01c40a15f4b2342`；路径为 `D:\SteamLibrary\steamapps\common\Rain World\RainWorld_Data\Managed\Assembly-CSharp.dll`，SHA-256 与本报告开头所列一致。
- 完整选中类型与字段/方法检查：`ev_7208752b6c7281b3a22118fb499051a6bbdecdfe0087827533a41e4d3b2d233c`。
- 加入 `OracleGraphics`、`SSOracleMeetWhite` 的托管成员覆盖摘要：`ev_98ca645da72bc57c5368bd8f988d09b28a9a30a6ea61bff30f415a951f1d3f3f`。
- 前述身份摘要的 MVID 为 `90dcf104-fbdf-4d42-b147-5089d56af681`；与项目既有 v1.11.8 调研记录一致。
- 原版/桌面画面对照：[SS_AI-reference.jpg](../Builds/NativeShowMedia-20261206/SS_AI-reference.jpg)、[NativeShowMediaVerification.cs](../Builds/NativeShowMedia-20261206/NativeShowMediaVerification.cs)。



