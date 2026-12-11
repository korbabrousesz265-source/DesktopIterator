# Rain World Overseer 投影方式调研

调查日期：2026-12-11  
目标：确认 Overseer 是否存在比 Five Pebbles `ShowMedia` 更接近“投影在人偶前方、可盖住人偶图层”的影像方式。只做调研和记录，没有修改 Unity 代码或场景。

## 结论

**更符合。** Overseer 的 `OverseerImage` 是一张完整影像素材加全息边框，默认绘制到 `Bloom` 容器；本机 `RoomCamera` 层序中 `Bloom` 高于角色常用的 `Midground`。当二者画面坐标重叠时，层序具备让投影盖住角色主体的条件。`HologramImage` shader 还会取样已经绘制的场景并与投影图像混合，配合噪声缺损和扫描线，形成直接压在当前画面之上的影像效果。

这比 `ShowMedia` 的 `Foreground` 世界投影更接近“显示内容在桌宠前面”的**渲染方式和视觉语言**。但原版 Overseer 仍是房间坐标中的全息影像对象，不是固定 HUD，也没有证据表明它会把影像刻意放在人偶正中遮住角色。若学习卡片采用稳定盖在人偶前的屏幕空间面板，仍属于桌面版的新布局。

它呈现的是漂浮的整幅影像和圆形线框，没有单独的实体显示器模型；因此更像“投影到人偶前方的影像面”，而不是把内容投到一台可见的屏幕硬件上。

## 必须区分的 Overseer 全息类型

| 类型 | 内容 | 与学习界面的关系 |
|---|---|---|
| `OverseerHologram` 及方向指针、符号部件 | 箭头、指向线、图标和角色剪影；常见部件使用 `Hologram` shader。 | 可借用引导线、闪烁和淡入节奏，不是整张记忆卡片的主要参照。 |
| `OverseerImage` / `OverseerImage.HoloImage` | 从 `RND_PROJ`、`STR_PROJ` 等资源图集中显示完整投影图像，外加圆形线框。 | **最接近学习界面的前景影像参考。** 图像内容更完整，绘制层也更高。 |
| `AngryHologram` | 红叉警告，加上复用的 `OverseerImage.HoloImage` 和 `Frame`；在两张死去的 slugcat 图之间切换。 | 证明整图投影部件可复用于不同反馈；不适合作为日常学习卡片的语义模板。 |
| `GateScene` | 由 Moon、slugcat、标记、对话文字等部件拼成的剧情序列类。 | 全程序集反编译检索没有发现直接 `new GateScene(...)` 调用。实际 `Message.GateScene` 路径创建的是 `OverseerImage`，所以不能仅凭类名把 `GateScene` 当成常规投影实现。 |

实际触发路径为：`OverseerCommunicationModule.Update` 将 `ShowGateScene` 或 `ShowPlacedScene` concern 转成 `OverseerHologram.Message.GateScene`；`Overseer.TryAddHologram` 随后实例化 `OverseerImage`。`Angry` message 则实例化 `AngryHologram`。

## 绘制层、图像和定位

