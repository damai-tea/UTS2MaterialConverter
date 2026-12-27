# Keyword 与变体架构

> 本章解决两个问题：转换后 keyword 要不要手动设置；遇到透明材质该切到哪个变体。
> 所有数据来自直接解包读取 shader 源码。

---

## 一、Keyword 结构

### 1.1 各 Pass 的 `#pragma multi_compile`

以 `Toon_DoubleShadeWithFeather.shader` 实测：

| Pass | keyword |
|---|---|
| Outline | `_IS_OUTLINE_CLIPPING_NO` + `_OUTLINE_NML` / `_OUTLINE_POS` |
| Forward | `_IS_CLIPPING_OFF` + `_IS_PASS_FWDBASE` + `_EMISSIVE_SIMPLE` / `_EMISSIVE_ANIMATION` |
| ForwardAdd | `_IS_CLIPPING_OFF` + `_IS_PASS_FWDDELTA` |
| ShadowCaster | `_IS_CLIPPING_OFF` |

### 1.2 哪些要手动管，哪些不用

| keyword | 来源 | 要不要手动设 |
|---|---|---|
| `_EMISSIVE_SIMPLE` / `_EMISSIVE_ANIMATION` | `[KeywordEnum(SIMPLE,ANIMATION)] _EMISSIVE` | **不用**，`SetFloat("_EMISSIVE", v)` 自动挂 |
| `_OUTLINE_NML` / `_OUTLINE_POS` | `[KeywordEnum(NML,POS)] _OUTLINE` | **不用**，`SetFloat("_OUTLINE", v)` 自动挂 |
| `_IS_CLIPPING_OFF` / `_IS_CLIPPING_MODE` / `_IS_CLIPPING_TRANSMODE` | 各变体硬编码（单一选项） | **不用**，变体自带 |
| `_IS_PASS_FWDBASE` / `_IS_PASS_FWDDELTA` | 各 Pass 硬编码 | **不用**，Pass 自带 |
| `_IS_OUTLINE_CLIPPING_NO` / `_YES` | 各变体硬编码 | **不用** |
| `_IS_ANGELRING_OFF` | AngelRing 变体硬编码 | **不用** |

**所以转换代码里关键字这块只负责挂载，不手动拼 keyword 字符串：**

```csharp
material.SetFloat("_EMISSIVE", 0);  // → 自动 _EMISSIVE_SIMPLE（固定 SIMPLE）
// _OUTLINE 由设置面板写入（0=NML / 1=POS），转换流程第⑨步不再硬写 0，避免覆盖面板选择
```

> 实现补充：代码除 `SetFloat` 外，还显式 `Enable/DisableKeyword` 挂接 `_EMISSIVE_SIMPLE` / `_EMISSIVE_ANIMATION`（Converter 第⑨步）与 `_OUTLINE_NML` / `_OUTLINE_POS`（SettingsApplier），兜底部分 Unity 版本 `SetFloat` 不同步材质 keyword 的情况。

### 1.3 但有一件事要做：清掉 Standard 的残留 keyword

Standard 材质上可能有 `_EMISSION`、`_ALPHATEST_ON`、`_ALPHABLEND_ON`、`_ALPHAPREMULTIPLY_ON`、`_METALLICGLOSSMAP`、`_NORMALMAP` 等 keyword。

换 shader 后这些关键词不会被自动清干净，虽然 UTS2 不认识它们（无害），但会让材质文件变脏、也可能干扰某些工具判断。

**清理策略（Q22，保守版）**：用 `SerializedObject` 操作数组——

- `m_InvalidKeywords`：**全清**（无效 keyword 没有任何用途；8 个成品里都有一条垃圾 `_`）
- `m_ValidKeywords`：**只删 Standard 残留名单（14 项）**，不按 shader 白名单反向删

原因：白名单来自 `shader.keywordSpace`，一旦 API 取不到（老版本 Unity 或异常），反向删除会误删 UTS2 自己要的 keyword——尤其 ⑨ 步刚写 `_EMISSIVE = 0` 挂上的 `_EMISSIVE_SIMPLE`。只删已知的 Standard 名单，最坏情况只是留下无害的多余 keyword，绝不会删错。

---

## 二、各变体的属性差异（精确实测）

以 `Toon_DoubleShadeWithFeather`（114 项）为基准：

