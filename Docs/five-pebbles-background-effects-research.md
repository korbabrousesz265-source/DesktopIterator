# Five Pebbles 人偶房间背景光效与投影调研

调查日期：2026-11-29  
目标版本：Rain World v1.11.8，Steam Build 22785462  
目标程序集：`Assembly-CSharp.dll`，SHA-256 `b6be1d4e18ce219d21091b51564cb6a11c1e4106b41de903eb8e58849cb16fdb`，MVID `90dcf104-fbdf-4d42-b147-5089d56af681`  
调查范围：标准 Five Pebbles (`SS_AI`) 及相关 More Slugcats (MSC) 分支。本文为静态程序集/资源调研；没有改动游戏代码，也没有把缺少录像验证的推断写成画面事实。

## 结论先览

用户提到的两类现象在原版中确实都存在，但来源不同：

1. **珍珠旁的符号是 GlyphLabel。** MSC 开启时，`SSOracleBehavior` 为房间中归档的 story pearl 建立标签；标签由单个 glyph 组成，使用 `glyphs` 图集和 `SingleGlyph` shader，位于 `BackgroundShortcuts` 容器。它跟随珍珠收纳/展示逻辑，不是一般珍珠对话的文本，也不是 Halo 射线。
2. **房间图片是 ProjectedImage。** 它从 `Illustrations/<name>.png` 载入纹理，以投影 shader 作为 sprite 放到 `Foreground` 容器，并用房间坐标定位、透明度和帧序列控制显示。视觉上像投到背景空间，但实现上是房间前景合成层，不是墙面 tile 或真实背景纹理改写。
3. **普通珍珠被玩家拿起/读出不会直接触发这些 AI 图片。** 已检查的标准初遇 `MeetWhite` 图片通信与 pearl conversation 路径中，图片由 `MeetWhite_Images` / `NextCommunication` 明确创建；珍珠内容读取则进入 conversation 路径。MSC 珍珠标签是独立的珍珠归档显示系统。二者能在相同剧情/房间里共同出现，容易被看成直接因果。
4. 背景相关的可见效果还包括 Halo 的环与短时曲线脉冲、工作状态相关的房间 `LightSource`、MSC 珍珠 glyph 标签，以及 MSC Spearmaster/Artificer 分支的 `ProjectionCircle`。`AIimg*` 图片由剧情动作触发，不是持续环境光效。标准 SS 房间配置还包含调色板和房间级效果；音乐效果本身不是可见光效。

## 证据等级

- **VERIFIED**：REA 对上述版本程序集的托管类型/成员静态分析，以及同一程序集的反编译代码和已安装插画资源。REA 没有运行游戏或观察实时画面。
- **CANDIDATE**：将源码结构映射到玩家通常能看到的房间效果时，若缺少对应时间点录像/截图，该映射仅是实现层对可见现象的预期。
- **UNRESOLVED**：当前证据无法确定精确实机显示时刻、不同存档/角色分支下的完整效果序列、图像在各分辨率下的最终尺寸，或所有环境灯在 SS_AI 中的确切参数。

## 效果清单与归属

