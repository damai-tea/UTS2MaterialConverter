// UTS2 材质转换器 · 插件内可调的参数 + 可导入导出的配置文件
// 只暴露「会随模型变化」的那部分（描边 / 阴影 / 高光 / 边缘光 / MatCap / 渲染 / 清理开关），
// 剩下几十项死参数仍由 UTS2Defaults 硬编码，不进配置文件，免得文件又长又没人看。
using System;
using UnityEngine;

namespace UTS2MaterialConverter
{
    /// <summary>
    /// 转换设置。整类可被 JsonUtility 序列化 → 导出成 .json → 换机器/换工程直接导入。
    /// 生效优先级：继承自源材质的项 &gt; 本设置 &gt; UTS2Defaults 内置默认值。
    /// </summary>
    [Serializable]
    public class ConverterSettings
    {
        /// <summary>配置格式版本。字段有增删时 +1，导入时可据此提示版本差异。</summary>
        public const int CurrentSchema = 2;

        /// <summary>配置文件版本。旧文件缺少该字段时按 1 处理。</summary>
        public int schemaVersion = CurrentSchema;

        /// <summary>配置名，导出时会写进文件，这里只是给自己看的标签。</summary>
        public string profileName = "默认";

        // ================= 目标管线 =================
        /// <summary>目标管线 id：uts2 / liltoon / poiyomi / standard。</summary>
        public string targetPipeline = "uts2";

        /// <summary>透明策略：0 = 按源自动，1 = 强制 Opaque，2 = 强制 Cutout。</summary>
        public int alphaPolicy = 0;

        // ================= lilToon（目标时生效） =================
        public bool  lilToonOutlineEnabled = true;
        /// <summary>_OutlineWidth，lilToon 量纲 0–1（默认 0.08），和 UTS2 的 0–100 不能混。</summary>
        public float lilToonOutlineWidth = 0.08f;
        public Color lilToonOutlineColor = new Color(0f, 0f, 0f, 1f);
        /// <summary>_ShadowColor，取 lilToon 出厂值当baseline。</summary>
        public Color lilToonShadowColor = new Color(0.82f, 0.76f, 0.85f, 1f);
        public float lilToonShadowBorder = 0.5f;
        public float lilToonShadowBlur = 0.1f;
        /// <summary>_Cull：0 = 双面，1 = FRONT，2 = BACK。</summary>
        public int   lilToonCull = 2;

        // ================= Poiyomi（目标时生效） =================
        public bool  poiyomiOutlineEnabled = true;
        /// <summary>_LineWidth（"Outline Size"），Poiyomi 默认 1。</summary>
        public float poiyomiOutlineWidth = 1f;
        public Color poiyomiOutlineColor = new Color(0f, 0f, 0f, 1f);
        public Color poiyomiShadowColor = new Color(1f, 1f, 1f, 1f);
        /// <summary>_Cull：0 = 双面，1 = FRONT，2 = BACK。</summary>
        public int   poiyomiCull = 2;

        // ================= 描边 =================
        /// <summary>关掉 = 描边宽度写 0（等于不画描边）。</summary>
        public bool  outlineEnabled = true;
        /// <summary>_Outline_Width，无范围限制。现有材质实测：0 / 5.23 / 8。</summary>
        public float outlineWidth = 8f;
        /// <summary>_Outline_Color，模板值是纯黑。</summary>
        public Color outlineColor = new Color(0f, 0f, 0f, 1f);
        /// <summary>_Is_BlendBaseColor：描边颜色是否与基础色混合。</summary>
        public bool  blendBaseColorToOutline = true;
        /// <summary>_Offset_Z：描边沿相机方向的偏移。现有材质实测：0 / 3 / 13.76。</summary>
        public float outlineOffsetZ = 13.76f;
        /// <summary>_OUTLINE：0 = NML（按法线外扩），1 = POS（按位置图）。</summary>
        public int   outlineMode = 0;

