# 材质管线转换器（原 UTS2 材质转换器）

> 💡 **定位**：在 VRChat 模型圈常见的几条卡通材质管线之间**批量互转**——Standard、UTS2、lilToon、Poiyomi。
> 一条材质从哪条管线来、要转到哪条管线去，由面板上的「目标管线」下拉决定；**源管线自动识别**。
> **只要模型上有这些材质球，这个插件就能用**——与模型类型无关，人物、福瑞、道具、场景、载具都行。

> ✅ **当前状态：v2.0.0（多管线）**。4 条管线（Standard / UTS2 / lilToon / Poiyomi）已接入；Unity 2022.3.22f1 里导入 + 脚本编译零错误，批处理跑通 5 条转换路径，另外用回归测试确认「转回 Standard 后 keyword 不被清理器误删」。**GUI 交互（下拉、勾选、确认窗、Undo）仍需你在真实工程里手点一遍**；转换核心不要盲信报告，见文末「已知问题」。

> ⚠ **本插件不包含任何第三方 shader**。UTS2（Unity-Chan License 2.0）、lilToon（MIT）、Poiyomi（付费/免费版授权见其官方）都需要你自己安装。

## 支持的管线

| 管线 | 作为源 | 作为目标 | 说明 |
|---|---|---|---|
| Unity Standard / Standard (Specular) | ✅ | ✅ | Unity 内置，无需安装 |
| UTS2（`Toon_DoubleShadeWithFeather` 系） | ✅ | ✅ | 需安装 UTS2 v2.0.9；透明会自动切 `_Clipping` / `_TransClipping` 变体 |
| lilToon 2.x | ✅ | ✅ | 需安装 lilToon；透明/描边靠**换 shader 变体**表达（`lilToon` / `Hidden/lilToonCutout` / `Hidden/lilToonTransparent`，描边版是 `Hidden/lilToonOutline` 等独立变体） |
| Poiyomi Toon 10.x | ✅ | ✅ | shader 名是 `.poiyomi/Poiyomi Toon`（**开头有个点**）；`_Mode` 枚举与 Standard 不同，插件已按真值映射 |
| VRChat Toon Standard | ⏳ 待补 | ⏳ 待补 | 属性真值已核实，适配器计划在 v2.0.1 |
| MToon（VRM） | ⏳ 待补 | ⏳ 待补 | 同上 |

4 条已接管的管线两两互转 = 最多 **12 条路径**（源=目标时列表会标「已是目标管线」并禁止转换）。

## 安装

1. 装好你要用的 shader（UTS2 / lilToon / Poiyomi，至少一个）
2. 把本目录整个放进 Unity 工程的 `Assets/Editor/` 下（即 `Assets/Editor/UTS2MaterialConverter/`）
   - **升级安装时整目录替换**：v1.x 的 `Core/ShaderLocator.cs`、`Model/ConversionReport.cs`、`Model/MaterialEntry.cs`、`UI/ConverterStyles.cs`、`UTS2MaterialConverterMenu.cs` 已在 v2.0 并入别的文件，残留会和新文件里的同名类型重复定义、编译报错
3. 菜单栏 `Tools > 材质管线转换器`

## 用法

1. 打开 `Tools > 材质管线转换器`
2. 顶部选**目标管线**（下拉里会标「已检测 / 未检测」；未安装的目标不能选）
3. 选「透明处理」策略：跟源走 / 全部转不透明 / 全部转 Cutout
4. 在设置区调该目标管线的参数（切目标管线，设置区自动换成对应的那组）
5. 选扫描范围：选中物体 / 选中材质 / 整个项目（仅 `Assets/`）
6. 勾选要转换的材质（可转换的默认勾选）
7. 点「转换选中材质（可 Undo）」→ 过三步确认窗
8. Console 看每项报告：源管线 → 目标管线、透明模式、写入了多少项、**哪些东西搬不走**

## 转换设置（按目标管线分组）

| 目标 | 可调项 |
|---|---|
| **UTS2** | 原来的 28 项（描边 / 阴影 / 高光 / 边缘光 / MatCap / 渲染清理），一个没少 |
| **lilToon** | 描边开关、宽度（0–1）、颜色、阴影色、阴影分界、阴影柔化、剔除 |
| **Poiyomi** | 描边开关、宽度（Outline Size）、颜色、阴影色、剔除 |
| **Standard** | 无可调项（Standard 本身没有这些概念），只有公共的继承/清理开关 |

公共开关（所有目标通用）：是否继承法线、是否继承发光、是否清孤儿属性、是否清残留 keyword。

> 设置会自动记住（`EditorPrefs`），可以「导出…」成 json、「导入…」别人的一套，或「重置」回出厂值。
> v1.x 的旧配置文件直接能读，缺的新字段自动补默认值。

## 转换时做了什么

**所有管线共用一条优先级**：目标默认值 → 面板设置 → 源继承项。

