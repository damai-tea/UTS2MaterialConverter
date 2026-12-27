# Base.mat 实测对照表

> 来源：用户提供的 `Base.txt`（Base.mat 的 YAML 文本，`_素材/Base.txt`），逐行解析。
> 用途：这是内置默认值字典的**真值来源**，代码里 `UTS2Defaults.cs` 的每个数字都对着这份走。

---

## 一、先看结论：Base.mat 是怎么来的

从残留属性可以确认：**Base.mat 本身就是一份从 Standard 转换出来的材质**。

| 残留项 | 说明 |
|---|---|
| `_Metallic`、`_Glossiness`、`_MetallicGlossMap` | Standard 专属 |
| `_Mode: 0`、`_SrcBlend: 1`、`_DstBlend: 0`、`_ZWrite: 1` | Standard 渲染模式字段 |
| `_BumpMap`、`_DetailAlbedoMap`、`_DetailMask`、`_DetailNormalMap`、`_OcclusionMap`、`_ParallaxMap`、`_EmissionMap`、`_EmissionColor`、`_Parallax`、`_OcclusionStrength`、`_UVSec`、`_GlossMapScale`、`_GlossyReflections`、`_SmoothnessTextureChannel`、`_SpecularHighlights`、`_DetailNormalMapScale` | Standard 孤儿属性 |
| `m_Ints: []` | 三个 Int 属性（`_CullMode` / `_simpleUI` / `_utsTechnique`）被写进了 `m_Floats` |

**意义**：

1. 转换路径（Standard → 换 shader → 写默认值 → 清孤儿）被真实成品验证过一遍，方向没错。
2. 转换后孤儿清理是**必要**的，否则每个转出来的材质都会带着这一堆 Standard 垃圾。
3. `_CullMode` 等三项必须用 `SetFloat` 写，才会落进 `m_Floats` 与模板形态一致（代码按此处理）。

---

## 二、与 `02_属性总表` 的差异（重要）

`00 总览` 当时结论是「模板与出厂只有 4 项不同」。实测 Base.mat 后修正为：

| 属性 | 出厂默认 | 02 文档记录 | **Base.mat 实测** | 结论 |
|---|---|---|---|---|
| `_Outline_Width` | 0 | 8 | **8** | ✅ 一致 |
| `_Is_BlendBaseColor` | 0 | 1 | **1** | ✅ 一致 |
| `_Outline_Color` | (0.5,0.5,0.5,1) | (0,0,0,1) | **(0,0,0,1)** | ✅ 一致 |
| `_utsVersion` | 2.08 | 2.09 | **2.09** | ⚠ 特殊：shader 声明的 2.08 是死值（见 Q5 修订，2026-12-26），代码**写死 2.09** |
| `_Offset_Z` | 0 | 未记录 | **13.76** | ⚠ **漏了一项，已录入内置字典** |

**`_Offset_Z = 13.76` 是第二处真实偏差**（描边沿相机 Z 方向偏移）。02 表里记的是出厂 0，模板里是 13.76，属于「模板自定义值」，必须写进去。

---

## 三、ShadeMap 的实现方式（两种等效路线）

Base.mat 的做法：

```
_1st_ShadeMap → guid da09458…（与 _MainTex 同一个贴图）
_2nd_ShadeMap → guid da09458…（同一个）
_Use_BaseAs1st: 0
_Use_1stAs2nd:  0
```

即「**手动把 MainTex 指给两个 ShadeMap 槽位**」（路线 A，8 个样本 8/8 都用这个）。

另一种做法：

```
_Use_BaseAs1st: 1
_Use_1stAs2nd:  1
（_1st_ShadeMap / _2nd_ShadeMap 保持出厂白）
```

即「**开跟随开关，让 shader 内部 lerp 到 MainTex**」（路线 B）。