        // ================= 阴影 / 明暗 =================
        /// <summary>
        /// 0 = 把 MainTex 塞进 _1st_ShadeMap / _2nd_ShadeMap（与你现有 8 个材质做法一致）
        /// 1 = ShadeMap 留空，改开 _Use_BaseAs1st / _Use_1stAs2nd 让 shader 内部跟随
        /// </summary>
        public int   shadeMapMode = 0;
        /// <summary>_1st_ShadeColor。现有材质全是纯白（= 阴影区与亮部同色，平涂效果）。</summary>
        public Color firstShadeColor = new Color(1f, 1f, 1f, 1f);
        /// <summary>_2nd_ShadeColor。</summary>
        public Color secondShadeColor = new Color(1f, 1f, 1f, 1f);
        /// <summary>_BaseColor_Step：亮部/阴影的分界线。</summary>
        public float baseColorStep = 0.5f;
        /// <summary>_BaseShade_Feather：分界线的柔化。</summary>
        public float baseShadeFeather = 0.0001f;
        /// <summary>_ShadeColor_Step。</summary>
        public float shadeColorStep = 0f;
        /// <summary>_1st_ShadeColor_Step。</summary>
        public float firstShadeStep = 0.5f;
        /// <summary>_1st_ShadeColor_Feather。</summary>
        public float firstShadeFeather = 0.0001f;
        /// <summary>_2nd_ShadeColor_Step。</summary>
        public float secondShadeStep = 0f;
        /// <summary>_2nd_ShadeColor_Feather。</summary>
        public float secondShadeFeather = 0.0001f;
        /// <summary>_1st2nd_Shades_Feather。</summary>
        public float shades1st2ndFeather = 0.0001f;

        // ================= 高光 =================
        public bool  highColorEnabled = false;
        public Color highColor = new Color(0f, 0f, 0f, 1f);
        public float highColorPower = 0f;
        /// <summary>_Is_SpecularToHighColor：高光形状从圆形改成镜面反射。</summary>
        public bool  specularHighColor = false;

        // ================= 边缘光 =================
        public bool  rimLightEnabled = false;
        public Color rimLightColor = new Color(1f, 1f, 1f, 1f);
        public float rimLightPower = 0.1f;
        public float rimLightInsideMask = 0.0001f;

        // ================= MatCap =================
        public bool  matCapEnabled = false;
        public Color matCapColor = new Color(1f, 1f, 1f, 1f);
        public bool  blendAddToMatCap = true;

        // ================= 渲染 =================
        /// <summary>_CullMode：0 = OFF（双面），1 = FRONT，2 = BACK。</summary>
        public int   cullMode = 2;
        /// <summary>_Is_Filter_LightColor（场景灯高光过滤）。</summary>
        public bool  filterLightColor = false;
        /// <summary>_Unlit_Intensity。</summary>
        public float unlitIntensity = 1f;

        // ================= 继承与清理 =================
        /// <summary>源材质有法线贴图时是否继承（并开 _Is_NormalMapToBase）。</summary>
        public bool  inheritNormalMap = true;
        /// <summary>源材质勾了 Emission 时是否继承发光。</summary>
        public bool  inheritEmission = true;
        /// <summary>是否删掉 Standard 遗留的孤儿属性（_Metallic、_Glossiness 等）。</summary>
        public bool  cleanOrphanProperties = true;
        /// <summary>是否清掉残留 keyword（_EMISSION、_ALPHATEST_ON 等）。</summary>
        public bool  cleanResidualKeywords = true;

        // ================= 方法 =================

