# 更新记录（Changelog）

## v2.0.0（2026-12-27 · 多管线 + P0 缺陷修复）

- **修 P0：转回 Standard 时 keyword 被自家清理器删掉**——`MaterialCleaner.RemoveUnusedKeywords` 增加 `keywordSpace` 判断：当前 shader 声明（或材质正开着）的 keyword 一律保留，只删真正的旧管线残留。回归测试（Standard + `_ALPHATEST_ON`/`_NORMALMAP`/`_EMISSION`）实测 3 个 keyword 全部保留、删除 0 个
- **修 P0：「全部转 Cutout」对半透源无效**——`alphaPolicy == 2` 现在对 Opaque / Fade / Transparent 一律生效，并在报告备注里写明原模式
- **修 P0：状态不可转的项能被勾选并带进确认窗**——列表勾选框与 `ConvertSelected` 双重过滤 `convertable`
- **修报告计数**：新增 `totalWritten`（默认值 + 面板 + 继承合计），不再把 UTS2 的「默认值 107 项」覆盖成总数；README 的 107 / 114 混用同步订正

- **架构重构**：`Converter` 从「写死 Standard → UTS2」改为编排器（识别源 → 读成语义中间层 → 交给目标适配器写）。新增 `Core/Pipeline.cs`（`PipelineAlphaMode` / `CanonicalMaterial` 22 槽 / `PipelineBase` / `PipelineRegistry` / `Mat` 工具）
- **新增 4 个管线适配器**：`PipelineStandard.cs`、`PipelineUts2.cs`、`PipelineLilToon.cs`、`PipelinePoiyomi.cs`；UTS2 写逻辑（默认值 / 28 项设置 / ShadeMap / 变体选择 / `_Clipping_Level` / `_EMISSIVE`）原样搬进 `PipelineUts2`
- **接入 lilToon**：按「透明档位 × 描边开关」选 6 个变体（`lilToon`、`Hidden/lilToonOutline`、`Hidden/lilToonCutout(Outline)`、`Hidden/lilToonTransparent(Outline)`）；写主贴图+ST/主色/法线/发光（`_EmissionBlend`）/`_Cutoff`/描边/阴影三项/MatCap/边缘光/预乘混合/`_Cull`
- **接入 Poiyomi**：`_Mode` 按真值映射（**TransClipping = 9**，与 Standard 的 0/1/2/3 不同）；描边是 `_EnableOutlines` + `_LineWidth` + `_LineColor`；`_Mode` 与 blend 状态一起写；Decal / AudioLink / Dissolve / 发光动画记入丢弃清单
- **新增「目标管线」下拉 + 「透明处理」策略**（跟源走 / 全部不透明 / 全部 Cutout）；设置区按目标管线切换（UTS2 28 项 / lilToon 7 项 / Poiyomi 5 项 / Standard 0 项）
- 列表页新增「源管线 / 模式 / 状态」列，状态判定走注册表（不支持 / 已是目标 / 目标未安装 / 会丢描边等）
- 转换报告升级：源管线 → 目标管线、透明模式、写入项数、孤儿属性、残留 keyword、**丢弃清单、备注**
- **双面继承**：源材质 `Cull Off` 时压过面板剔除设置，目标不支持（Standard）则记丢弃
- 配置 schema 升到 2：新增 `targetPipeline` / `alphaPolicy` / `lilToon*` / `poiyomi*`；`Clamp()` 补夹取与管线白名单；v1 配置兼容读取（`PrefsKey` 未变）
- 菜单与窗口标题改为「材质管线转换器」，**目录与命名空间仍保留 `UTS2MaterialConverter`**
- 源码整理：`Core/ShaderLocator.cs`、`Model/ConversionReport.cs`、`Model/MaterialEntry.cs`、`UI/ConverterStyles.cs`、`UTS2MaterialConverterMenu.cs` 并入其它文件后删除（升级需整目录替换）。现 15 个 .cs
- 属性名机器核对：lilToon 26/26、Poiyomi 23/23 全部命中；修正 `_Decal0Texture` → `_DecalTexture`、确认 MatCap 槽是 `_Matcap`
- 未完成：VRChat Toon Standard / MToon 适配器（v2.0.1）；JSON profile 与 URP（v2.1 / v3.0）；GUI 交互待手点验收（转换核心已用批处理脚本跑通 5 条路径）

