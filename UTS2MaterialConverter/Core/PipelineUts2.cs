// UTS2（UnityChanToonShader2）适配器：读 + 写
// 写逻辑从 v1.1.2 的 Converter.cs 原样搬过来（换 shader 之后的 ⑥–⑨ 步），保证老路径行为不变。
using UnityEngine;

namespace UTS2MaterialConverter
{
    public class Uts2Pipeline : PipelineBase
    {
        public const string BaseTarget          = "UnityChanToonShader/Toon_DoubleShadeWithFeather";
        public const string ClippingTarget      = "UnityChanToonShader/Toon_DoubleShadeWithFeather_Clipping";
        public const string TransClippingTarget = "UnityChanToonShader/Toon_DoubleShadeWithFeather_TransClipping";

        public override string Id => "uts2";
        public override string DisplayName => "UTS2";
        public override string ProbeShaderName => BaseTarget;

        public override bool Matches(string shaderName)
        {
            return !string.IsNullOrEmpty(shaderName)
                && shaderName.StartsWith("UnityChanToonShader/", System.StringComparison.Ordinal);
        }

        public override bool IsTargetShader(string shaderName)
        {
            return shaderName == BaseTarget
                || shaderName == ClippingTarget
                || shaderName == TransClippingTarget;
        }

        public override string ResolveTargetName(CanonicalMaterial c, ConverterSettings s)
        {
            switch (c.alpha)
            {
                case PipelineAlphaMode.Cutout: return ClippingTarget;
                case PipelineAlphaMode.Fade:
                case PipelineAlphaMode.Transparent: return TransClippingTarget;
                default: return BaseTarget;
            }
        }

        // ---------------- 读 ----------------

        public override void Read(Material m, CanonicalMaterial c)
        {
            c.mainTex      = Mat.GetTex(m, "_MainTex");
            c.mainScale    = Mat.GetScale(m, "_MainTex");
            c.mainOffset   = Mat.GetOffset(m, "_MainTex");
            c.baseColor    = Mat.GetColor(m, "_BaseColor", Color.white);
            c.normalTex    = Mat.GetTex(m, "_NormalMap");
            c.normalScale  = Mat.GetFloat(m, "_BumpScale", 1f);

            var emis = Mat.GetColor(m, "_Emissive_Color", Color.black);
            c.emissionTex = Mat.GetTex(m, "_Emissive_Tex");
            c.emissionColor = emis;
            c.emissionOn = Mat.NotBlack(emis) || (c.emissionTex != null && Mat.GetFloat(m, "_EMISSIVE", 0f) < 0.5f && Mat.KeywordOn(m, "_EMISSIVE_SIMPLE"));

            // 透明：UTS2 靠变体表达；clip 阈值 = 0.5 - _Clipping_Level
            string sn = m.shader != null ? m.shader.name : "";
            if (sn == ClippingTarget)
            {
                c.alpha = PipelineAlphaMode.Cutout;
                c.cutoff = Mathf.Clamp01(0.5f - Mat.GetFloat(m, "_Clipping_Level", 0f));
            }
            else if (sn == TransClippingTarget)
            {
                c.alpha = PipelineAlphaMode.Fade;
                c.cutoff = 0.5f;
            }
            else
            {
                c.alpha = PipelineAlphaMode.Opaque;
            }

            c.outlineOn    = Mat.GetFloat(m, "_Outline_Width", 0f) > 0.001f;
            c.outlineWidth = Mat.GetFloat(m, "_Outline_Width", 0f);
            c.outlineColor = Mat.GetColor(m, "_Outline_Color", Color.black);

            c.shadeColor  = Mat.GetColor(m, "_1st_ShadeColor", Color.white);
            c.shadeBorder = Mat.GetFloat(m, "_BaseColor_Step", 0.5f);

            c.matcapOn    = Mat.GetFloat(m, "_MatCap", 0f) > 0.5f;
            c.matcapTex   = Mat.GetTex(m, "_MatCap_Sampler");
            c.matcapColor = Mat.GetColor(m, "_MatCapColor", Color.white);

            c.rimOn    = Mat.GetFloat(m, "_RimLight", 0f) > 0.5f;
            c.rimColor = Mat.GetColor(m, "_RimLightColor", Color.white);

            c.doubleSided = Mathf.RoundToInt(Mat.GetFloat(m, "_CullMode", 2f)) == 0;
        }

        // ---------------- 写 ----------------

