# 学习文档珍珠化：开源项目复用调研

调研日期：2026-12-07  
范围：GitHub 上可复用的文档制卡、主动回忆、间隔复习项目；对照当前 DesktopIterator 的 Unity 珍珠和交互实现。以一手仓库、源码、许可证和 API 文档为依据。

## 结论

没有一个开源桌面学习应用能作为 Unity 内部件直接整体复用。最贴近本项目的组合是：

1. 借鉴 **Obsidian Spaced Repetition** 的 Markdown 问答/填空格式与卡片工作流。
2. 用 **FSRS** 做复习间隔；优先评估 MIT 的 **FSRS-Sharp** C# 实现，但先核对它的 `net8.0` 目标框架与 Unity Player 兼容性。
3. 沿用本项目的 `IteratorPearl` 渲染和拾取，新增独立的卡片数据、复习弹层与持久化；让卡片 ID 关联珍珠实例，避免把文档和排程状态塞进纯显示对象。
4. 把 **AnkiConnect** 留作已有 Anki 用户的可选本机桥接，不把 Anki 全套代码嵌入 Unity。

首版范围按以下内容收敛 Markdown 导入、Q/A 与 cloze、预览编辑、本地保存、翻面和 Again/Hard/Good/Easy 自评。PDF/DOCX、自动生成卡片与 Anki 同步会增加不同的导入或运行时依赖，应在确定目标格式和离线要求后单独排期。

## 本地实现基线

以下为仓库代码检查到的事实（VERIFIED）：

- [`IteratorPearl.cs`](../Assets/Scripts/IteratorPearl.cs) 只有位置、持有状态、编号、渲染与运动状态；`Initialize` 接受 sprite 和颜色，不包含题面、答案或卡片 ID。
- [`SSRoomPearls.cs`](../Assets/Scripts/SSRoomPearls.cs) 的 `CreateDataPearl` 立即创建 `IteratorPearl` 并放入 `loosePearls` 运行时列表。该列表在 `LateUpdate` 中逐步更新和绘制；没有看到学习卡片或文档的保存路径。
- [`ShowMediaSettings.cs`](../Assets/Scripts/ShowMediaSettings.cs) 目前提供人偶右键设置面板、原版投影播放和若干 `PlayerPrefs` 偏好保存。搜索 `Assets/Scripts` 未找到 `JsonUtility`、SQLite 或卡片数据读写；唯一匹配的普通文件写入在诊断截图/轨迹工具中。
- 项目使用 Unity `6000.4.8f1`；当前 `Packages/manifest.json` 有 UGUI 和 Unity AI Inference 包，但没有已接入的学习卡片、Markdown/文档导入或间隔复习依赖。

所以，现有珍珠可复用为视觉/拖拽外壳；持久化的卡片内容与排程需要新增。将卡片当作 `IteratorPearl.Number` 的新含义会与现有房间珠编号/观察逻辑耦合，应该保持分离。

## 候选项目