## v1.1.2（2026-12-26 · 撤销错误定位）

- **撤销 v1.1.1 的错误定位限制**：插件恢复为「不限模型类型」，二次元 / 卡通角色效果最佳
- 删除 `Core/AvatarScope.cs`：该文件用反射检测 `VRC_AvatarDescriptor`，把「选中对象没挂 Avatar 组件」误报成「未检测到 VRChat Avatar SDK」，即使已装 SDK 也会拦截转换
- 移除转换按钮的 Avatar 层级拦截、`BLOCK:` 状态禁用逻辑、`ConvertSelected` 内的二次拦截
- 移除「我确认本次勾选的材质均来自 VRChat 人体 / 福瑞 Avatar」强制勾选
- 窗口标题、说明、警告区、三步确认窗文案全部改为通用表述
- 面板「场景灯过滤」标签去掉 VRChat 字样

## v1.1.1（2026-12-26 · 定位修正，已撤销）

- ~~定位更正为「VRChat 人体 / 福瑞专用」~~ —— 方向错误，v1.1.2 已完整回退
- ~~新增 `AvatarScope` 适用范围校验与非 Avatar 拦截~~ —— 已删除

## v1.1.0（2026-12-26）

- 新增插件内设置面板：**28 项**常用参数直接可调，不用改代码重编译
- 新增配置**导出 / 导入**（`.json`，缩进排版人可读；缺字段填默认、越界值自动 Clamp 回合法范围）
- 面板设置自动记忆（`EditorPrefs`），关窗口、重启 Unity 都不丢
- 模板材质槽位改为「**一键填充设置**」，不再在转换时隐式覆盖（优先级只剩一条线）
- 阴影色默认改**纯白**（对齐 8 个真实成品材质，观感平涂）
- ShadeMap 默认改「**塞贴图**」（`_1st_ShadeMap` / `_2nd_ShadeMap` 指到 MainTex），开跟随开关保留为选项
- 贴图 **Tiling / Offset 一并继承**，源材质缩放过贴图不会错位
- 透明语义复刻：Cutout → Clipping（`_Clipping_Level = Clamp(0.5 − _Cutoff, 0, 1)`）；Fade / Transparent → TransClipping（关闭裁剪、保留平滑 alpha）
- keyword 清理改保守策略：`m_InvalidKeywords` 全清，`m_ValidKeywords` 只删 14 项 Standard 残留名单
- `_utsVersion` 写死 2.09（插件基线 v2.0.9）
- 警告区改为深色小单元格面板（复用 ShapeKeyExpressionsMenuGenerator 冲突弹窗样式）：危险项（红）与提示项（琥珀）分组、单组超 8 条自动折叠；内容随清理开关 / 扫描范围 / 共用材质动态增减，并明确「重启 Unity 后 Ctrl+Z 失效」
- 源码文件精简：14 个 .cs 合并为 9 个（菜单入口 / 列表行模型 / 窗口样式并入 `ConverterWindow.cs`，ShaderLocator / ConversionReport 并入 `Converter.cs`）；另新增 `UI/ConvertConfirmWindow.cs`，现共 10 个 .cs
- 新增转换前**三步确认弹窗**（`UI/ConvertConfirmWindow.cs`）：列出待转换材质名单与扫描范围 → 勾选已读 → 手打「转换」→ 按住 2.0 秒；视觉弱化（琥珀标题、无警戒条纹），防呆强度保留。关窗 / Esc = 取消
- 修复：确认弹窗（模态窗）改由 `delayCall` 在 GUI 事件之外弹出，避免打断 GUILayout 组栈导致「弹窗关了但主窗口点不动」
- 稳健性优化：转换入口 Clamp 防御、清理器无改动不落盘、单材质不闪进度条、导出自动补 `.json`、颜色越界 Clamp

## v1.0.0（2026-12-26）

- Standard → `Toon_DoubleShadeWithFeather` 单材质转换（含 Cutout / Transparent / Specular setup 分支）
- 复选框批量转换窗口 + Console 报告 + Undo 整体回滚
- 114 项默认值字典（对齐 Base.mat 实测真值）
- Standard 孤儿属性 / 残留 keyword 清理