        /// <summary>把数值夹回 shader 声明的合法范围，并修正非法枚举。导入脏配置后必调。</summary>
        public void Clamp()
        {
            if (string.IsNullOrEmpty(profileName)) profileName = "未命名";

            if (string.IsNullOrEmpty(targetPipeline) || !IsKnownPipeline(targetPipeline))
                targetPipeline = "uts2";
            alphaPolicy = Mathf.Clamp(alphaPolicy, 0, 2);

            lilToonOutlineWidth = IsFinite(lilToonOutlineWidth) ? Mathf.Clamp(lilToonOutlineWidth, 0f, 1f) : 0.08f;
            lilToonShadowBorder = Mathf.Clamp01(lilToonShadowBorder);
            lilToonShadowBlur   = Mathf.Clamp01(lilToonShadowBlur);
            lilToonCull         = Mathf.Clamp(lilToonCull, 0, 2);
            lilToonOutlineColor = ClampColor01(lilToonOutlineColor);
            lilToonShadowColor  = ClampColor01(lilToonShadowColor);

            poiyomiOutlineWidth = IsFinite(poiyomiOutlineWidth) ? Mathf.Max(0f, poiyomiOutlineWidth) : 1f;
            poiyomiCull         = Mathf.Clamp(poiyomiCull, 0, 2);
            poiyomiOutlineColor = ClampColor01(poiyomiOutlineColor);
            poiyomiShadowColor  = ClampColor01(poiyomiShadowColor);

            outlineWidth   = ClampFinite(outlineWidth, 0f, 100f, 8f);
            // _Offset_Z 在 shader 中没有 Range 上限，且可能需要负值；只处理非法值，不做 0~100 截断。
            outlineOffsetZ = IsFinite(outlineOffsetZ) ? outlineOffsetZ : 13.76f;
            outlineMode    = Mathf.Clamp(outlineMode, 0, 1);
            shadeMapMode   = Mathf.Clamp(shadeMapMode, 0, 1);

            baseColorStep   = Mathf.Clamp01(baseColorStep);
            shadeColorStep  = Mathf.Clamp01(shadeColorStep);
            firstShadeStep  = Mathf.Clamp01(firstShadeStep);
            secondShadeStep = Mathf.Clamp01(secondShadeStep);

            // 三个 Feather 项在 shader 里都是 Range(0.0001, 1)
            baseShadeFeather    = ClampFeather(baseShadeFeather);
            firstShadeFeather   = ClampFeather(firstShadeFeather);
            secondShadeFeather  = ClampFeather(secondShadeFeather);
            shades1st2ndFeather = ClampFeather(shades1st2ndFeather);

            highColorPower     = Mathf.Clamp01(highColorPower);
            rimLightPower      = Mathf.Clamp01(rimLightPower);
            rimLightInsideMask = ClampFeather(rimLightInsideMask);

            cullMode       = Mathf.Clamp(cullMode, 0, 2);
            unlitIntensity = Mathf.Clamp(unlitIntensity, 0.001f, 4f);   // Range(0.001, 4)

            // LDR 颜色：四个通道都拉回 [0,1]（这些都不是 HDR 属性，越界值写进材质会失真）
            outlineColor    = ClampColor01(outlineColor);
            firstShadeColor = ClampColor01(firstShadeColor);
            secondShadeColor = ClampColor01(secondShadeColor);
            highColor       = ClampColor01(highColor);
            rimLightColor   = ClampColor01(rimLightColor);
            matCapColor     = ClampColor01(matCapColor);
        }

        static Color ClampColor01(Color c)
        {
            return new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), Mathf.Clamp01(c.a));
        }

        static bool IsKnownPipeline(string id)
        {
            return id == "uts2" || id == "liltoon" || id == "poiyomi" || id == "standard";
        }

        /// <summary>该管线实际会用到几项面板设置（只用于报告里的「设置覆盖 N 项」）。</summary>
        public int CountForPipeline(string pipelineId)
        {
            switch (pipelineId)
            {
                case "uts2":     return 28;   // 12 文档第三章的 28 项
                case "liltoon":  return 6;    // 描边 3 + 阴影 3
                case "poiyomi":  return 5;    // 描边 3 + 阴影色 + 剔除
                default:         return 0;    // Standard 没有可调项
            }
        }

        static float ClampFeather(float v)
        {
            return IsFinite(v) ? Mathf.Clamp(v, 0.0001f, 1f) : 0.0001f;
        }

        static float ClampFinite(float v, float min, float max, float fallback)
        {
            return IsFinite(v) ? Mathf.Clamp(v, min, max) : fallback;
        }

        static bool IsFinite(float v)
        {
            return !float.IsNaN(v) && !float.IsInfinity(v);
        }

        /// <summary>用另一份设置整体覆盖自己（深拷贝语义）。</summary>
        public void CopyFrom(ConverterSettings other)
        {
            if (other == null) return;
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(other), this);
        }

        /// <summary>恢复出厂默认（字段增删后自动同步，不用手写一长串赋值）。</summary>
        public void ResetToDefault()
        {
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new ConverterSettings()), this);
        }

        /// <summary>深拷贝一份（导出/对比用）。</summary>
        public ConverterSettings Clone()
        {
            return JsonUtility.FromJson<ConverterSettings>(JsonUtility.ToJson(this));
        }
    }
}