| 目标 | 写入内容 |
|---|---|
| UTS2 | 107 项内置默认值 + 面板 28 项 + 主贴图/主色/法线/发光/ShadeMap；按透明档位换 `_Clipping` / `_TransClipping` 变体并写 `_Clipping_Level = 0.5 − _Cutoff` |
| lilToon | 主贴图 + Tiling/Offset、主色、法线、发光（`_EmissionBlend` 当开关）、`_Cutoff`、描边宽度/颜色、阴影三项、MatCap、边缘光、预乘混合（透明用 `One / OneMinusSrcAlpha`）、`_Cull` |
| Poiyomi | `_Mode` + `_SrcBlend`/`_DstBlend`/`_ZWrite` 一起写、主贴图/主色、法线、发光、`_Cutoff`、`_EnableOutlines`+`_LineWidth`+`_LineColor`、阴影色、MatCap、边缘光 |
| Standard | `_Mode` 0/1/2/3 + 对应 keyword + blend、主贴图/主色、法线、发光、`_Cutoff`；描边/MatCap/边缘光如实记「丢弃」 |

**双面继承**：源材质是双面（`Cull Off`，头发片、裙摆常见）时，会压过面板的剔除设置写成双面，并在报告里记一笔；目标是 Standard 时双面无法表达，记「丢弃」。

## 能搬什么、搬不走什么

| 类别 | 内容 |
|---|---|
| **1:1 能搬** | 主贴图 + Tiling/Offset、主色、法线 + 强度、发光贴图/颜色、（同档）透明模式、双面、描边颜色/宽度、阴影色、MatCap 贴图/颜色、边缘光颜色 |
| **只能近似** | 阴影分界（各家参数含义不同：`_BaseColor_Step` ↔ `_ShadowBorder`）、描边宽度的量纲（UTS2 是 0–100，lilToon 是 0–1，Poiyomi 的 Outline Size 又不同，按面板值写入后仍需人眼微调） |
| **搬不走（报告里逐项列出）** | Poiyomi 的 Decal / AudioLink / Dissolve / 发光动画 / 多 MatCap；lilToon 的 Fur / Gem / OutlineTex；UTS2 的 AngelRing / Emissive 动画 / ShadePosition 贴图。目标是 Standard 时，描边 / MatCap / 边缘光全部丢弃 |

**这是「换管线的起点」，不是无损翻译器。** 转完建议按目标管线的手感再过一轮。

## 已知限制

- 仅支持 Unity 2022.3 及以上（编辑器 API）
- 仅同项目内转换，不支持跨项目搬材质（颜色空间问题）
- 转换是**原地修改**（Ctrl+Z 可整体回滚），建议先备份工程；**重启 Unity 后 Undo 记录清空**
- 点「转换选中材质」后先弹**三步确认窗**：勾选已读 → 手打「转换」→ 按住 2.0 秒
- 描边宽度是**全局一套值**；眼睛、牙齿、指甲等小件若不该有描边，转换前取消勾选，或转完单独改 0
- lilToon 的 OnePass/TwoPass 透明、Tessellation、Fur、Gem 等特殊变体**不作为目标**（作源能读，转出去会落到标准 6 个变体上）
- Poiyomi 的 Additive / Soft Additive / Multiplicative 等混合模式没有对应档，作源时统一按 Transparent 处理并在报告里记警告
- 尚未接入：VRChat Toon Standard、MToon（v2.0.1）；URP/HDRP 工程（v3.0）

## 已知问题（v2.0.0 发布时仍未修，用前请知悉）

- **目标变体缺失时会退回代表 shader，但报告仍算成功**：例如没装 lilToon 的 `Hidden/lilToonCutout`，会退回 `lilToon` 基础版，只在备注里写一句。批量转换后请核对报告里的目标 shader 名，不要只看「成功 N 个」。
- **metallic / smoothness / occlusion 目前不写入，也不进丢弃清单**（静默丢失），需要的话按目标管线手动补。
- **lilToon 的「面板设置项数」报告写死 6，实际面板是 7 项**（只影响报告文字，不影响写入）。
- **GUI 交互未手点验收**：目标管线下拉、勾选、三步确认窗、Undo 回滚都只做了代码审查，请先在备份工程里试一遍。
- 只支持 Built-in 渲染管线；URP / HDRP 要等 v3.0。

## 更新记录

- **v2.0.0**：修 P0 缺陷——① 转回 Standard 时新写入的 `_ALPHATEST_ON` / `_NORMALMAP` / `_EMISSION` 被清理器自己删掉（改为按 `keywordSpace` 判断，当前 shader 用到的 keyword 一律保留）；② 「全部转 Cutout」策略对 Fade / Transparent 源无效（现在一律生效）；③ 列表里状态不可转的项能被勾上并带进确认窗（现在勾不上，转换入口也再过滤一次）；④ 报告写入数拆成「默认值 / 面板设置 / 合计」，不再互相覆盖
- **v2.0**：多管线。新增语义中间层 + 管线注册表，`Converter` 只做编排；接入 lilToon / Poiyomi 两条管线（源 + 目标）；新增目标管线下拉、透明处理策略；设置面板按目标管线切换；列表新增「源管线 / 模式 / 状态」列；转换报告新增源→目标、丢弃清单、备注；双面继承；菜单改名「材质管线转换器」
- **v1.1.2**：撤销 v1.1.1 的错误定位限制，恢复「不限模型类型」
- **v1.1.0**：设置面板（28 项）+ 配置导入导出 + EditorPrefs 记忆 + 三步确认窗
- **v1.0.0**：Standard → UTS2 DSF 批量转换（含 Cutout / Transparent / Specular setup）

## License

插件代码：GPL-3.0。UTS2 遵循 Unity-Chan License 2.0，lilToon 遵循 MIT，Poiyomi 遵循其官方授权，均由用户自行获取安装。