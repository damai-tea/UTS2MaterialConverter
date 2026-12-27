# Standard → UTS2 属性映射

> 本章只讲「源材质的东西怎么搬到目标材质」。目标材质那 114 个属性的默认值见 `02_属性总表_114项.md`。

---

## 一、Standard 有哪些属性

Unity 内置 Standard shader 的属性（简体）：

| 分类 | 属性 |
|---|---|
| 贴图 | `_MainTex`、`_BumpMap`、`_MetallicGlossMap`、`_OcclusionMap`、`_EmissionMap`、`_DetailMask`、`_DetailAlbedoMap`、`_DetailNormalMap`、`_ParallaxMap` |
| 颜色 | `_Color`、`_EmissionColor`、`_SpecColor`（仅 Specular setup） |
| 数值 | `_BumpScale`、`_Metallic`、`_Glossiness`、`_Cutoff`、`_Parallax`、`_OcclusionStrength`、`_DetailNormalMapScale`、`_UVSec`、`_Mode`、`_SrcBlend`、`_DstBlend`、`_ZWrite` |

---

## 二、映射关系

| Standard 属性 | UTS2 属性 | 同名？ | V1 处理 |
|---|---|---|---|
| `_MainTex`（Albedo） | `_MainTex` | ✅ 同名 | **继承贴图** |
| `_Color`（主色） | `_BaseColor` | ❌ 不同名 | **手动映射** |
| `_BumpMap`（法线） | `_NormalMap` | ❌ 不同名 | 可选继承 + 开 `_Is_NormalMapToBase` |
| `_BumpScale` | `_BumpScale` | ✅ 同名 | 同名会保留，但显式写一次更保险 |
| `_EmissionMap` | `_Emissive_Tex` | ❌ 不同名 | 可选继承 |
| `_EmissionColor` | `_Emissive_Color` | ❌ 不同名 | 可选继承 + 设 `_EMISSIVE` |
| `_Mode` | — | ❌ | **决定目标变体**，见 `03_Keyword与变体架构.md` |
| `_Cutoff` | `_Cutoff` | ✅ 同名 | ⚠ **同名但无效**：UTS2 声明了它却从不使用（全部 cginc 引用 **0 次**）。值会自动保留但**不生效**。真正阈值 = `0.5 - _Clipping_Level`，须写 `_Clipping_Level = Clamp(0.5 - _Cutoff, 0, 1)`（仅 Cutout） |
| `_Metallic` / `_Glossiness` / `_MetallicGlossMap` | — | ❌ | 孤儿属性，转换后清理 |
| `_OcclusionMap` / `_OcclusionStrength` | — | ❌ | 孤儿，清理（UTS2 无 AO 贴图位） |
| `_DetailMask` / `_DetailAlbedoMap` / `_DetailNormalMap` | — | ❌ | 孤儿，清理 |
| `_ParallaxMap` / `_Parallax` | — | ❌ | 孤儿，清理 |
| `_SpecColor`（Specular setup） | — | ❌ | 丢弃 |
| `_SrcBlend` / `_DstBlend` / `_ZWrite` | — | ❌ | 由变体决定，清理 |
| `_UVSec` | — | ❌ | 孤儿，清理 |

---

## 三、`_Color` 同名陷阱：重新定性

### 原判断（旧文档）

> Standard 的 `_Color` 是主色；UTS2 也有一个 `_Color`，是隐藏属性（v2.0.5 加的，给 Clipping/TransClipping 的 SSAO 用），**不是** UTS2 显示用的基础色。
> 所以不能依赖同名属性自动保留，必须显式读写。

### 实测结果

UTS2 的 shader 里确实有 `[HideInInspector] _Color ("Color", Color) = (1,1,1,1)`，注释写着：

```hlsl
//v.2.0.5 : Clipping/TransClipping for SSAO Problems in PostProcessing Stack.
//If you want to go back the former SSAO results, comment out the below line.
[HideInInspector] _Color ("Color", Color) = (1,1,1,1)
```

但 **cginc 里有一行强制覆盖**：

```hlsl
uniform float4 _Color;
_Color = _BaseColor;      // 着色器内部把 _Color 覆盖为 _BaseColor
```

### 结论修正

**残留的 `_Color` 值对最终渲染没有任何影响**，因为 shader 在计算前就把它覆盖成了 `_BaseColor`。

所以：

- 「同名陷阱」的严重性从 **高** 降为 **零**
- 但**显式读 `_Color` 写 `_BaseColor` 的做法依然正确**，理由变成：「属性名跨 shader 含义不同，显式处理保证数据干净、便于后续维护」
- 不需要为 `_Color` 单独写「清成白色」的逻辑（写了也无害）

---

## 四、法线贴图：继承还不够，要开开关

UTS2 的 `_Is_NormalMapToBase` 默认是 `0`。

也就是说：**即使把 Standard 的 `_BumpMap` 搬到了 `_NormalMap`，法线也不会生效**，必须同时：

```csharp
if (src.HasProperty("_BumpMap") && src.GetTexture("_BumpMap") != null)
{
    m.SetTexture("_NormalMap", src.GetTexture("_BumpMap"));
    m.SetFloat("_BumpScale", src.GetFloat("_BumpScale"));  // 同名，通常已自动保留
    m.SetFloat("_Is_NormalMapToBase", 1);
}
```