| 效果 | 游戏对象/资源 | 触发与更新来源 | 绘制层/着色器 | 范围与证据 |
|---|---|---|---|---|
| 环形 Halo、闪烁像素、短时发光曲线 | `OracleGraphics.Halo` | Oracle 清醒状态下更新；连接曲线随机点亮并衰减 | Halo 的 mesh/sprite 图层；曲线是采样的 cubic Bezier mesh | 标准 Five Pebbles。REA/反编译证据与既有记录 `Docs/five-pebbles-halo-reconstruction.md`。 |
| 工作态局部光 | `OracleGraphics.lightsource` | 标准 SS 分支创建非环境光 `LightSource`；`setAlpha` 跟随 `SSOracleBehavior.working`；位置随 Oracle 更新 | Rain World 房间光照系统，而非独立房间背景 sprite | 已确认色调由 `HSL2RGB(0.1,1,0.5)` 生成，既有 Halo 记录称 radius 为 400 游戏像素。房间调色板如何影响最终观感需实机画面验证。 |
| 珍珠 glyph 标签 | `GlyphLabel`、`glyphs` atlas | MSC 下 `SSOracleBehavior` 收集 SS_AI 房间的 story pearl；未被抓取的 pearl 有对应随机但可复现的单 glyph 标签；拿起后移除 | `SingleGlyph` shader，`BackgroundShortcuts` | 仅 MSC 路径。此标签属于珍珠陈列/归档，不是普通 pearl conversation 自动弹出的图文字幕。 |
| AI 房间图片 | `ProjectionScreen`、`ProjectedImage`、`AIimg*.png` | `SSOracleMeetWhite` / 其他会面行为在特定 communication index 中调用 `AddImage`；通信暂停计时后销毁/替换 | `Projection` shader，标准 SS_AI 加入 `Foreground` | 标准初遇白色 slugcat 路线有 AIimg1、AIimg2、AIimg3a/3b；MSC 还可替换/追加 DM 变体。 |
| 连续图片动画 | `ProjectedImage(List<string>, cycleTime)` | 每次游戏 Update 计数达到 cycleTime 切下一张，并播放 `SS_AI_Image` | 同一投影 sprite 与 shader | 基础投影帧序列以 `cycleTime=15` 更新；具体实时时长随游戏帧更新率而变。 |
| 珍珠/玩家周围环 | MSC `ProjectionCircle` | Spearmaster/Artificer 等 MSC 分支显示玩家携带的 pearl 时使用 | `VectorCircle` shader，`BackgroundShortcuts` | 这是 MSC 特殊会面效果，不是标准 `AIimg` 投影，也不是持续背景 ambient。 |
| MoonSigil（易混淆项） | `OracleGraphics.MoonSigilSprite` / `MoonSigil` | `IsPastMoon`/Moon 专属图形状态及其行为控制 | `Hologram` shader，Oracle 头部 sprite | 不属于标准 Five Pebbles SS_AI 的珍珠 glyph。 |
| 房间底色与环境效果 | `SS_AI` room settings | 房间配置 | 房间 palette、RoomEffect、LightSource 等系统 | 已有调查摘要确认 Palette 26、`SunBlock`、`ZeroG`、`SSMusic` 与四个 LightSource 实例；`SSMusic` 是音乐效果，不是发光。精确 LightSource 坐标、色彩、半径和 alpha 尚需配置数据完整导出核对。 |

## 珍珠 glyph：代码路径

**VERIFIED（REA/程序集）：**

- `SSOracleBehavior` 的珍珠归档逻辑在 MSC 条件下初始化：`InitStoryPearlCollection`（REA 记录 token `0x06000fcc`）；之后由 `Update`（`0x06000fba`）逐帧调用 `UpdateStoryPearlCollection`（`0x06000fce`）。
- 集合从 SS_AI abstract room 的实体中识别 story `DataPearl`，排除 `PebblesPearl`。符合条件的珍珠会进入归档展示位置；REA 专项分析记录普通布局锚点为 `(570, 630)`。
- 当珍珠处于展示状态时，逻辑创建 `GlyphLabel.RandomString(1, 1, 12842 + dataPearlType.Index, false)`。固定的类型派生 seed 让该珍珠类型标签可复现；`GlyphLabel.DrawSprites` 使用 `glyphs` atlas 和 `SingleGlyph` shader，容器为 `BackgroundShortcuts`。
- pearl 被抓取时标签销毁，且珍珠从展示集合移出。因此标签可与房间中的珍珠同时出现，并以珍珠为锚点。
- 该分支受 MSC 开关控制；没有 MSC 时，本文所述 story-pearl collection + glyph label 路径不运行。

**区分“符号”的几个概念：**

- GlyphLabel：背景中的珍珠类型标签，珍珠归档展示机制。
- `OracleChatLabel`：对话显示对象；不是上述 pearl glyph 资源。
- `MoonSigil`：Moon 专属头部图形，不是 SS_AI 房间珍珠符号。
- `AIimg2` 等 Illustration：可投影的整张图片，包含符号/图例类画面，但不是每颗珍珠自动生成的 glyph 标签。

