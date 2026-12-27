// Unity 内置 Standard 适配器：读 + 写
// 作为源是 v1.1.2 的老路径；作为目标只在「转回 Standard」时用，属性最少。
using UnityEngine;

namespace UTS2MaterialConverter
{
    public class StandardPipeline : PipelineBase
    {
        public const string StdShader  = "Standard";
        public const string SpecShader = "Standard (Specular setup)";

        public override string Id => "standard";
        public override string DisplayName => "Standard";
        public override string ProbeShaderName => StdShader;

        public override bool Matches(string shaderName)
        {
            return shaderName == StdShader || shaderName == SpecShader;
        }

        public override bool IsTargetShader(string shaderName)
        {
            return Matches(shaderName);
        }

        public override string ResolveTargetName(CanonicalMaterial c, ConverterSettings s)
        {
            return StdShader;
        }

        // ---------------- 读 ----------------

        public override void Read(Material m, CanonicalMaterial c)
        {
            c.mainTex    = Mat.GetTex(m, "_MainTex");
            c.mainScale  = Mat.GetScale(m, "_MainTex");
            c.mainOffset = Mat.GetOffset(m, "_MainTex");
            c.baseColor  = Mat.GetColor(m, "_Color", Color.white);

            c.normalTex   = Mat.GetTex(m, "_BumpMap");
            c.normalScale = Mat.GetFloat(m, "_BumpScale", 1f);

            bool emisOn = Mat.KeywordOn(m, "_EMISSION")
                       && Mat.Has(m, "_EmissionColor")
                       && Mat.NotBlack(Mat.GetColor(m, "_EmissionColor", Color.black));
            c.emissionOn = emisOn;
            c.emissionTex = emisOn ? Mat.GetTex(m, "_EmissionMap") : null;
            c.emissionColor = emisOn ? Mat.GetColor(m, "_EmissionColor", Color.black) : Color.black;

            int mode = Mathf.RoundToInt(Mat.GetFloat(m, "_Mode", 0f));
            switch (mode)
            {
                case 1: c.alpha = PipelineAlphaMode.Cutout; break;
                case 2: c.alpha = PipelineAlphaMode.Fade; break;
                case 3: c.alpha = PipelineAlphaMode.Transparent; break;
                default: c.alpha = PipelineAlphaMode.Opaque; break;
            }
            c.cutoff = Mat.GetFloat(m, "_Cutoff", 0.5f);

            c.metallic   = Mat.GetFloat(m, "_Metallic", 0f);
            c.smoothness = Mat.GetFloat(m, "_Glossiness", 0.5f);
            c.occlusionTex = Mat.GetTex(m, "_OcclusionMap");

            // Standard 没有描边 / 阴影色 / MatCap / 边缘光
            c.outlineOn = false;
            c.shadeColor = Color.white;
            c.shadeBorder = 0.5f;
        }

        // ---------------- 写 ----------------

        public override int Write(Material m, CanonicalMaterial c, ConverterSettings s, ConversionReport report)
        {
            int n = 0;

            // ① 渲染模式 + 混合 + keyword（三者必须一起改，否则透明失效）
            int mode = c.alpha == PipelineAlphaMode.Cutout ? 1
                     : c.alpha == PipelineAlphaMode.Fade ? 2
                     : c.alpha == PipelineAlphaMode.Transparent ? 3
                     : 0;

            report.settingsApplied = 0;   // Standard 没有可调项

            n += Mat.SetFloat(m, "_Mode", mode) ? 1 : 0;
            n += Mat.ApplyBlend(m, c.alpha, 2);

            Mat.SetKeyword(m, "_ALPHATEST_ON", c.alpha == PipelineAlphaMode.Cutout);
            Mat.SetKeyword(m, "_ALPHABLEND_ON", c.alpha == PipelineAlphaMode.Fade);
            Mat.SetKeyword(m, "_ALPHAPREMULTIPLY_ON", c.alpha == PipelineAlphaMode.Transparent);

            // ② 主贴图 / 主色
            n += Mat.SetTexST(m, "_MainTex", c.mainTex, c.mainScale, c.mainOffset) ? 1 : 0;
            n += Mat.SetColor(m, "_Color", c.baseColor) ? 1 : 0;
            report.inheritedMainTex = c.mainTex;
            report.inheritedBaseColor = c.baseColor;

            // ③ 法线
            if (s.inheritNormalMap && c.normalTex != null)
            {
                n += Mat.SetTex(m, "_BumpMap", c.normalTex) ? 1 : 0;
                n += Mat.SetFloat(m, "_BumpScale", c.normalScale) ? 1 : 0;
                Mat.SetKeyword(m, "_NORMALMAP", true);
                report.normalInherited = true;
            }

            // ④ 发光
            if (s.inheritEmission && c.emissionOn)
            {
                if (c.emissionTex != null) n += Mat.SetTex(m, "_EmissionMap", c.emissionTex) ? 1 : 0;
                n += Mat.SetColor(m, "_EmissionColor", c.emissionColor) ? 1 : 0;
                Mat.SetKeyword(m, "_EMISSION", true);
                report.emissionInherited = true;
            }
            else
            {
                Mat.SetKeyword(m, "_EMISSION", false);
            }

            // ⑤ 裁切阈值
            n += Mat.SetFloat(m, "_Cutoff", c.cutoff) ? 1 : 0;

            // ⑥ Standard 没有描边/阴影色/MatCap/边缘光，有就如实记丢弃
            if (c.outlineOn) c.Drop("描边", "Standard 没有描边通道");
            if (c.matcapOn)  c.Drop("MatCap", "Standard 没有 MatCap 通道");
            if (c.rimOn)     c.Drop("边缘光", "Standard 没有边缘光通道");
            if (c.doubleSided) c.Drop("双面", "Standard 没有剔除开关，双面效果丢失");

            return n;
        }
    }
}