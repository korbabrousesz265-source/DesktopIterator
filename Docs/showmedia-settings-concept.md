# ShowMedia 投影设置界面：调研与初步设计

日期：2026-12-06  
范围：Rain World v1.11.8 / SS_AI / Five Pebbles。本轮交付静态概念稿与设计依据，没有改动 Unity 场景或运行时脚本。

实现采用后续确认的桌宠总设置。右键点击人偶后，外观、互动、行为和桌面控件先绘制到同一张纹理，再作为 ShowMedia 图像投到房间。Windows 控件命中沿用该图像的位置。下文的插画预览和投影调节控件属于原始概念稿。

## 结论

原版 ShowMedia 是“选择房间位置并展示插画”的行为，不是设置菜单框架。可复用的底层模式是 ProjectionScreen / ProjectedImage：插画按房间世界坐标进入房间绘制层，位置与透明度逐帧插值，多个原版素材可按 tick 周期轮播。按钮、焦点和鼠标命中需要桌面端单独实现。

## 调研结果

- **VERIFIED — REA 程序集身份：** D:\SteamLibrary\steamapps\common\Rain World\RainWorld_Data\Managed\Assembly-CSharp.dll，SHA-256 b6be1d4e18ce219d21091b51564cb6a11c1e4106b41de903eb8e58849cb16fdb，MVID 90dcf104-fbdf-4d42-b147-5089d56af681。REA 对 SSOracleBehavior、SSOracleMeetWhite、SSOracleMeetGourmand、ProjectionScreen、ProjectedImage 做了 managed-member 检查，五个类型均匹配。CIL 方法记录含 SSOracleMeetWhite.ShowMediaMovementBehavior=0x060049c4、ShowMediaScore=0x060049c5，SSOracleMeetGourmand 对应方法为 0x0600498c/0x0600498b；ProjectionScreen.AddImage=0x06001aa6/0x06001aa7，ProjectedImage.Update/InitiateSprites/DrawSprites/LoadFile=0x06001aab–0x06001aae。build-local tokens 见证据 ev_b52fe2bae12f46d9dffcda3ec3fd193ce83ba8a5fef3a5f0986f9de2ae8a3524，其父级记录为 ev_65296815f7c1221403f11f2f3dc65c1a058bf844695cf64072d63235dc822b31。只读取程序集元数据/CIL，没有运行游戏。
- **VERIFIED — 行为入口：** SSOracleBehavior.Update 在 MovementBehavior.ShowMedia 下调用 SSOracleMeetWhite.ShowMediaMovementBehavior；MSC Gourmand 分支调用对应子行为。反编译位置见 [SSOracleBehavior.cs.txt](../Builds/Research-FivePebbles-20261129/SSOracleBehavior.cs.txt#L4283)。
- **VERIFIED — ShowMedia 选点：** ShowMediaScore 排除实心 tile 和无 player 状态；以距玩家 DangerPos 约 250 房间像素为距离目标，并优先地形 proximity 较高、离 Oracle 的 nextPos 较远、离 arm joints 与 umbrella cord 节点较远的候选点。缆线每隔 3 个样本取一点。White 与 Gourmand 子行为均实现该评分。
- **VERIFIED — 更新节奏：** ShowMediaMovementBehavior 随机提议全房间位置，再尝试理想点附近 0–40 像素扰动；评分改善达到阈值时更新 idealShowMediaPos 并重置稳定计数。计数超过 300 后，showMediaPos 用 Lerp(..., 0.1) 和 MoveTowards(..., 10) 靠近理想点。
- **VERIFIED — 投影对象：** ProjectionScreen.AddImage 创建 ProjectedImage 并加入房间更新；LoadFile 从 Illustrations/<name>.png 加载素材。标准 SS_AI 使用 Projection shader 并放进 Foreground 容器；MSC 的 SL_AI 使用 MoonProjection。此稿只画 Five Pebbles 原版分支，Moon 需保留独立 shader 与素材色彩。ProjectedImage.DrawSprites 用房间位置减摄像机位置并插值 pos/alpha。多图序列可按 tick 轮播，原版 AIimg3a/AIimg3b 使用 15 tick。
- **VERIFIED — 项目窗口：** MainScene 使用透明背景全屏正交相机，orthographic size=3.9；TransparentWindow 把 Windows 窗口铺满显示器。Assets 中未发现 Canvas、UI Toolkit 页面或现有设置菜单。MainScene 序列化 roomSizeInTiles=48×36、roomPixelsPerUnit=100、viewportInset=0.5；每 tile 20 游戏像素。
- **VERIFIED — 颜色分层：** 初稿内嵌本机原版 Illustrations/AIimg2.png 作为媒体预览，源图尺寸 512×320，带青绿、蓝、洋红线稿；SHA-256 37BE3572A1008407EDC5B5E2390E77905F05737F697F3B02D71186A213E4A27A。MainScene 的 haloWallLight=(0.92,0.41,0.29)、haloWallShade=(0.39,0.20,0.22) 是当前 Halo 墙面合成参数；它们属于 Halo，不应把 AI 插画染成暖色。

## 证据边界

- **CANDIDATE — 桌面坐标适配：** 用 Camera.ViewportToWorldPoint 在可见视口内放置面板矩形，再依据视口宽高计算安全区，可保留房间坐标投影的感觉并覆盖不同屏幕比例。
- **UNRESOLVED — Projection shader：** 项目中没有原版 Projection shader 源文件；现有资料没有逐像素公式或设置面板运行时录像。初稿沿用原版插画颜色、近黑底、细线与透明投影面，未声称逐像素复刻原 shader。
- **UNRESOLVED — 原版交互：** ProjectedImage 只包含一个绘制 sprite，没有按钮、键盘焦点或 hitbox。控件、入口热键和鼠标交互属于桌面端新增设计。

## 初步设计与交互

![ShowMedia 投影风格设置面板初稿](showmedia-settings-concept-preview.png)

可编辑矢量稿：[showmedia-settings-concept.svg](showmedia-settings-concept.svg)。

1. 入口热键/菜单位置暂留待定；稿面用 ESC CLOSE 表示关闭动作。
2. 面板在角色可见区域另一侧选出一个完整落在 camera viewport 内的安全矩形，避开头部、机械臂、主缆与当前鼠标位置。
3. 面板淡入并短距离平滑就位；进入交互态后保持固定，避免原版 AI 自主搜点造成控件漂移。
4. 页面变化和关闭沿用 ProjectedImage 的 alpha/position 插值手感。单独 Unity hitbox 与投影内容共用相同坐标变换。脉冲光效开关只控制原有人偶 Halo 曲线；曲线端点仍按已确认逻辑，一端锚在人偶头后方光环边缘，另一端保留房间锚点。
5. 将原版选点评分中的角色、臂杆、缆线避让映射为桌面安全区评分；地形项映射为边缘留白和面板尺寸约束。稳定阈值 300 不照搬到菜单，交互期间不重新选点。
6. 视觉使用近黑投影面、硬边、局部取景角、像素细线和少量扫描纹理；扫描纹理避开正文与按钮。AIimg2 保留原色，Halo 珊瑚色留在角色后方的 Halo。
7. 稿中的 68% 强度、导航项和控件命名都是示意值，不是原版字段或项目已有设置。

## 实现前核对项

- 决定面板入口和设置项范围。
- 在 16:9 与 16:10 透明窗口确认面板大小、避让位置与角色边缘留白。
- 处理控件 hitbox 与 TransparentWindow 的 click-through 切换；当前它只将人偶/珍珠碰撞设为非穿透区。
- 若目标是声称更高视觉还原度，补原版 ShowMedia 连续帧，并单独取得/比对 Projection shader 实机效果。