**CANDIDATE：**若参考录像中的小符号贴在或悬浮在已陈列珍珠附近，那么它与 GlyphLabel 的位置和生命周期吻合。由于本轮未获得带明确时间码的“珍珠标签出现/拿起后消失”原版录像片段，尚不把这项视觉匹配标为画面 VERIFIED。

## 房间图片投影：资源、绘制与剧情调用链

### 资源与绘制

**VERIFIED（REA/程序集）：**

1. `Oracle` 为 SS oracle 创建 `OracleProjectionScreen` 并挂到房间。这个类继承 `ProjectionScreen`；标准实现主要沿用基类逻辑。
2. `ProjectionScreen.AddImage(name)` 或 `AddImage(names, cycleTime)` 新建 `ProjectedImage` 并通过 `room.AddObject` 放入房间更新循环。
3. `ProjectedImage.LoadFile` 对每个名字解析并加载 `Illustrations/<name>.png`，再建 atlas。
4. `InitiateSprites` 建立单个 `FSprite`。标准 SS_AI 使用 `Projection` shader，并放入 `Foreground` 容器。MSC 的 Moon `SL_AI` 使用另一种 `MoonProjection` shader；这是不同角色和房间分支。
5. `DrawSprites` 每帧更新 atlas element，根据 image 原始宽高设定投影 shader 的颜色参数，采用 `pos - camPos` 的房间世界坐标转屏幕坐标，并插值位置与 alpha。
6. 多图序列以 `cycleTime` 计时；达到周期切帧并播放 `SS_AI_Image` 音效。图像淡入由调用端把 `alpha` 设为 0 并安排 `setAlpha=1`，随后由 `Update` 应用；位置通过 `setPos` 连续更新。

**坐标含义：**这套实现把整张插画作为独立 sprite 合成到房间前景，并以房间坐标移动；它不是把图像写入墙壁材质或 tile map。玩家会感知为投射到房间空间/背景区域的图像，但绘制容器实际在 `Foreground`。把它简单重建成固定屏幕 UI 会丢失原版的房间坐标与摄像机滚动关系。

### 标准初遇图片顺序

**VERIFIED（REA 方法记录 + 调用代码）：**标准 `SSOracleMeetWhite` 的 `NextCommunication` 在 `MeetWhite_Images` 中按 communication index 添加：

| index | 资源 | 保持/切换参数 | 说明 |
|---|---|---|---|
| 0 | `AIimg1` | `communicationPause = 380` | 单帧图片 |
| 1 | `AIimg2` | `communicationPause = 290` | 单帧图片 |
| 2 | `AIimg3a`, `AIimg3b` | `cycleTime = 15`，`communicationPause = 330` | 两帧交替图 |

这些动作之前由 `MeetWhite_Texting` 等通信行为推进，而不是每次普通珍珠阅读自动调用。对应项目输出/REA 方法锚点：`SSOracleMeetWhite.Update` `0x060049c0`；`NextCommunication` `0x060049c3`。

源码设置的 pause 数值是游戏更新 tick，不能在未知帧率条件下直接当作秒数。投影新建时播放 `SS_AI_Image`；推进到后续图片时先 Destroy 前一个对象。标准序列完成后切回对话行为，图片对象被清理。

### 桌面版原版放映

