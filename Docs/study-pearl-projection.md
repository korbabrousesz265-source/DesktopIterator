# 学习珍珠的前景投影

2026-12-11

## 调研

| 证据 | 可以确认的现象和设计依据 |
| --- | --- |
| [桌面版 ShowMedia 设置页实机帧](../Builds/ArchiveMenu-20261206/Verified/02-appearance.png) | 桌面可透过画幅，白色断边勾出轮廓，青绿色折线把状态节点接到局部环形图上，按钮用细括号表示。画幅在五块卵石人偶的一侧。 |
| [ShowMediaSettingsView](../Assets/Scripts/ShowMediaSettingsView.cs) | `DrawFrame`、`DrawBrackets` 和 `DrawDiagramLink` 对应边框、控件和连线。设置内容先绘制到点采样纹理，再按房间投影材质合成。 |
| [Rain World Overseer 调研](overseer-projection-research.md) | 本机 Rain World v1.11.8、Steam Build 22785462。程序集的 `OverseerImage.HoloImage` 对应图像与光晕，`OverseerHologram.AddToContainer` 默认使用 `Bloom`。原版着色器使用扫描、噪声缺损和场景混合。原版影像与角色重合的房间、实机时间码、轮廓和遮挡尚待确认。 |
| [首版学习界面实机帧](../Builds/Study-20261211/06-answer.png) | 珍珠位于人偶右手，光线连到前景画幅。首版的整块深色背板与实心按钮把投影读成了普通窗口。 |

## 详细设计

- 画幅使用约 1.7:1 的横向构图。淡白断边和少量青绿色节点标明范围，外侧留空。阅读、输入和必要状态使用局部深色半透明衬底。青色用于光路、操作焦点和正常进度，琥珀色用于过期与错误提示。线稿和标记采用桌面端原创几何。
- 人偶接住珍珠后，发射点先亮，光束连到框上的两个节点，断边和文本依次显现。稳态纹理局限在边框。画幅能叠在人偶图层前方，选点优先露出脸和持珠的手，并夹在桌面可见范围内。
- 今日页以左侧珍珠环显示当前可复习数，右侧列出到期、逾期、新卡，青色弧线按已复习和当前队列显示进度。
- 回忆页将来源和进度放到题面之外。答案在原画幅内显现，评分固定在画幅下方，长题面与答案在正文区滚动。
- 珍珠库沿细线分列题面与到期状态，导入和编辑以局部衬底容纳文本。每日提醒以小型投影和短引线连向人偶，并保留现有操作。

## 实现细节

- [StudyProjection](../Assets/Scripts/Study/StudyProjection.cs) 使用排序值 300 的屏幕空间 Canvas，画幅为 756 × 440 逻辑像素。位置由人偶头部、珍珠的屏幕投影点和窗口安全区决定。上方空间不足时尝试下方，完成展开后固定画幅，光束继续跟随珍珠。窗口尺寸变化时重算位置。
- [StudyProjection.Graphics](../Assets/Scripts/Study/StudyProjection.Graphics.cs) 生成折线、边缘细纹、珍珠环和控件括号。使用 Unity 的透明 Canvas 合成和局部衬底。文字轮廓保留在常态和翻面时，边缘细纹避开正文。
- [StudyPearlLearning](../Assets/Scripts/Study/StudyPearlLearning.cs) 以约 0.27 秒将珍珠移至右手，再用约 0.33 秒投出图像。光束先拉出，边框随之展开，`RectMask2D` 从上往下揭示内容；收起用约 0.20 秒逆向折叠。投影完成时正文、收起和评分区加入窗口的命中判断。外围透空只参与绘制，鼠标仍可穿透到桌面。
- [学习页面](../Assets/Scripts/Study/StudyPearlLearning.Pages.cs) 将实际队列统计传给珍珠环，为回忆页预留底部控制区。题面和答案共用正文滚动区，文件路径和粘贴内容使用输入框，展示状态来自现有排程及本地卡片库。数据模型、日程与提醒触发可查 [复用调研](study-pearl-reuse-research.md) 及 [提醒设计](study-pearl-reminder-plan.md)。