        public override int Write(Material m, CanonicalMaterial c, ConverterSettings s, ConversionReport report)
        {
            int n = 0;

            // ① 内置默认值（不可调的几十项）
            int defaults = UTS2Defaults.Apply(m);
            report.defaultsWritten = defaults;
            n += defaults;

            // ② 面板设置（覆盖同名项）
            int applied = SettingsApplier.Apply(m, s);
            report.settingsApplied = applied;
            n += applied;

            // ②.5 双面：源是双面（如头发片）时压过面板的剔除设置，否则转完头发会缺一半
            if (c.doubleSided)
            {
                n += Mat.SetFloat(m, "_CullMode", 0f) ? 1 : 0;
                c.Note("源材质是双面，已把 CullMode 改成 OFF");
            }

            // ③ 继承项最后写，压过前两层
            n += Mat.SetTexST(m, "_MainTex", c.mainTex, c.mainScale, c.mainOffset) ? 1 : 0;
            n += Mat.SetColor(m, "_BaseColor", c.baseColor) ? 1 : 0;
            report.inheritedMainTex = c.mainTex;
            report.inheritedBaseColor = c.baseColor;

            if (s.inheritNormalMap && c.normalTex != null)
            {
                n += Mat.SetTex(m, "_NormalMap", c.normalTex) ? 1 : 0;
                n += Mat.SetFloat(m, "_BumpScale", c.normalScale) ? 1 : 0;
                n += Mat.SetFloat(m, "_Is_NormalMapToBase", 1f) ? 1 : 0;
                report.normalInherited = true;
            }
            else if (c.normalTex == null && s.inheritNormalMap)
            {
                n += Mat.SetFloat(m, "_Is_NormalMapToBase", 0f) ? 1 : 0;
            }

            if (s.inheritEmission && c.emissionOn)
            {
                if (c.emissionTex != null) n += Mat.SetTex(m, "_Emissive_Tex", c.emissionTex) ? 1 : 0;
                n += Mat.SetColor(m, "_Emissive_Color", c.emissionColor) ? 1 : 0;
                report.emissionInherited = true;
            }
            else if (c.emissionOn && !s.inheritEmission)
            {
                c.Drop("发光", "设置里关掉了「继承发光」");
            }

            // ④ ShadeMap：两种做法二选一
            if (s.shadeMapMode == 1)
            {
                n += Mat.SetTex(m, "_1st_ShadeMap", null) ? 1 : 0;
                n += Mat.SetTex(m, "_2nd_ShadeMap", null) ? 1 : 0;
                n += Mat.SetFloat(m, "_Use_BaseAs1st", 1f) ? 1 : 0;
                n += Mat.SetFloat(m, "_Use_1stAs2nd", 1f) ? 1 : 0;
            }
            else
            {
                if (c.mainTex != null)
                {
                    n += Mat.SetTexST(m, "_1st_ShadeMap", c.mainTex, c.mainScale, c.mainOffset) ? 1 : 0;
                    n += Mat.SetTexST(m, "_2nd_ShadeMap", c.mainTex, c.mainScale, c.mainOffset) ? 1 : 0;
                }
                n += Mat.SetFloat(m, "_Use_BaseAs1st", 0f) ? 1 : 0;
                n += Mat.SetFloat(m, "_Use_1stAs2nd", 0f) ? 1 : 0;
            }

            // ⑤ 透明语义复刻
            switch (c.alpha)
            {
                case PipelineAlphaMode.Cutout:
                    n += Mat.SetFloat(m, "_IsBaseMapAlphaAsClippingMask", 1f) ? 1 : 0;
                    n += Mat.SetFloat(m, "_Inverse_Clipping", 0f) ? 1 : 0;
                    n += Mat.SetFloat(m, "_Clipping_Level", Mathf.Clamp01(0.5f - c.cutoff)) ? 1 : 0;
                    break;

                case PipelineAlphaMode.Fade:
                case PipelineAlphaMode.Transparent:
                    n += Mat.SetFloat(m, "_IsBaseMapAlphaAsClippingMask", 1f) ? 1 : 0;
                    n += Mat.SetFloat(m, "_Inverse_Clipping", 0f) ? 1 : 0;
                    n += Mat.SetFloat(m, "_Clipping_Level", 0.5f) ? 1 : 0;
                    break;

                default:
                    n += Mat.SetFloat(m, "_IsBaseMapAlphaAsClippingMask", 0f) ? 1 : 0;
                    break;
            }

            // ⑥ keyword：_EMISSIVE 固定 SIMPLE；_OUTLINE 由 SettingsApplier 同步
            n += Mat.SetFloat(m, "_EMISSIVE", 0f) ? 1 : 0;
            Mat.SetKeyword(m, "_EMISSIVE_SIMPLE", true);
            Mat.SetKeyword(m, "_EMISSIVE_ANIMATION", false);

            return n;
        }
    }
}