| 变体 | 属性数 | 新增 | 缺失 |
|---|---|---|---|
| `Toon_ShadingGradeMap` | **115** | +3：`_ShadingGradeMap`、`_Tweak_ShadingGradeMapLevel`、`_BlurLevelSGM` | −2：`_Set_1st_ShadePosition`、`_Set_2nd_ShadePosition` |
| `Toon_DoubleShadeWithFeather_Mobile` | **112** | 0 | −2：`_StepOffset`、`_Is_Filter_HiCutPointLightColor` |
| `Toon_DoubleShadeWithFeather_Clipping` | **119** | +5：`_ClippingMask`、`_Clipping_Level`、`_Cutoff`、`_Inverse_Clipping`、`_IsBaseMapAlphaAsClippingMask` | 0 |
| `Toon_DoubleShadeWithFeather_TransClipping` | **120** | +6：上面 5 个 + `_Tweak_transparency` | 0 |
| `ToonColor_DoubleShadeWithFeather`（无描边） | **101** | 0 | −13：`_OUTLINE`、`_Outline_Width`、`_Outline_Color`、`_Outline_Sampler`、`_OutlineTex`、`_Farthest_Distance`、`_Nearest_Distance`、`_Offset_Z`、`_BakedNormal`、`_Is_BlendBaseColor`、`_Is_LightColor_Outline`、`_Is_OutlineTex`、`_Is_BakedNormal` |
| `Toon_ShadingGradeMap_AngelRing` | **122** | +10（SGM 的 3 个 + `_AngelRing`、`_AngelRing_Color`、`_AngelRing_Sampler`、`_AR_OffsetU`、`_AR_OffsetV`、`_ARSampler_AlphaOn`、`_Is_LightColor_AR`） | −2 |
| `Toon_OutlineObject`（辅助） | **21** | 0 | −93 |

### ⚠ 一个被二次实测推翻的「好消息」（2026-12-26）

`Toon_DoubleShadeWithFeather_Clipping` 新增的 `_Cutoff` 与 Standard 同名，但**这是死属性**：

- Clipping.shader 第 138 行声明：`[HideInInspector] _Cutoff ("Alpha cutoff", Range(0,1)) = 0.5`
- **全部 `.cginc` 中 `_Cutoff` 出现 0 次**——shader 代码从不读取它

所以「同名自动保留、不用手动搬」的旧结论**不成立**：值保留下来也不参与渲染。

真正的裁切阈值来自 `_Clipping_Level`（`UCTS_DoubleShadeWithFeather.cginc`）：

```hlsl
float Set_Clipping = saturate((alpha + _Clipping_Level));
clip(Set_Clipping - 0.5);     // 保留 alpha > 0.5 - _Clipping_Level 的像素
```

**复刻 Standard Cutout 的做法**（Q21）：转换时写

```csharp
_Clipping_Level = Clamp(0.5 - 源材质._Cutoff, 0, 1);
_IsBaseMapAlphaAsClippingMask = 1;   // alpha 来自 BaseMap 而不是 ClippingMask 贴图
```

同样地，`_BaseMap` 也是声明了但 cginc 引用 0 次的死属性（真正干活的是 `_MainTex`），内置字典不写它。

---

## 三、变体命名规律

实测 `Shader "..."` 名：

```
UnityChanToonShader/Toon_DoubleShadeWithFeather
UnityChanToonShader/Toon_ShadingGradeMap
UnityChanToonShader/Mobile/Toon_DoubleShadeWithFeather
UnityChanToonShader/NoOutline/ToonColor_ShadingGradeMap
UnityChanToonShader/Helper/Toon_OutlineObject
```

拆解规律：

```
UnityChanToonShader / [Mobile/] [NoOutline/] Toon[Color]_ {Workflow}
                     [_{AngelRing}] [_{Clipping|TransClipping|Transparent}]
                     [_{StencilMask|StencilOut}] [_Tess]
```

- `Mobile/` → 移动端轻量版
- `NoOutline/` + `ToonColor_` → 无描边版
- `Helper/` → 辅助 shader（OutlineObject），**不是普通变体**

**判断变体一定用 `Shader.name` 拆字符串，不要用文件路径**——用户可能把 shader 放在任意目录。

---

## 四、Standard 的 `_Mode` → 该转成哪个变体

Standard 有 4 种渲染模式，由 `_Mode` 控制：

| `_Mode` | Standard 模式 | 硬转 DSF 的后果 | 应转成 |
|---|---|---|---|
| 0 | Opaque | 正常 | `Toon_DoubleShadeWithFeather` |
| 1 | **Cutout** | 头发/裙摆的透明区变不透明方块 | **`..._Clipping`** |
| 2 | **Fade** | 透明失效 | `..._TransClipping` |
| 3 | **Transparent** | 透明失效、硬边 | `..._TransClipping` |