## 验收

2026-12-11 在 Unity 6000.4.8f1 的 Windows 透明构建上进行验证。

| 场景 | 实测结果 |
| --- | --- |
| 2560 × 1440，深紫与浅灰背景并列 | 使用 Windows 鼠标拖放房间珍珠，确认接住后才发光和展开。透空边缘让鼠标命中桌面，正文和评分仍可点击。确认翻面、「记得」写入记录、珍珠库和导入页打开。 [展开与翻面回放](../Builds/StudyProjection-20261211/pearl-projection.gif) · [今日页](../Builds/StudyProjection-20261211/today.png) · [珍珠库](../Builds/StudyProjection-20261211/library.png) |
| 1600 × 1000，长答案 | 滚轮改变正文可见范围，评分栏在相同位置完成评分。Esc 收起投影，返还的珍珠可再次拖出。 [长答案](../Builds/StudyProjection-20261211/review-16x10.png) · [收起回放](../Builds/StudyProjection-20261211/projection-close.gif) |
| 每日提醒 | 使用测试库触发提醒，短引线指向人偶。点「稍后」后提醒消失并写入延后时间。测试数据已归档到验收目录。 [提醒截图](../Builds/StudyProjection-20261211/reminder.png) |

正式包已替换 `Iterator_Build`。安装后核对可执行文件和托管程序集哈希，并从安装路径启动 Windows 窗口。 [Windows 构建日志](../Builds/StudyProjection-20261211-build-final.log) · [安装启动日志](../Builds/StudyProjection-20261211/Installed.log)

## 2026-12-16 · The Watcher 珍珠播放器改版提案

提案撰写时构建仍使用上文的 12 月 11 日方案。学习页以 Ancient Urban 的 Pearl Reader 为主参考。保留人偶接珠、前景排序与阅读交互，设置页继续使用墙面投影。实装结果见本文末尾。

### VERIFIED · 原版画面与成像依据

对照[五张 Steam 实机帧与房间资料](watcher-pearl-visual-research.md)和[当前今日页](../Builds/StudyProjection-20261211/today.png)。原版发射点在右下，亮图悬在左上，背景从图案空隙中露出。碎横纹在外围消散，画幅没有可见硬边。另一张绿色投影下方另有白字，这给学习页把图形和正文分层提供了依据。

以下对应本机 v1.11.8 的 [Assembly-CSharp.dll](D:/SteamLibrary/steamapps/common/Rain%20World/RainWorld_Data/Managed/Assembly-CSharp.dll)、[材质源码](D:/SteamLibrary/steamapps/common/Rain%20World/RainWorld_Data/StreamingAssets/shaders/) 与 [内容脚本](D:/SteamLibrary/steamapps/common/Rain%20World/RainWorld_Data/StreamingAssets/mods/watcher/pearls/)。程序集 SHA256 为 `b6be1d4e18ce219d21091b51564cb6a11c1e4106b41de903eb8e58849cb16fdb`。