`_BumpScale` 同名，换 shader 后值会自动保留，但显式写一次更保险。

---

## 五、发光：要判断 Standard 有没有真的开

Standard 的 `_EmissionColor` 默认是 `(0,0,0,1)`，但**只有勾选 Emission 时才有意义**（勾选会打开 `_EMISSION` keyword）。

所以继承发光不能只看颜色值：

```csharp
bool standardHasEmission = src.IsKeywordEnabled("_EMISSION")
                        && src.GetColor("_EmissionColor") != Color.black;

if (standardHasEmission)
{
    m.SetTexture("_Emissive_Tex", src.GetTexture("_EmissionMap"));
    m.SetColor("_Emissive_Color", src.GetColor("_EmissionColor"));
    m.SetFloat("_EMISSIVE", 0);   // SIMPLE 模式
}
```

如果 Standard 没开 Emission，即使 `_EmissionColor` 有值也不要继承——否则会转出莫名的发光。

---

## 六、颜色空间：一个容易忽略的坑

Unity 有 Linear 和 Gamma 两种颜色空间，`Material.GetColor` / `SetColor` 的行为与颜色空间相关：

- 材质里存的 Color 值在 Linear 空间下会被转换
- 从 Standard 读到 UTS2，如果两边对颜色的处理一致，直接搬没问题
- **但如果源材质是在 Gamma 空间下创建的，搬到 Linear 项目里，颜色会偏亮/偏暗**

V1 可以不管（同一个项目内颜色空间一致），但如果以后做「跨项目材质迁移」，这是必须处理的。

**V1 建议**：直接 `GetColor` → `SetColor`，不做颜色空间转换，并在 README 里注明「仅限同项目内转换」。

---

## 七、完整继承逻辑（可直接照抄）

```csharp
// 在换 shader 之前读全部继承值
var texMain    = src.GetTexture("_MainTex");
var colBase    = src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white;
var texNormal  = src.HasProperty("_BumpMap") ? src.GetTexture("_BumpMap") : null;
var bumpScale  = src.HasProperty("_BumpScale") ? src.GetFloat("_BumpScale") : 1f;
var hasEmission = src.IsKeywordEnabled("_EMISSION")
               && src.GetColor("_EmissionColor") != Color.black;
var texEmis    = hasEmission ? src.GetTexture("_EmissionMap") : null;
var colEmis    = hasEmission ? src.GetColor("_EmissionColor") : Color.black;
int mode       = src.HasProperty("_Mode") ? Mathf.RoundToInt(src.GetFloat("_Mode")) : 0;
var srcCutoff  = src.HasProperty("_Cutoff") ? src.GetFloat("_Cutoff") : 0.5f;   // 仅 mode==1 用

// 换 shader
src.shader = targetShader;

// 写内置默认值（UTS2Defaults，实际 107 项；其中 28 项可调项只作兜底，后被设置覆盖）
UTS2Defaults.Apply(src);

// 覆盖继承项（最后写，优先级最高）
src.SetTexture("_MainTex", texMain);
src.SetColor("_BaseColor", colBase);

if (texNormal != null)
{
    src.SetTexture("_NormalMap", texNormal);
    src.SetFloat("_BumpScale", bumpScale);
    src.SetFloat("_Is_NormalMapToBase", 1);
}

if (hasEmission)
{
    src.SetTexture("_Emissive_Tex", texEmis);
    src.SetColor("_Emissive_Color", colEmis);
    src.SetFloat("_EMISSIVE", 0f);   // SIMPLE 模式（[KeywordEnum] 自动挂 keyword）
}

// 透明语义复刻（UTS2 的 _Cutoff 是死属性，cginc 引用 0 次；真正阈值 = 0.5 - _Clipping_Level）
if (mode == 1)   // Cutout → Clipping：复刻源材质的裁切阈值
{
    src.SetFloat("_Clipping_Level", Mathf.Clamp(0.5f - srcCutoff, 0f, 1f));
    src.SetFloat("_IsBaseMapAlphaAsClippingMask", 1f);
}
else if (mode == 2 || mode == 3)   // Fade/Transparent → TransClipping：关裁剪，保留平滑 alpha
{
    src.SetFloat("_Clipping_Level", 0.5f);   // clip 阈值被推到 ≤0，等效关闭
    src.SetFloat("_IsBaseMapAlphaAsClippingMask", 1f);
}

// ShadeMap 两种做法二选一（见 03 文档第五节、12 文档 3.7）
// 默认：塞贴图（与现有 8 个成品材质一致）
src.SetTexture("_1st_ShadeMap", texMain);
src.SetTexture("_2nd_ShadeMap", texMain);
src.SetFloat("_Use_BaseAs1st", 0f);
src.SetFloat("_Use_1stAs2nd",  0f);

// 可选：开跟随开关（shadeMapMode = 1），ShadeMap 槽留空
// src.SetFloat("_Use_BaseAs1st", 1f);
// src.SetFloat("_Use_1stAs2nd",  1f);
```