| 对比 | 塞贴图（路线 A） | 开开关（路线 B） |
|---|---|---|
| 渲染结果 | 阴影区 = MainTex × `_1st_ShadeColor` | **仅当 `_1st_ShadeColor` 相同时**一致 |
| 资产依赖 | 每个材质多引一张贴图 | 无额外引用 |
| 批量转换 | 要逐材质写 texture 引用 | 两个 float 搞定 |
| 换 MainTex 后 | ShadeMap 不会跟着变（除非一起改） | 自动跟随 |
| 在 UTS2 面板里看 | ShadeMap 槽里**有**贴图 | ShadeMap 槽是**空的** |

**v1.1.0 决策：默认走路线 A**，理由是你 8 个成品材质 8/8 都是 A。
路线 B 保留为设置项 `shadeMapMode = 1`，优势是「换 MainTex 自动跟随」，而且不占贴图引用。

> 原先这段写的是「两法渲染完全相同」——**不严谨**。渲染等价的前提是 `_1st_ShadeColor` 相同；
> Base.mat 是纯白，所以两者出图一样；如果 `_1st_ShadeColor` 是 0.8 灰，走 A/B 都一样暗，差别只在资产结构。

---

## 四、Base.mat 逐项真值（代码对照用）

### Floats 里属于 UTS2 的项

```
_1st2nd_Shades_Feather 0.0001    _1st_ShadeColor_Feather 0.0001   _1st_ShadeColor_Step 0.5
_2nd_ShadeColor_Feather 0.0001   _2nd_ShadeColor_Step 0           _Add_Antipodean_RimLight 0
_Ap_RimLight_FeatherOff 0        _Ap_RimLight_Power 0.1           _BaseColor_Step 0.5
_BaseShade_Feather 0.0001        _Base_Speed 0                    _BlurLevelMatcap 0
_BumpScale 1                     _BumpScaleMatcap 1               _CameraRolling_Stabilizer 0
_ColorShift_Speed 0              _CullMode 2                      _EMISSIVE 0
_Farthest_Distance 100           _GI_Intensity 0                  _HighColor_Power 0
_Inverse_MatcapMask 0            _Inverse_Z_Axis_BLD 1            _Is_BLD 0
_Is_BakedNormal 0                _Is_BlendAddToHiColor 0          _Is_BlendAddToMatCap 1
_Is_BlendBaseColor 1             _Is_ColorShift 0                 _Is_Filter_HiCutPointLightColor 1
_Is_Filter_LightColor 0          _Is_LightColor_1st_Shade 1       _Is_LightColor_2nd_Shade 1
_Is_LightColor_Ap_RimLight 1     _Is_LightColor_Base 1            _Is_LightColor_HighColor 1
_Is_LightColor_MatCap 1          _Is_LightColor_Outline 1         _Is_LightColor_RimLight 1
_Is_NormalMapForMatCap 0         _Is_NormalMapToBase 0            _Is_NormalMapToHighColor 0
_Is_NormalMapToRimLight 0        _Is_Ortho 0                      _Is_OutlineTex 0
_Is_PingPong_Base 0              _Is_SpecularToHighColor 0        _Is_UseTweakHighColorOnShadow 0
_Is_UseTweakMatCapOnShadow 0     _Is_ViewCoord_Scroll 0           _Is_ViewShift 0
_LightDirection_MaskOn 0         _MatCap 0                        _Nearest_Distance 0.5
_OUTLINE 0                       _Offset_X_Axis_BLD -0.05         _Offset_Y_Axis_BLD 0.09
_Offset_Z 13.76                  _Outline_Width 8                 _RimLight 0
_RimLight_FeatherOff 0           _RimLight_InsideMask 0.0001      _RimLight_Power 0.1
_Rotate_EmissiveUV 0             _Rotate_MatCapUV 0               _Rotate_NormalMapForMatCapUV 0
_Scroll_EmissiveU 0              _Scroll_EmissiveV 0              _Set_SystemShadowsToBase 1
_ShadeColor_Step 0               _StepOffset 0                    _TweakHighColorOnShadow 0
_TweakMatCapOnShadow 0           _Tweak_HighColorMaskLevel 0      _Tweak_LightDirection_MaskLevel 0
_Tweak_MatCapUV 0                _Tweak_MatcapMaskLevel 0         _Tweak_RimLightMaskLevel 0
_Tweak_SystemShadowsLevel 0      _Unlit_Intensity 1               _Use_1stAs2nd 0
_Use_BaseAs1st 0                 _simpleUI 0                      _utsTechnique 0
_utsVersion 2.09
```