| 环节 | 依据 | 对画面的影响 |
| --- | --- | --- |
| 房间定位 | `Room` 读取 WAUA_PEARL 的物件位置和 handlePos，相加得到约 (1554.395, 336.670) | 房间决定画心。实际光束跟随播放器夹爪，房间坐标与截图像素分开记录。 |
| 播放顺序 | `Watcher.PearlReader` 先播放 calibration_sequence，结束后进入珍珠内容，缺失时回退到 misc。校准脚本头为 200,200,200，包含错时圆环和符号。 | `PearlContent.Update` 推进计数，按常规 40 次更新每秒折算，校准约 5 秒。默认淡入、淡出各 20 tick。此为脚本推算，实际播放还受更新速率和停留条件影响。 |
| 图像 | `PearlContent` 的图文和音频图形通过 `MaskMaker.MakeSource` 汇集，`PearlReaderGrab.shader` 捕获到 `_PearlReaderGrab`。主图和辉光精灵默认在 GrabShaders，绘制尺寸分别乘 1.2、1.5。 | `PearlReaderProjection.shader` 将 UV 映射至正负 1，半径乘 1.2 后达到 1 即裁掉。正方形内容形成圆形范围，非等宽高可呈椭圆。这个范围只限制成像，图案仍有自己的轮廓。 |
| 质感 | 主材质交替取两组滚动噪声，结合横扫、明度和外围径向偏移。普通分支与场景混合，waua.txt 的 500 × 500 内容另开 opaque。 | 边缘可碎裂，亮部保留主体。不同珍珠允许不同透明度和颜色。 |
| 光路 | `PearlReader.UpdateRayPos` 在内容矩形内更新 20 个随机目标，DrawSprites 插值，传入 rayFade × 0.25。Bloom 层的射线与辉光共用 `PearlReaderProjectionGlow.shader`。 | 光束按目标位置采色，横向软化并沿长度衰减。光晕环采十点取色再径向衰减。20 个采样目标在实机上可叠成几束宽光。 |

### CANDIDATE · 桌面版详细设计

1. **接珠与定位**。保留 StudyPearlLearning 的 0.27 秒接珠。以手中珍珠为发光点，画心优先移到留白较多的斜上方，贴边时镜像或移至下方。投影在排序 300 的前景层，允许覆盖人偶躯干，尽量留出脸与手。展开后画心固定，只有光源跟手移动。
2. **启动与收起**。接稳后 0–0.12 秒点亮珠心，0.12–0.42 秒扇形光束聚起两三圈错时扩散的细环与原创符号，0.32–0.55 秒符号淡出、正文稳定。翻面仅让答案在约 0.12 秒内显现。收起用约 0.20 秒先隐正文再收束光线，最后还珠。以上为桌面候选值。
3. **今日页**。撤去 756 × 440 断边和固定双线。以直径约 520 逻辑像素的隐形圆域试排，中央的待复习数和不闭合进度弧承担主要亮度，下方一行放到期、逾期和新卡。主操作放在下方短横线上，零待复习时改为进入珍珠库。默认暖金配米白，错误增加文字或符号标识。
4. **复习页**。缩小进度弧作为顶部标记，正文与评分沿同一中轴排布。普通题面试用 400 × 260 的阅读区，四角位于直径 520 的圆域内。长文沿用滚动，评分固定在下方独立文字层。允许文字层超出光斑，避免裁掉首尾字。小屏优先缩小装饰。珍珠库、导入和编辑沿用宽排版，背后的光斑横向展开，输入框保留局部衬底。每日提醒只显示小光斑、数量和操作。
5. **渲染与命中**。StudyProjection.Graphics 先把原创图形绘入透明纹理，独立绘制低分辨率辉光、内容采色的软光束和带横向缺损的主图。先试 20 个采样目标，稳态降低变化幅度。StudyProjection 管理定位、时序和命中，StudyPearlLearning.Pages 保留清晰文字、滚动和操作控件。桌面窗口的场景抓取只覆盖 Unity 自身，采用透明合成、文字描边和局部暗衬保证浅色桌面上的对比度。外围光晕、光束与空白区域放行鼠标。沿用现有 FSRS、导入和提醒逻辑。

### UNRESOLVED · 验证顺序

先做同一持珠位置的今日页静帧，对照原版金色帧检查单点发射、软光扇、碎横纹、背景透出和无框轮廓。再录接珠、校准、翻面、连续评分、收起还珠，检查翻面无整屏重闪、长答案滚动时评分位置固定。最后在 Windows 透明构建上复测深浅背景、16:9 与 16:10、贴边定位、外围穿透、输入框焦点及帧耗时。原截图版本、校准实时时长与光束闪动频率仍待连续录像核对。本轮仅调研，尚无新版渲染或构建结果。