实现对应本机 v1.11.8 的 `SSOracleMeetWhite`、`ProjectedImage` 和 `RoomCamera`。REA 成员证据为 `ev_6019824007a9af2491c25025e0493581db1cd5ff6d1a8f73a41bf118bf3154f0`。公开的 `SS_AI` 第一段放映截图里，白色边框和青绿色细节沿墙板在不同深度断开或错位，下部跨过门槛，人物位于画幅右边。截图的录制版本和片段时间点待确认。[原版画面](https://www.reddit.com/r/rainworld/comments/1vtkuwb/5p_projections/)

桌面版在「行为」页可播放这三段图片，鼠标在放映中充当原版的玩家位置。四张插画和 `ss_ai_1.png` 与本机原版文件逐字节相同，音效来自原版 `loadedsoundeffects` 的 `beep4A/B`。按 40 Hz 计算选点、抖动、停留和换图，并插值图片的位置与透明度。桌面房间坐标仍映射到整个视口，图片按原游戏相机的 768 像素高度保持比例，在视口边界内绘制。地形邻近度从房间格子计算，人偶移动沿用桌面机械臂的可达范围。[放映代码](../Assets/Scripts/NativeShowMedia.cs)

原版图片读 `Projection.shader` 的 `_LevelTex` 和房间前序 `_GrabTexture`。桌面版沿用原始深度编码和光照方向，取样前景相机捕获的透明度来表示已绘制实体的覆盖。桌面接收面本身透明。Halo 走房间遮罩合成的桌面适配路径。[图片投影着色器](../Assets/Resources/NativeShowMedia/ImageProjection.shader)

右键打开时，设置菜单先绘制到透明纹理，再和原版四张插画一样交给 `ShowMediaProjection`。取样前序画面、墙面深度、遮挡和位置偏移均复用同一个着色器。鼠标使用该着色器计算光标位置对应的源图像像素，按钮区域和墙面遮挡随画面同步。[投影绘制](../Assets/Scripts/ShowMediaProjection.cs) · [按钮命中计算](../Assets/Scripts/ProjectedMenuRaycaster.cs)

### MSC 与角色分支

**VERIFIED：**

- MSC 的 DM 分支可以使用 `AIimg2_DM`、`AIimg1_DM` 等变体。
- MSC `SSOracleMeetWhite_SecondImages` 根据 `SSaiConversationsHad` 选择 `AIimg3c_DM` 或 `AIimg3b_DM` 变体。
- Meet Purple/Spearmaster 相关会面有 `AIimg4` 及 `AIimg5a/5b`；5a/5b 每 15 tick 切帧，并使用各自通信 pause。
- MSC Spearmaster pearl、特殊访客状态会改变对话/行为流程；这些分支不可笼统映射成“普通初遇”。

REA 专项的本地资源检查记录：基础 `aiimg1.png` 为 520×680、`aiimg2.png` 为 512×320、`aiimg3a.png` 与 `aiimg3b.png` 各 250×350。插画接触表显示前两者为信息/示意类画面，第三组是 slugcat 轮廓/标记位置的两帧变化。接触表属于资源观察，精确的逐像素构图与游戏内投影缩放仍需图像/实机画面对照。

## 普通 DataPearl 对话与投影的关系

**VERIFIED（检查到的静态路径）：**`SSOracleBehavior` 在珍珠到达交互距离后调用 `StartItemConversation(inspectPearl)`，按 pearl type 建立对应 conversation；standard `MeetWhite` 投影图片则由单独的 communication action/index 通过 `myScreen.AddImage(...)` 创建。已检查的 pearl-reading 路径没有直接对任意 `DataPearl` 调用 `AddImage` 的证据。因此，代码支持“珍珠对话”和“房间图片投影”是并行而不同的机制。

这不排除不同剧情/角色脚本在 pearl 相关会面时先触发图片，再开始谈话；需要逐个行为分支核对。就基础白色 slugcat 的三张介绍图序列，RE A 调用链显示其直接条件是会面 communication 阶段，而不是珍珠对象进入 Oracle 手中。

## 房间背景和光照配置

**已确认的配置摘要：**`SS_AI` 有 Palette 26、`SunBlock`、`ZeroG`、`SSMusic`，以及四个房间 `LightSource`。这是房间环境和照明层；Halo 另有跟随 Oracle 工作态的非环境光源。两者的生命期/所属对象不同，不应把所有暖色或局部亮度都归到 Halo shader。

**UNRESOLVED：**本轮留下的项目目录中没有 `ss_ai_settings.txt` 原始文本；安装 Rain World 目录在当前工作机上也无法按既有绝对路径读取。因此四个 LightSource 的逐项坐标/颜色/半径、各 effect 参数与 palette 的组合没有在本轮重新导出。此前的设置摘要可以作为线索，不能替代每个字段的完整 REA/原始配置证据。

## 与当前桌面版重建的关系

- 已实现/调研记录的 Halo 是一个专门的图形效果；原版还另外有 `LightSource` 参与房间照明。当前桌面透明窗口没有 Rain World 的房间 palette、tile 背景与原生 LightSource 光照合成，故不能据 Halo 外观推断整个背景光照已还原。
- GlyphLabel 是可选的 MSC 珍珠陈列功能；若当前桌面目标仅模拟标准 Five Pebbles 初遇，不能把它当成任何普通珍珠都常驻的默认效果。
- 投影应按“room-world coordinate 的 Foreground sprite + 原始 Illustration 资源 + Projection shader + 剧情状态机”建模。用静态背景贴图或 HUD 图片简单替代不等价。
- 珍珠标签、ProjectionCircle、AI 投影图、头部 MoonSigil、Halo pulse 应分别管理资源、触发条件和渲染层，避免将相似的发光几何混成一个系统。

## 尚待实机画面确认

1. 提供原版带时间码片段：SS_AI 标准初遇的 AIimg1→AIimg2→AIimg3 动作，以及 MSC 房间珍珠 glyph 的静置/拿起前后。注明游戏版本、角色/剧情、房间与片段时间。
2. 对照房间坐标/屏幕坐标，量取投影中心、最大尺寸、淡入持续时间和摄像机移动时的视差/锚定行为。
3. 导出并检查四个 `SS_AI` LightSource 完整序列化参数、palette 26 与 RoomEffect 字段；核实哪些源是 Oracle 子对象、哪些归房间。
4. 检查 `Projection` shader 内容/顶点颜色参数，并与透明度动画截图对照；已确认 shader 名称与调用，但目前没有完成 shader 反编译/逐像素公式分析。
5. 核对 MSC 与非 MSC、不同 story character 的完整支路；目前枚举的是专项证据中发现的路径，不宣称穷尽所有模组扩展。

## REA 与本地证据索引

- 程序集摘要：REA Evidence `ev_9339bc9271e34e7e6575f2ebcc961ab596f01429bdda49f3905905c4624dcdf8`；包含 `ProjectedImage`、`ProjectionScreen`、`OracleProjectionScreen`、`SSOracleBehavior`、`GlyphLabel` 的目标选择，无 unmatched type。
- 主类型方法页：`ev_f2a91e6b6da75dc5efd0c3ee33776794e1e4d8d0f6e98ccbc4e1de020f9bbcba`；字符串页：`ev_06fe8e4c804bee0518b105794a25fb234fd8a2d08784319b4a1b35522aca0cce`。
- 子行为方法/字符串页：`ev_150af1e1a879b3ea75c32e3df40f9e951d59fc94150bacf649ca3c72479664c5`、`ev_2cd909fa519e3db3930c8c08cfd0bef448f97692ac4a7b14c82fe98a243bfebf`。
- 另一组 REA 保留分析：`ev_2a6bdb1e141f26bdbac2507148c01f169dc2f61b11fd3709efdff06ffe40874f`（覆盖 `OracleGraphics`、`Oracle`、`OracleProjectionScreen`、`SSOracleBehavior`、`PebblesPearl`、`OracleSwarmer`、`DataPearl` 等）。
- 同版本 ILSpy 静态输出：`Builds/Research-FivePebbles-20261129/OracleProjectionScreen.cs.txt`、`ProjectionScreen.cs.txt`、`ProjectedImage.cs.txt`、`SSOracleBehavior.cs.txt`、`OracleGraphics.cs.txt`。这些输出是辅助阅读，不替代 REA 的程序集身份与覆盖说明。
- Halo 原有记录：`Docs/five-pebbles-halo-reconstruction.md`。

## 复核记录

- **VERIFIED** — 已在该工作区逐段核对投影类、标准 `MeetWhite` 图片选择与 pearl interaction 调用位置，并保存本报告。
- **UNRESOLVED** — 当前没有可引用的珍珠 glyph 或 AI 投影原版运行时视频帧，也未导出完整 room-light 配置和 shader 源码。