### 对应的判断代码

```csharp
// Standard 的渲染模式判定（Unity 官方做法）
bool isCutout = src.IsKeywordEnabled("_ALPHATEST_ON");
bool isTransparent = src.IsKeywordEnabled("_ALPHABLEND_ON")
                  || src.IsKeywordEnabled("_ALPHAPREMULTIPLY_ON");
```

或者直接读 `_Mode`：

```csharp
int mode = src.HasProperty("_Mode") ? (int)src.GetFloat("_Mode") : 0;
```

**`_Mode` 比 keyword 更可靠**——有些材质 `_Mode` 和 keyword 会不同步（手动改过），以 `_Mode` 为准更接近用户意图。

### 三种处理策略

| 策略 | 做法 | 代价 |
|---|---|---|
| A（推荐） | 按 `_Mode` 自动选变体 | 多写约 30 行，但能处理所有材质 |
| B（最简） | 只转 Opaque，非 Opaque 跳过并警告 | 简单，但一半材质转不了 |
| C（不建议） | 全转 DSF | 透明材质出明显错误 |

---

## 五、ShadeMap 跟随机制（关键）

源文件：`Assets/Toon/Shader/UCTS_DoubleShadeWithFeather.cginc`

```hlsl
uniform fixed _Use_BaseAs1st;
float4 _1st_ShadeMap_var = lerp(tex2D(_1st_ShadeMap, ...), _MainTex_var, _Use_BaseAs1st);

uniform fixed _Use_1stAs2nd;
float4 _2nd_ShadeMap_var = lerp(tex2D(_2nd_ShadeMap, ...), _1st_ShadeMap_var, _Use_1stAs2nd);
```

### 含义

- `_Use_BaseAs1st = 1` → 1st ShadeMap 的位置直接用 MainTex（lerp 到 MainTex）
- `_Use_1stAs2nd = 1` → 2nd ShadeMap 的位置直接用 1st ShadeMap

### 为什么这很重要

如果按原计划「ShadeMap 置空」：

```
_1st_ShadeMap 采样 = 白
_1st_ShadeColor = 白
1st 阴影色 = 白 × 白 = 白
→ 阴影区和受光区一样白 → 模型看起来没有阴影
```

如果设 `_Use_BaseAs1st = 1`：

```
_1st_ShadeMap_var = MainTex
1st 阴影色 = MainTex × 白 = MainTex 原色
→ 阴影区保留贴图本身颜色，只在受光时提亮
→ 这才是 UTS2 的正常卡通效果
```

### 结论

**不用置空 ShadeMap，也不用等 V2 写跟随逻辑。** 转换时有两条等效路线：

```csharp
// 路线 A（v1.1.0 默认）：塞贴图 —— 与你现有 8 个成品材质一致
SetTex(m, "_1st_ShadeMap", mainTex);
SetTex(m, "_2nd_ShadeMap", mainTex);
Set(m, "_Use_BaseAs1st", 0);
Set(m, "_Use_1stAs2nd",  0);

// 路线 B：开跟随开关 —— ShadeMap 槽留空，shader 内部 lerp 到 MainTex
Set(m, "_Use_BaseAs1st", 1);
Set(m, "_Use_1stAs2nd",  1);
```

两条路线在 **`_1st_ShadeColor` 相同时渲染等价**，差别只在资产结构（ShadeMap 槽里有没有贴图）与「换 MainTex 后是否自动跟随」。
你 8 个实物全部用路线 A，所以默认走 A，B 作为设置项保留（`shadeMapMode`）。

---

## 六、变体选择决策树

```
材质进来
  │
  ├─ shader 是 Standard (Specular setup)？ → 按 Standard 处理，_SpecColor 丢弃
  │
  ├─ _Mode == 1（Cutout）
  │     └─ 目标：Toon_DoubleShadeWithFeather_Clipping
  │
  ├─ _Mode == 2 或 3（Fade / Transparent）
  │     └─ 目标：Toon_DoubleShadeWithFeather_TransClipping
  │
  └─ _Mode == 0（Opaque）
        └─ 目标：Toon_DoubleShadeWithFeather
```

如果 V1 只做 Opaque，就把上面三个分支改成「只处理 Opaque，其余标记为『跳过·需手动处理』」。