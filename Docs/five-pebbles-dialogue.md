# 五块卵石的桌面对话

2026-12-16

## 参考和边界

- 本机 Rain World v1.11.8，程序集 SHA-256 `b6be1d4e18ce219d21091b51564cb6a11c1e4106b41de903eb8e58849cb16fdb`。REA 托管成员证据 `ev_4e8ed72cbbb2f646f35961ffafe64dc9d96311913a0ae413fc40821830884cca` 匹配 HUD.DialogBox、Conversation、SSOracleBehavior 和 HUD.HUD。以下方法体按同一程序集用 ILSpy 11.2 核对。
- 录屏 `2026-07-21 21-49-36.mp4` 中仰望皓月的海岸线房间，10:47–10:52，录制版本待确认。白色细圆角边、黑底、左对齐的白字，整框位于屏幕底部中央。10:47.5 上句清空后框缩小，10:48 起下一句在定宽框中逐字出现。两行时向上加高。[逐帧参考，每格 0.25 秒](../Builds/Dialogue-20261216/moon-1047.png) · [10:50 全帧](../Builds/Dialogue-20261216/sample-650.png)
- 五块卵石 SS_AI 的[用户录像 00:34](ref/ss-arm/native/frames/t034.png)显示人偶在右下，底部有轨道和主缆。00:00–02:09 的逐秒样本未找到可量取的对白框。五块卵石中文实机字形和安全区像素偏移待确认。
- `SSOracleBehavior.dialogBox` 在初始化时指定纵向偏移 −10。`Conversation.TextEvent.Activate` 先替换文本参数，再把消息和额外停留交给 HUD。通用框与 ShowMedia 房间图片各自绘制。原版框宽取整句测宽加 30，高取行高乘行数加 20，边宽 2，黑底透明度 75%。中心横坐标为屏宽一半，纵坐标为安全区加 10 加每行 15。以 40 Hz 推进，开合各 6 刻，宽度由 40 按进度平方根展开，高度由一半线性展开。中文每 3 刻一个字，显示完整后停留字数加 40 刻，再加语句自己的停顿。
- 语气参考同版本 SSOracleBehavior 中的复访、打断以及对公民身份的反应。先承认身份，继而精确纠正对方，偶尔以反问收尾。玩家属于建造他的古人这一点是桌宠的背景设定。所有事件台词为新写的中文对白。

## 详细设计

在 MainScene 的 IteratorPuppet 上挂独立对白组件。读取已有的观察、避让、拖动和房间珠状态。开场分两句，读完才记为见过。再启动用短问候。轻点人偶可主动搭话，拖动松手、打扰冥想、贴脸退避和放回房间珍珠各有相应短句。主动操作优先，连续动作限频，同一时刻只播放一组。右键设置、放映和学习共用 ShowMedia 状态，进入时清空对白，退出后抛弃过期事件。Esc 收起对白。

沿用场景 48 × 36 的房间和现有鼠标感知时机。屏幕底部的对白以 768 高为比例参考，按桌面工作区保留任务栏余量。整句先排版，逐字显现时固定换行。文字使用本机中文字体，圆角由程序绘制，整层允许鼠标穿过。称呼从一处读取，默认「公民」，后续自定义入口可接到同一处。

## 后续 DeepSeek 接入设计

固定事件由本地选择整组台词，每次消耗 0 个模型 token。将来只对自由提问、引用上文或本地剧情未覆盖的意图发请求。把稳定的人格、输出限制放在固定前缀，称呼和事件参数在本地替换。每次只带当前问题、相关状态和最近一两轮，较早事件保留结构化事实，例如已见面、最近一颗珠、末次触发和未答问题。固定台词以事件 ID 在本地记账，追问原话时再展开相关一句。输入按预算截断，输出限一两句，使用同一对白框。相同请求在飞行期间合并，按会话和事件版本丢弃过期响应。超时走本地短句。结合实际 usage 统计缓存命中与费用。此阶段全部离线。

## 实现与实机验收

- [OracleDialogue](../Assets/Scripts/OracleDialogue.cs) 由 [MainScene](../Assets/Scenes/MainScene.unity) 挂载。启动 1.25 秒后问候，两句初见播完写入 `Dialogue.Introduced`。再次启动进入复访。默认称呼由场景的 `address` 注入每句的 `{address}`。当前设置页尚无改名入口。
- [PuppetDrag](../Assets/Scripts/PuppetDrag.cs) 按下时确认命中人偶，松开时根据拖动记录区分轻点与移位。轻点间隔下限 0.4 秒，4 秒内继续点按会依次触发回应、提醒和反问，继续连点时安静下来。拖动和普通珍珠各自冷却 6 秒，环境反应距离上次发言至少 15 秒。
- [DialogueHud](../Assets/Scripts/DialogueHud.cs) 按整句话的实测宽高布局，使用屏幕空间 Canvas 和九切片边框，字形来自 Windows 中文字体。单行测试中逐字帧和完整帧的上边直线段同为 541 像素，双行框向上扩展。鼠标可穿透对白。设置、递交珍珠进入学习投影和 Esc 都能清空对白。[逐字](../Builds/Dialogue-20261216/Verified/First/01-typing.png) · [完整](../Builds/Dialogue-20261216/Verified/First/02-full.png) · [双行](../Builds/Dialogue-20261216/Verified/First/03-second.png) · [1600 × 1000 复访](../Builds/Dialogue-20261216/Verified/Return/13-return.png)
- 2560 × 1440 透明窗口下已用系统鼠标核对[连续轻点](../Builds/Dialogue-20261216/Verified/Actions/06-impatient.png)、[松手](../Builds/Dialogue-20261216/Verified/Actions/08-drop.png)、[普通珠](../Builds/Dialogue-20261216/Verified/Actions/12-marble.png)、[打断冥想](../Builds/Dialogue-20261216/Context/Meditate/speech.png)、[贴脸退避](../Builds/Dialogue-20261216/Context/Idle/speech.png)和[学习投影](../Builds/Dialogue-20261216/Context/Idle/study.png)。静置、向侧边移动、快速反向拖动和松手后人偶保持连接，主缆可见弯曲。动作记录共 4065 帧，最大末端误差 0，最大臂杆弦长比 1。[画面索引](../Builds/Dialogue-20261216/motion-review.png) · [动作数据](../Builds/Dialogue-20261216/Verified/Actions/trace/arm-pose.csv) · [交互测试](../Builds/Dialogue-20261216/Verified.log) · [情境测试](../Builds/Dialogue-20261216/Context.log)
- Unity 6000.4.8f1 Windows x64 编译和构建通过。安装前逐文件核对 187 个文件，替换后从 Iterator_Build 启动并确认窗口出现。退出日志仍有 ComputeBuffer 回收提示，旧版投影验证日志中也有同类提示。[构建](../Builds/Dialogue-20261216/build-2.log) · [安装](../Builds/Dialogue-20261216/Install.log) · [启动](../Builds/Dialogue-20261216/Installed-Player.log)
