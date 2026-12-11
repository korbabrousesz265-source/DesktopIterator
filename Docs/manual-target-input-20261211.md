# 长按指定目的地（2026-12-11）

## 参考与边界

- 对照现有 `Docs/rain-world-arm-cable-reconstruction.md` 的本地 Rain World `Assembly-CSharp.dll` 记录：SHA-256 `b6be1d4e18ce219d21091b51564cb6a11c1e4106b41de903eb8e58849cb16fdb`。`OracleArm.Update` 将人偶目标与四边滑轨底座联动，关节末端接到第二身体块。桌面鼠标长按是本项目的输入适配，不能声称来自原游戏。
- 可见参考为 `Builds/PuppetBodyPreview/ReferenceAt5s.png`，取自未标注版本的仰望皓月房间录像 `00:05`。画面可见：机械臂从边框引出并经多关节连接人偶，主缆留有弯曲余量。这个单帧无法判定鼠标交互或帧间速度；五块卵石的房间配置需要单独判断。
- 当前 Unity `MainScene` 的滑轨对应实际透明窗口四边；长按目标先按脑部视口内边距限制，再通过现有曲线路径、身体加速和机械臂可达约束推进。

## 修改

- 按下时清除旧自主路径及机械臂路线，保持当前位置。鼠标移动超过 4 屏幕像素后才发出第一个目的地；后续至少移动 2 像素才更新目标。
- 长按时只推进脑部路径，不触发闲置、珍珠或靠近鼠标行为。机械臂读取路径当前点，身体仍使用原有加速、滑轨规划和杆长约束；方向大幅变化时以限频方式重规划。
- 松手时取消未完成的鼠标目标和底座路线，停在实际位置。原有自主行为在短暂冷却后恢复。

## Windows 透明窗口检查

- Unity `6000.4.8f1` 构建日志：`Builds/ManualTarget-20261211-build-final.log`，含 `Build Finished, Result: Success`。
- `Builds/ManualTarget-20261211/HeldMoveRelease/`：固定目标回放，`0.5–1.2 s` 按住未移动时身体位移为 0；随后目标设为 `(4, 2)`，`3.3 s` 提前释放后停在实际到达处。
- `Builds/ManualTarget-20261211/LongHold/`：目标 `(4, 2)`，持续按住后到达 `(4, 2)`。整段关节末端误差为 0，最大相邻关节长度比为 1。
- `Builds/ManualTarget-20261211/RealMouseDpiAware/` 和 `ReverseMouse/`：用真实 Windows 鼠标事件在 2560×1440 DPI 坐标下按压、移动和释放。反向移动时人偶转向，没有位置跳变；该段最大单步身体位移约 `0.103` 世界单位，关节末端误差为 0，最大杆长比为 1。释放后短暂保持，再由原有闲置行为继续活动。
- 各回放保留逐帧 PNG、`arm-pose.csv` 和 `Player.log`。录制使用透明播放器；黑色背景来自透明截图的查看方式。
