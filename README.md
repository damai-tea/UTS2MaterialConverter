# 材质管线转换器（Material Pipeline Converter）

Unity 编辑器插件：把 **Standard / UTS2 / lilToon / Poiyomi** 四条 VRChat 圈常见卡通材质管线批量互转。

> 只要模型上有这些材质球就能用，**与模型类型无关**——人物、福瑞、道具、场景都行。
> 源管线自动识别，目标管线在面板下拉里选。

## 能做什么

| 源 → 目标 | Standard | UTS2 | lilToon | Poiyomi |
|---|---|---|---|---|
| Standard | — | ✅ | ✅ | ✅ |
| UTS2 | ✅ | — | ✅ | ✅ |
| lilToon | ✅ | ✅ | — | ✅ |
| Poiyomi | ✅ | ✅ | ✅ | — |

- 继承贴图 + Tiling/Offset、主色、法线、发光、（同档）透明模式、双面
- 按透明档位自动选目标变体（UTS2 的 `_Clipping` / `_TransClipping`，lilToon 的 6 个 `Hidden/…` 变体，Poiyomi 的 `_Mode` 真值映射）
- 目标管线的可调项在面板里直接调（UTS2 28 项 / lilToon 7 项 / Poiyomi 5 项），可导出 / 导入 json 配置
- 原地修改，支持一次 Ctrl+Z 整体回滚；转换前有三步确认防呆
- 报告逐项列出「搬走了什么、哪些搬不走」

**这是「换管线的起点」，不是无损翻译器**——转完建议按目标管线的手感再过一轮。

## 环境

| 项 | 值 |
|---|---|
| Unity | 2022.3 及以上，**Built-in 渲染管线**（URP/HDRP 计划 v3.0） |
| 第三方 shader | 本仓库**不含**，需自行安装：UTS2 v2.0.9（Unity-Chan License 2.0）、lilToon 2.x（MIT）、Poiyomi 10.x（官方授权） |
| VRChat SDK | 不需要 |

## 下载

- **[v2.0.0 发布页](https://github.com/damai-tea/UTS2MaterialConverter/releases/tag/v2.0.0)**
  - `UTS2MaterialConverter_v2.0.0.zip` —— 只要插件，解压后把 `UTS2MaterialConverter/` 放进 `Assets/Editor/`
  - `UTS2_v2.0.0_full.zip` —— 插件 + 14 篇开发资料 + 安装说明
  - `UTS2MaterialConverter_v2.0.0_pure.zip` —— 纯净版发布包：使用说明书（docx + md）+ 源码 + 许可

## 安装

1. 装好你要用的第三方 shader（只转 Standard 的话可以不装）
2. 把 `UTS2MaterialConverter/` 整个放进工程：`Assets/Editor/UTS2MaterialConverter/`
   - 从 v1.x 升级必须**整目录替换**（v2.0 合并删除了 5 个旧文件，残留会同名类型冲突）
3. 菜单 `Tools > 材质管线转换器`

也可以直接下 `dist/UTS2MaterialConverter_v2.0.0.zip`（解压后放进 `Assets/Editor/`）。

## 仓库结构

| 路径 | 内容 |
|---|---|
| `UTS2MaterialConverter/` | 插件源码 15 个 `.cs` + README（用法/支持矩阵/已知问题）+ CHANGELOG + LICENSE |
| `docs/` | 14 篇开发资料：需求定稿、114 项属性总表、Keyword 与变体架构、Standard→UTS2 映射、转换流程与代码骨架、核心纠错、坑清单、测试清单、待决问题、发布注意事项、Base 材质实测对照、设置面板、多管线适配架构 |
| `说明书/` | 使用说明书：`材质管线转换器使用说明书（独立插件版）.docx`（18 章 + 11 表）、`使用说明（独立插件版）.md`（同内容 Markdown 版） |
| `dist/` | 发布包：`UTS2MaterialConverter_v2.0.0.zip`（只含插件）、`UTS2材质转换器_v2.0.0_完整包.zip`（插件 + docs + 安装说明）、`UTS2MaterialConverter_v2.0.0_纯净版.zip`（说明书 + 源码 + 许可） |

## 直接下载

- `dist/UTS2MaterialConverter_v2.0.0.zip` —— 只要插件，解压后把 `UTS2MaterialConverter/` 放进 `Assets/Editor/`
- `dist/UTS2材质转换器_v2.0.0_完整包.zip` —— 插件 + 14 篇开发资料 + 安装说明
- `dist/UTS2MaterialConverter_v2.0.0_纯净版.zip` —— 说明书（docx + md）+ 源码 + 许可，按发布包格式组织
- `dist/UTS2MaterialConverter_v2.0.0.unitypackage` —— 只要导入包，双击后点 Import
- `说明书/材质管线转换器使用说明书（独立插件版）.docx` —— 完整说明书，先看这个

## 当前状态（v2.0.0）

- Unity 2022.3.22f1 批处理编译零错误，5 条转换路径跑通
- 本版修掉 3 个 P0 缺陷：转回 Standard 时 keyword 被清理器误删、「全部转 Cutout」对半透源无效、不可转项能被勾进确认窗
- **GUI 交互（下拉 / 勾选 / 三步确认窗 / Undo）仍需在真实工程里手点验收**
- 已知问题（目标变体静默回退、metallic/smoothness/occlusion 静默丢失等）见 [插件 README](UTS2MaterialConverter/README.md) 的「已知问题」

## 授权

- 插件代码：**GPL-3.0**，见 [LICENSE](LICENSE)
- UTS2 / lilToon / Poiyomi 的 shader 版权与授权归各自作者，本仓库不包含、不分发其源码，运行时只按 shader 名引用