## 2026-12-16 · 前景投影实施设计

MainScene 的相机正交尺寸为 3.9，背景透明。SSRoomPearls 运行时创建学习组件，屏幕位置由相机换算，TransparentWindow 询问学习组件决定鼠标穿透。将人偶手中珍珠作为夹爪的桌面对应点，按屏幕剩余空间选择斜向投射方向。预留宽页空间，换页时画心不跳动。沿用上节的实机依据与验证顺序。

- 今日页单独排版，计数居中，下方一行显示到期、逾期和新卡，主操作随队列变化。复习页将进度标记缩到上方，评分与滚动正文分开。宽页承载珍珠库、资料、编辑和提醒设置。三种版式共用金色线稿与柔光，空白处只绘光效。
- 图形层采用独立生成的珍珠纹样和进度弧，采样纹样绘制局部光晕。光束由同一发光点展开，阅读层使用清晰字形。校准只在接珠时触发。验证浅色桌面上的字形轮廓和暗衬强度。
- 导入分为原文获取、制卡、草稿确认三步。文件与粘贴均保留原始 Markdown 和来源，当前只执行本地规则。后续可在资料页增加制卡方式及等待、取消、失败状态，将模型结果映射到草稿后复用预览、去重和保存。手写单卡保留独立入口。本次不增加联网、密钥、模型配置或未开放的按钮。

### 实现入口与关键参数

| 入口 | 实装行为 |
| --- | --- |
| [StudyPearlLearning](../Assets/Scripts/Study/StudyPearlLearning.cs) | 接珠 0.27 秒，展开 0.55 秒，收光 0.20 秒，交还 0.27 秒。投影稳定后才开放命中。关闭释放本轮草稿引用。 |
| [StudyProjection](../Assets/Scripts/Study/StudyProjection.cs) | 排序 300。画心优先相对珍珠向屏幕内侧偏移 374、向上 240 个逻辑像素，靠上时改向下。以 712 × 520 的交互范围预留宽页空间，窗口变化时重算。打开后画心固定，光源继续跟手。今日页只命中主操作、底部工具和收起，其他页增加正文滚动区。 |
| [StudyProjection.Graphics](../Assets/Scripts/Study/StudyProjection.Graphics.cs) | 256 × 256 的原创珍珠纹样按进度重绘。今日页使用 650 × 650 的发光范围，环心上移 66，标称半径 118。复习页为 712 × 680，正文宽 414，评分固定。管理页为 960 × 680，内容宽 600。辉光可越过交互范围边缘。20 束光在独立子 Canvas 中共用一个网格，按纹样内圈采色，沿各自方向轻微摆动。 |
| [StudyPearlLight.shader](../Assets/Resources/StudyPearlLight.shader) | 三圈错时扩散。通过纹样的两级 mip 近似柔光，每秒四次插值更换短横纹，阅读区中心的碎光强度降低 87%。按实测减弱浅色桌面上的外围亮带。投影使用自身透明度，未采集桌面。文字保持独立，揭示答案淡入 0.12 秒。 |
| [StudyPearlLearning.Pages](../Assets/Scripts/Study/StudyPearlLearning.Pages.cs) | 空库主操作为导入资料，有可学卡时为开始复习，无可学卡时为珍珠库。复习队列、额度和 FSRS 沿用原逻辑。每日提醒使用独立小光斑，保留开始、稍后、今天不再提醒。 |

### 自动制卡的接入位置

[StudyMarkdown.ReadText](../Assets/Scripts/Study/StudyMarkdown.cs) 只读取文本，保留原有 2 MiB 文件限制。RenderImport 维护文件路径和粘贴文本，切换来源时分开保留。ShowLocalImport 负责本地语法提示。PrepareDrafts 取得完整原文和来源后才调用 StudyMarkdown.Parse。Preview 接收草稿列表及返回原文的回调，取消或移除最后一张均回到原输入，SaveDrafts 继续执行校验和去重。