| 项目 | 一手证据 | 可复用部分 | 许可证与边界 | 对本项目的适配结论 |
|---|---|---|---|---|
| [Obsidian Spaced Repetition](https://github.com/st3v3nmw/obsidian-spaced-repetition) | [README](https://github.com/st3v3nmw/obsidian-spaced-repetition/blob/master/README.md)、[parser.ts](https://github.com/st3v3nmw/obsidian-spaced-repetition/blob/master/src/parser.ts)、[FSRS 排程数据结构](https://github.com/st3v3nmw/obsidian-spaced-repetition/blob/master/src/scheduling/algorithms/fsrs/serialized-schedule-data.ts) | Markdown 单行问答 `Question::Answer`、反向问答 `Question:::Answer`、多行 `?`/`??`、`==cloze==`/加粗/花括号填空；支持 FSRS 或 SM-2，并按标签/文件夹组织卡组。 | MIT；实现是 TypeScript/Obsidian 插件，不是 Unity 可直接载入的组件。 | **最适合作为卡片格式与导入交互参考。** 可以先识别其语法并在 Unity 内提供预览/编辑；如复用解析器代码，保留 MIT 许可证声明并核对所需依赖。 |
| [FSRS-Sharp](https://github.com/Overmiind/FSRS-Sharp) | [README](https://github.com/Overmiind/FSRS-Sharp/blob/main/README.md)、[项目文件](https://github.com/Overmiind/FSRS-Sharp/blob/main/FsrsSharp/FsrsSharp.csproj)、[参考实现对照测试](https://github.com/Overmiind/FSRS-Sharp/blob/main/Tests/ReferenceParityTests.cs) | C# FSRS-6 scheduler；卡片状态与排程字段独立，可按 Again/Hard/Good/Easy 记录复习并得到更新后的状态。仓库报告与 `py-fsrs 6.3.2` 对照覆盖 64 个场景、692 次复习。 | MIT；项目文件目标是 `net8.0`。 | **最贴近 Unity 的算法源码候选，但不是已验证的即插即用 DLL。** 当前 Unity 版本和 API Compatibility 配置已在本地确认，实际构建兼容性仍需在实现阶段试接；若目标框架不兼容，再评估保留算法行为的 Unity 目标框架移植和上游参考向量对照。 |
| [Anki](https://github.com/ankitects/anki) + [AnkiConnect](https://github.com/FooSoft/anki-connect) | [Anki 源码/许可证](https://github.com/ankitects/anki)、[AnkiConnect README](https://github.com/FooSoft/anki-connect/blob/master/README.md)、[API v1](https://github.com/FooSoft/anki-connect/blob/master/API_V1.md) | Anki 是成熟的完整记忆卡片应用。AnkiConnect 给运行中的 Anki Desktop 提供本机 HTTP/JSON API，包含取复习队列、提交评分和导入文件等接口；Unity 可以作为卡片外观/交互前端，排程留给 Anki。 | Anki 为 AGPL-3.0-or-later；AnkiConnect 为 GPL-3.0。接口需要 Anki Desktop 和插件处于运行状态，卡片库仍由 Anki 管理。 | **最佳成熟度参照；已有 Anki 使用者可选桥接。** 对独立桌宠而言依赖外部应用；直接复制 GPL/AGPL 源码前要先做许可证适配判断。 |
| [doc2anki](https://github.com/SOV710/doc2anki) | [README](https://github.com/SOV710/doc2anki/blob/main/README.md)、[pyproject.toml](https://github.com/SOV710/doc2anki/blob/main/pyproject.toml)、[LICENSE](https://github.com/SOV710/doc2anki/blob/main/LICENSE) | Markdown/Org 文档 AST 切分，通过兼容 OpenAI 的模型 API 生成问答和 cloze，并导出 `.apkg`；可参考导入、生成、预览/导出流程。 | Python `>=3.12`，需外部模型 API；LICENSE 文本虽写 MIT，版权年份与持有人仍为占位内容。 | **只适合作为文档制卡流程参考。** 目前暂不纳入桌宠运行时；自动生成会引入 Python/API/隐私选择，文档格式与服务依赖也要先定。 |

## 接入结构（CANDIDATE）

```text
Markdown 文档
    ↓ 解析与预览编辑（Obsidian 卡片语法）
StudyCard（稳定 ID、来源、题面、答案、标签、FSRS 状态）
    ↓ 本地持久化 / 到期卡片查询
卡片 ID ↔ 珍珠外观（沿用 IteratorPearl 的绘制与拖拽）
    ↓ 点击显示题面 → 揭示答案 → Again / Hard / Good / Easy
FSRS 更新排程 → 本地保存下次到期时间
```

复用边界：

- **卡片语法**：优先兼容 Obsidian 插件已有的 Q/A 和 cloze 约定，支持源文件分组和题目预览。不要把原始文档直接覆盖成卡片，保留来源路径/标题以便回查。
- **排程**：为 `StudyCard` 保存 FSRS 状态（至少包括 due、stability、difficulty、state、reps、lapses、lastReview 等）；通过窄接口封装 scheduler，避免场景/输入代码绑定具体库。FSRS-Sharp 与 Unity 的兼容性要以实际编译结果决定。
- **珍珠**：`IteratorPearl` 保持通用渲染/移动；由新的学习管理组件维护 `cardId -> pearl` 映射和到期列表。用户拾取一颗学习珍珠时打开题面，显式翻面后再评分；评分后保存排程并更新该珠的状态。
- **存储**：首版可将卡片/排程保存在 `Application.persistentDataPath` 下的版本化本地文件；日后需要大规模全文检索、迁移或同步时再比较 SQLite/Anki 桥接。源码文档可保留原文件，只存引用和导入快照策略需在实现时确定。
- **自动制卡**：`doc2anki` 证明了 LLM 从文档到 Q/A/cloze 的一种流程，但不是必需的 SRS 核心。是否离线生成、模型由谁提供、是否接受把文档片段发给 API，以及首版输入格式（Markdown/TXT/PDF/DOCX）仍为 **UNRESOLVED**。

## 需要实现阶段验证的事项

- FSRS-Sharp `net8.0` 程序集能否被当前 Unity Player 配置载入；如需移植，固定一组来自上游 parity 测试的输入并逐次比较 next due、stability、difficulty 和 state。
- Markdown 导入对中文标点、嵌套格式、图片/代码块、同一文件多张 cloze 卡的解析规则。
- 珍珠拾取与人偶拖动、现有 ShowMedia 右键面板之间的输入优先级，以及多张到期卡的展示/归档方式。
- 目标文档格式和自动生成方案确定后，再选择 PDF/DOCX 解析器或本地/远程模型；当前仓库没有这些学习导入路径。

## 参考

所有开源项目事实均链接至其 GitHub README、源码、API 文档或许可证。项目内基线链接至本仓库实现。许可证和上游代码可能变化，开始集成前应固定仓库 commit 并再检查许可证及依赖。