### Colors

```
_1st_ShadeColor (1,1,1,1)     _2nd_ShadeColor (1,1,1,1)    _Ap_RimLightColor (1,1,1,1)
_BaseColor (1,1,1,1)          _Color (1,1,1,1)             _ColorShift (0,0,0,1)
_Emissive_Color (0,0,0,1)     _HighColor (0,0,0,1)         _MatCapColor (1,1,1,1)
_Outline_Color (0,0,0,1)      _RimLightColor (1,1,1,1)     _ViewShift (0,0,0,1)
```

### Textures（17 项全在，仅两个 ShadeMap 有贴图）

```
_MainTex / _1st_ShadeMap / _2nd_ShadeMap   → guid da09458bebfa7ef458e09b37fe8c4d6a
其余 14 项                                  → 空
```

### Keywords

```
m_ValidKeywords:   _EMISSIVE_SIMPLE, _OUTLINE_NML     ← 印证 _EMISSIVE=0 / _OUTLINE=0 的自动挂载
m_InvalidKeywords: _                                  ← 脏数据，清理逻辑应顺手删掉
```

---

## 五、8 个真实成品材质对照（2026-12-26 新增）

> 来源：`D:\unity\furry\Assets\材质\` 下 8 个 `.mat`（一套二次元角色的成品材质，含 Base / 爪子 / Fur / Eyes 等）。
> 全部指向 `Assets/Toon/Shader/Toon_DoubleShadeWithFeather.shader`（guid `9baf30ce…`），`_utsVersion 2.09`，
> 即 **8 个都已经是转好的 DSF 成品** —— 这批数据是「插件该产出什么」的参考答案。它们是按角色曲面调的，换成硬边小件（象棋、道具）或写实模型时，描边与明暗参数需要另行调整，不能直接照搬。

### 5.1 逐项差异

| 材质 | 主贴图 | `_Outline_Width` | `_Offset_Z` |
|---|---|---|---|
| Base | `0e6145…png` | 8 | 13.76 |
| 材质.001 | `未命名.png` | 8 | 3 |
| 爪子 | `0e6145…png` | 8 | 3 |
| Black | `0e6145…png` | 0 | 0 |
| Eyes | `Eye.png` | 0 | 3 |
| Fur | `646765…png` | 5.23 | 0 |
| Light-White | `0e6145…png` | 0 | 0 |
| White | `0e6145…png` | 0 | 0 |

### 5.2 核心结论：**97 个 UTS2 数值项里只有 2 个在变**

> 数字来源：2026-12-26 脚本实测 8 个 .mat。每个成品材质的 `m_Floats` 共 100 项 = **85 个 UTS2 数值 + 15 个孤儿**；`m_Colors` 共 13 项 = **12 个 UTS2 颜色 + 1 个孤儿（`_EmissionColor`）**。

- 只有 `_Outline_Width`、`_Offset_Z` 在不同材质间不同
- 其余 **95 个 float 与全部 12 个颜色完全一致**
- 说明真实工作流是「一套底子 + 两个旋钮」，所以这两个值必须能逐材质调，不能一刀切

> 注意 `Eyes` / `White` / `Light-White` / `Black` 的描边宽是 **0**。如果插件硬写 8，
> 这几个小件会凭空多出一圈粗黑描边 —— 这是最容易出错的地方。

### 5.3 ShadeMap：8/8 都用「塞贴图」

| 项 | 8 个样本的实际值 |
|---|---|
| `_MainTex` / `_1st_ShadeMap` / `_2nd_ShadeMap` | **同一个贴图 guid** |
| `_Use_BaseAs1st` / `_Use_1stAs2nd` | **0 / 0** |
| `_1st_ShadeColor` / `_2nd_ShadeColor` | **(1,1,1,1) 纯白 / (1,1,1,1)** |

推演：阴影色 = 白 × 贴图 = 亮部颜色 → **平涂，看不到卡通明暗分界**。
这不是 bug，是靠贴图画明暗的美术取向。想加阴影就把 `_1st_ShadeColor` 调 0.8 灰。

### 5.4 其他一致性

| 项 | 8 个样本 | 说明 |
|---|---|---|
| `_BaseColor` | 全白 `(1,1,1,1)` | 颜色全在贴图里 |
| `_Outline_Color` | 全黑 `(0,0,0,1)` | 与内置默认一致 ✅ |
| `_Is_BlendBaseColor` | 全 1 | 与内置默认一致 ✅ |
| `_CullMode` | 全 2（BACK），存在 `m_Floats` | 印证「用 SetFloat 写」的判断 ✅ |
| `m_ValidKeywords` | `_EMISSIVE_SIMPLE` + `_OUTLINE_NML` | 印证「`_EMISSIVE`/`_OUTLINE` 设 0 自动挂 keyword」✅ |
| `m_InvalidKeywords` | 都有一条 `_` | 垃圾项，清理逻辑需能删 |
| 孤儿属性 | 15 个 float + 8 个贴图槽 + `_EmissionColor` | 这 8 个没清过，插件转出来会更干净 |

孤儿清单（供清理逻辑对照）：

```
Float : _Cutoff _DetailNormalMapScale _DstBlend _Glossiness _GlossMapScale _GlossyReflections
        _Metallic _Mode _OcclusionStrength _Parallax _SmoothnessTextureChannel
        _SpecularHighlights _SrcBlend _UVSec _ZWrite