后续在原文获取之后分派制卡方式即可。模型路径应直接接收原文，独立处理等待、取消、重试和关闭后迟到的响应。将返回的题面和答案转为本地新草稿，标识符和复习状态由本地生成。此处只记录设计，本版依旧按固定标记解析，没有 API 请求。

### VERIFIED · Windows 透明窗口验收

2026-12-16，Unity 6000.4.8f1，Windows x64，使用测试卡库。下列证据在本地 Builds/PearlLight-20261216 中，回放按抓帧间隔近似播放。

| 场景 | 实测与证据 |
| --- | --- |
| 2560 × 1440，深色 | 鼠标拖动房间珍珠，接稳后出现扩散环和发散光束，外围点透桌面。点击揭示答案，评分「记得」写入 rating 3，返回今日，打开珍珠库。 [接珠至翻面回放](../Builds/PearlLight-20261216/study.gif) · [校准](../Builds/PearlLight-20261216/calibration.png) · [今日](../Builds/PearlLight-20261216/Release-Wide-02-today.png) · [复习](../Builds/PearlLight-20261216/review.png) · [珍珠库](../Builds/PearlLight-20261216/library.png) |
| 文件导入 | 输入测试文件路径，切换至粘贴再切回，路径保留。取消预览后再次预览并保存两张，测试库由 5 张增至 7 张。 [粘贴页](../Builds/PearlLight-20261216/paste.png) · [切回文件](../Builds/PearlLight-20261216/import.png) · [草稿](../Builds/PearlLight-20261216/draft.png) · [保存后](../Builds/PearlLight-20261216/saved.png) |
| 1600 × 1000，深浅拼接 | 长答案滚动后评分位置固定，可写入记录。Esc 收起后同一珍珠可重新拖给人偶。 [长答案](../Builds/PearlLight-20261216/long-answer.png) · [收起还珠](../Builds/PearlLight-20261216/return.gif) |
| 屏幕左上与空库 | 发射点约 (383, 387)，投影转向右下，未遮住脸。进入资料页和手动新建页，退出未写入卡片。 [空库](../Builds/PearlLight-20261216/Release-Edge-02-today.png) · [手动入口](../Builds/PearlLight-20261216/Release-Edge-04-manual.png) |
| 提醒 | 测试库触发提醒，点「稍后」写入延后时间。 [提醒](../Builds/PearlLight-20261216/daily.png) |
| 人偶动作回归 | 静置、向右拖动、停稳、快速反向拖拽并松手。底座在下边缘移动，臂杆展开时末端保持连接，主缆有弯曲余量和余摆。记录中最大 socketError 为 0，最大 maxChordRatio 为 1。 [回放](../Builds/PearlLight-20261216/motion.gif) · [轨迹](../Builds/PearlLight-20261216/Motion/trace/arm-pose.csv) |

[采样汇总](../Builds/PearlLight-20261216/qa-results.txt)记录 ShowMedia 期间相邻轨迹时间差，排除大于等于 0.5 秒的间隔。两种宽高比下中位数均约 4.16 毫秒，该值包含整个播放器更新，未单独测量 GPU 开销。粘贴文本的独立保存、手动新建的保存和其他三个评分未在这轮端到端复测。

### VERIFIED · 编译与部署

首次编译暴露 BuildActions 参数不匹配，已修正。[最终构建日志](../Builds/PearlLight-20261216/build-04.log)记录脚本与 Shader 编译通过，Windows 构建成功。临时包验证后更新 Iterator_Build，全部 187 个文件与[哈希清单](../Builds/PearlLight-20261216/player-sha256.csv)一致。正式路径启动完成[截图](../Builds/PearlLight-20261216/Installed/capture.png)后正常退出。[启动日志](../Builds/PearlLight-20261216/installed.log)有一条 ComputeBuffer 回收提示，12 月 11 日的日志也有同一提示，来源尚未定位。