- `OverseerHologram.InitiateSprites` 会初始化各投影部件，未单独指定容器时由 `OverseerHologram.AddToContainer` 加到 `RoomCamera` 的 `Bloom`。
- 本机 [RoomCamera 反编译记录](../Builds/NativeShowMedia-20261206/RoomCamera.cs.txt#L542) 的容器顺序为 `Midground = 3`、`Foreground = 5`、`Bloom = 11`。角色常用主体层低于 `Bloom`，因此静态排序允许 Overseer 投影显示在角色主体前面。角色各部件可分布于不同容器；此结论针对常规主体层，不能单独证明每个部件都被遮挡。
- `OverseerImage.HoloImage` 创建图像 sprite 与光晕 sprite。主图使用 `HologramImage` shader，从 `RND_PROJ` / `STR_PROJ` 图集选择影像；图像有随机图像切换、平移、闪烁和淡入。独立 `Frame` 用线段绘出圆形边框。
- `HologramImage.shader` 使用透明混合和 `GrabPass`，对底下已绘制场景进行 Screen 混合；同时根据噪声与扫描线丢弃部分像素。因此它适合做半透明、受干扰的前景投影，不是完全不透光的矩形 UI。
- 投影使用房间坐标，并在绘制时减去 camera 坐标。构造器会读取房间中的 `PlacedObject.Type.ProjectedImagePosition`；非 Gate 房间优先取这个布点。Gate 则把显示位置评分固定到 `(726, 250)`。没有布点时才走基类选点：会避开实心和水下位置，距沟通目标 100 房间单位内会受到惩罚；若沟通对象是玩家，则偏好镜头可见位置。
- 淡入过程会把影像从 Overseer 头部方向展开到显示位置。原版是“监视者在房间里投出一张影像”，而不是把一块屏固定绑定到目标角色。

## 与 Five Pebbles ShowMedia 的对照

| 维度 | Five Pebbles `ShowMedia` | Overseer `OverseerImage` |
|---|---|---|
| 绘制层 | `ProjectedImage` 加入 `Foreground`，高于主体常用的 `Midground`。 | 默认进入更高的 `Bloom` 容器。 |
| 投影内容 | 一张 `ProjectedImage` sprite 和原版 `Projection` shader。 | 素材图像、光晕和圆形线框；`HologramImage` 有场景取样与扫描噪声效果。 |
| 位置习惯 | 常规选点会避开 Oracle、臂杆、缆线等空间。 | 由房间投影布点或 Gate 固定坐标决定；默认玩家附近 100 单位会被避开。 |
| 对“盖住桌宠”的贴合度 | 前景排序可行，但通常把图放在 Oracle 一旁。 | 图像本身与更高容器更接近前景覆盖；正常位置仍不以遮盖角色为目标。 |

Oracle 机制与原版帧的详细对照见[前景投影样式调研](front-projection-style-research.md)。

## 对学习界面的建议

如果要在人偶前方呈现可阅读的记忆卡片，优先借鉴 `OverseerImage` 的**全息整图呈现**：高于人偶的前景顺序、轻微透底、噪声/扫描线、简洁发光边框和逐步显现。卡片本身仍应采用桌面端可读的文本排版；原版 Overseer 影像素材是游戏场景和图标图集，并不提供学习卡片或任意文本版式。

位置应按桌宠窗口的屏幕坐标稳定锚定，再由布局决定遮挡范围。若直接照搬原版房间选点，它会尝试把影像放离沟通目标一段距离，达不到学习界面需要的人偶前方覆盖效果。

## 证据范围与限制

- 检查目标为本机 Rain World v1.11.8 / Steam Build 22785462 的 `Assembly-CSharp.dll`。SHA-256：`b6be1d4e18ce219d21091b51564cb6a11c1e4106b41de903eb8e58849cb16fdb`；MVID：`90dcf104-fbdf-4d42-b147-5089d56af681`。基类 `OverseerHologram` 的 REA Evidence：`ev_fc94baf522721fbdfba2da4d56b6c84f0cc1ceb945000e981f0bb5e2d79ccd47`；`OverseerImage`、`AngryHologram`、`GateScene` 与触发路径由同一程序集 ILSpy 反编译核对。
- 可复核的托管成员锚点：`Overseer.TryAddHologram`、`OverseerCommunicationModule.Update`、`OverseerImage` 构造器与 `DisplayPosScore`、`OverseerImage.HoloImage.InitiateSprites/DrawSprites`、`OverseerHologram.InitiateSprites/AddToContainer/DrawSprites`。程序集位于 [Assembly-CSharp.dll](D:/SteamLibrary/steamapps/common/Rain%20World/RainWorld_Data/Managed/Assembly-CSharp.dll)。
- 原版 [HologramImage.shader](D:/SteamLibrary/steamapps/common/Rain%20World/RainWorld_Data/StreamingAssets/shaders/HologramImage.shader) 和 [Hologram.shader](D:/SteamLibrary/steamapps/common/Rain%20World/RainWorld_Data/StreamingAssets/shaders/Hologram.shader) 位于安装目录 `RainWorld_Data/StreamingAssets/shaders/`；投影图集位于 `RainWorld_Data/StreamingAssets/projections/` 及 More Slugcats 对应资源目录。
- 以上层级结论来自容器索引和静态代码；本轮没有运行游戏，也没有找到可确认 Overseer 影像与玩家或 Oracle 实际重叠的原版截图/连续帧。因此，“可覆盖”的结论是**有静态层序支持的高置信推断**，不是已由实机像素验证的遮挡事实。
- 已有 Moon 剧情代码把 `Angry` 和 `GateScene` message 交给 Overseer，见 [`SLOracleBehaviorNoMark.cs.txt`](../Builds/Research-IteratorInteractions-20261202/SLOracleBehaviorNoMark.cs.txt#L119)。该调用仅补充特定剧情路径；常规 image 路径以 `OverseerCommunicationModule` 和 `Overseer.TryAddHologram` 的映射为准。
