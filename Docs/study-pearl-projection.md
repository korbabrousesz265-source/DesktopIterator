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