Tex   : _BumpMap _DetailAlbedoMap _DetailMask _DetailNormalMap _EmissionMap
        _MetallicGlossMap _OcclusionMap _ParallaxMap
Color : _EmissionColor
```

---

## 六、代码对应改动（待实现）

| 改动 | 位置 |
|---|---|
| `_Offset_Z` 由 0 改为 **13.76** | `UTS2Defaults.ApplyFloats` |
| `_CullMode` / `_simpleUI` / `_utsTechnique` 改用 `SetFloat` 写 | `UTS2Defaults.ApplyInts` |
| `_utsVersion` **写死 2.09**（原「读实际值」策略作废：换 shader 后 `GetFloat` 读到的是 shader 声明值 2.08，永远不是用户安装版本，见 Q5 修订） | `UTS2Defaults.Apply` |
| `_BaseMap` **不写**（实测 `[HideInInspector]` 内部属性，全部 cginc 引用 0 次；`_MainTex` 被引用 8 次，真正干活的是它。写了等于白写） | `UTS2Defaults.ApplyTextures` 删该行 |
| `_1st_ShadeColor` 默认改 **纯白**，由设置面板 `firstShadeColor` 控制；删除 `DarkenFirstShadeColor` 常量 | `UTS2Defaults` + `Core/SettingsApplier.cs` |
| ShadeMap 默认改「塞贴图」（与 8 个样本一致），开开关保留为选项 | `Core/Converter.cs` ⑧ |
| Cutout 阈值复刻：`_Clipping_Level = Clamp(0.5 - _Cutoff, 0, 1)`（UTS2 的 `_Cutoff` 是死属性，cginc 引用 0 次，同名保留不生效） | `Core/Converter.cs` ⑧.5 |
| Fade/Transparent 平滑透明复刻：`_Clipping_Level = 0.5` 关闭 clip（见坑 10） | `Core/Converter.cs` ⑧.5 |
| 「模板材质」槽位改为「一键填充设置」（`TemplateLoader.FillFrom`） | `Core/TemplateLoader.cs` + `UI/ConverterWindow.cs` |
| `_Outline_Width` / `_Offset_Z` 进入设置面板，可逐套配置调整 | `Model/ConverterSettings.cs` + `Core/SettingsApplier.cs` |