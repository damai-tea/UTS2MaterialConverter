// lilToon 适配器：读 + 写
// 关键事实（2026-12-27 读 lilToon 2.4.1 源码核实）：
//   1. 渲染模式不是靠一个数值，而是换 shader 变体：lilToon / Hidden/lilToonCutout / Hidden/lilToonTransparent…
//   2. 描边同样是变体：带 Outline 的那几个（Hidden/lilToonOutline 等），不是把 _OutlineWidth 调大就有
//   3. 默认值全在 shader 声明里，不需要像 UTS2 那样硬编码一百多项
using UnityEngine;

namespace UTS2MaterialConverter
{
    public class LilToonPipeline : PipelineBase
    {
        public const string OpaqueShader        = "lilToon";
        public const string OpaqueOutline       = "Hidden/lilToonOutline";
        public const string CutoutShader        = "Hidden/lilToonCutout";
        public const string CutoutOutline       = "Hidden/lilToonCutoutOutline";
        public const string TransShader         = "Hidden/lilToonTransparent";
        public const string TransOutline        = "Hidden/lilToonTransparentOutline";

        public override string Id => "liltoon";
        public override string DisplayName => "lilToon";
        public override string ProbeShaderName => OpaqueShader;

        public override bool Matches(string shaderName)
        {
            if (string.IsNullOrEmpty(shaderName)) return false;
            return shaderName == OpaqueShader
                || shaderName.StartsWith("Hidden/lilToon", System.StringComparison.Ordinal)
                || shaderName.StartsWith("_lil/", System.StringComparison.Ordinal);
        }

        public override bool IsTargetShader(string shaderName)
        {
            if (string.IsNullOrEmpty(shaderName)) return false;
            return shaderName == OpaqueShader
                || shaderName == OpaqueOutline
                || shaderName == CutoutShader
                || shaderName == CutoutOutline
                || shaderName == TransShader
                || shaderName == TransOutline;
        }

        public override string ResolveTargetName(CanonicalMaterial c, ConverterSettings s)
        {
            bool outline = s != null && s.lilToonOutlineEnabled;

            switch (c.alpha)
            {
                case PipelineAlphaMode.Cutout:
                    return outline ? CutoutOutline : CutoutShader;

                case PipelineAlphaMode.Fade:
                case PipelineAlphaMode.Transparent:
                    return outline ? TransOutline : TransShader;

                default:
                    return outline ? OpaqueOutline : OpaqueShader;
            }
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

            var emis = Mat.GetColor(m, "_EmissionColor", Color.black);
            float emisBlend = Mat.GetFloat(m, "_EmissionBlend", 1f);
            c.emissionTex = Mat.GetTex(m, "_EmissionMap");
            c.emissionColor = emis;
            c.emissionOn = emisBlend > 0.001f && Mat.NotBlack(emis);

            string sn = m.shader != null ? m.shader.name : "";
            if (sn.IndexOf("Cutout", System.StringComparison.Ordinal) >= 0)
                c.alpha = PipelineAlphaMode.Cutout;
            else if (sn.IndexOf("Transparent", System.StringComparison.Ordinal) >= 0)
                c.alpha = PipelineAlphaMode.Fade;
            else
                c.alpha = PipelineAlphaMode.Opaque;

            c.cutoff = Mat.GetFloat(m, "_Cutoff", 0.5f);

            c.outlineWidth = Mat.GetFloat(m, "_OutlineWidth", 0f);
            c.outlineOn = c.outlineWidth > 0.0001f;
            c.outlineColor = Mat.GetColor(m, "_OutlineColor", Color.black);

            c.shadeColor  = Mat.GetColor(m, "_ShadowColor", Color.white);
            c.shadeBorder = Mat.GetFloat(m, "_ShadowBorder", 0.5f);

            float matcapBlend = Mat.GetFloat(m, "_MatCapBlend", 0f);
            c.matcapTex   = Mat.GetTex(m, "_MatCapTex");
            c.matcapColor = Mat.GetColor(m, "_MatCapColor", Color.white);
            c.matcapOn    = matcapBlend > 0.001f && c.matcapTex != null;

            var rim = Mat.GetColor(m, "_RimColor", Color.black);
            c.rimColor = rim;
            c.rimOn = Mat.NotBlack(rim);

            c.doubleSided = Mathf.RoundToInt(Mat.GetFloat(m, "_Cull", 2f)) == 0;
        }

        // ---------------- 写 ----------------

        public override int Write(Material m, CanonicalMaterial c, ConverterSettings s, ConversionReport report)
        {
            int n = 0;

            // ① 主贴图 / 主色（Tiling/Offset 一起搬）
            n += Mat.SetTexST(m, "_MainTex", c.mainTex, c.mainScale, c.mainOffset) ? 1 : 0;
            n += Mat.SetColor(m, "_Color", c.baseColor) ? 1 : 0;
            report.inheritedMainTex = c.mainTex;
            report.inheritedBaseColor = c.baseColor;

            // ② 法线
            if (s.inheritNormalMap && c.normalTex != null)
            {
                n += Mat.SetTex(m, "_BumpMap", c.normalTex) ? 1 : 0;
                n += Mat.SetFloat(m, "_BumpScale", c.normalScale) ? 1 : 0;
                report.normalInherited = true;
            }

            // ③ 发光：lilToon 用 _EmissionBlend 当开关，不是颜色黑不黑
            if (s.inheritEmission && c.emissionOn)
            {
                if (c.emissionTex != null) n += Mat.SetTex(m, "_EmissionMap", c.emissionTex) ? 1 : 0;
                n += Mat.SetColor(m, "_EmissionColor", c.emissionColor) ? 1 : 0;
                n += Mat.SetFloat(m, "_EmissionBlend", 1f) ? 1 : 0;
                report.emissionInherited = true;
            }
            else
            {
                n += Mat.SetFloat(m, "_EmissionBlend", 0f) ? 1 : 0;
                if (c.emissionOn && !s.inheritEmission)
                    c.Drop("发光", "设置里关掉了「继承发光」");
            }

            // ④ 裁切阈值（lilToon 的 Cutout 由 shader 变体决定，不靠 keyword）
            n += Mat.SetFloat(m, "_Cutoff", c.cutoff) ? 1 : 0;
            report.settingsApplied = 6;   // 描边宽/色 + 阴影色/分界/柔化 + 剔除

            // ⑤ 描边：宽度/颜色一律取 lilToon 自己的面板设置（量纲 0–1，和 UTS2 的 0–100 不能混）
            bool outline = s.lilToonOutlineEnabled;
            n += Mat.SetFloat(m, "_OutlineWidth", outline ? s.lilToonOutlineWidth : 0f) ? 1 : 0;
            n += Mat.SetColor(m, "_OutlineColor", s.lilToonOutlineColor) ? 1 : 0;
            n += Mat.SetFloat(m, "_OutlineCull", 1f) ? 1 : 0;

            // ⑥ 阴影
            n += Mat.SetColor(m, "_ShadowColor", s.lilToonShadowColor) ? 1 : 0;
            n += Mat.SetFloat(m, "_ShadowBorder", Mathf.Clamp01(s.lilToonShadowBorder)) ? 1 : 0;
            n += Mat.SetFloat(m, "_ShadowBlur", Mathf.Clamp01(s.lilToonShadowBlur)) ? 1 : 0;

            // ⑦ MatCap / 边缘光（只在源有的时候搬，源没有就保持 lilToon 默认关闭）
            if (c.matcapOn)
            {
                if (c.matcapTex != null) n += Mat.SetTex(m, "_MatCapTex", c.matcapTex) ? 1 : 0;
                n += Mat.SetColor(m, "_MatCapColor", c.matcapColor) ? 1 : 0;
                n += Mat.SetFloat(m, "_MatCapBlend", 1f) ? 1 : 0;
            }

            if (c.rimOn)
            {
                n += Mat.SetColor(m, "_RimColor", c.rimColor) ? 1 : 0;
                n += Mat.SetFloat(m, "_RimBorder", 0.5f) ? 1 : 0;
                n += Mat.SetFloat(m, "_RimBlur", 0.65f) ? 1 : 0;
            }

            // ⑧ 混合状态 / 剔除：lilToon 透明是 预乘（One / OneMinusSrcAlpha），不是 SrcAlpha
            switch (c.alpha)
            {
                case PipelineAlphaMode.Opaque:
                case PipelineAlphaMode.Cutout:
                    n += Mat.SetFloat(m, "_SrcBlend", 1f) ? 1 : 0;
                    n += Mat.SetFloat(m, "_DstBlend", 0f) ? 1 : 0;
                    n += Mat.SetFloat(m, "_ZWrite", 1f) ? 1 : 0;
                    break;

                default:
                    n += Mat.SetFloat(m, "_SrcBlend", 1f) ? 1 : 0;
                    n += Mat.SetFloat(m, "_DstBlend", 10f) ? 1 : 0;
                    n += Mat.SetFloat(m, "_ZWrite", 0f) ? 1 : 0;
                    break;
            }
            n += Mat.SetFloat(m, "_SrcBlendAlpha", 1f) ? 1 : 0;
            n += Mat.SetFloat(m, "_DstBlendAlpha", 10f) ? 1 : 0;

            // 源是双面就压过面板设置（头发片、裙摆常见）
            int cull = c.doubleSided ? 0 : s.lilToonCull;
            if (c.doubleSided && s.lilToonCull != 0) c.Note("源材质是双面，已把 Cull 改成 OFF");
            n += Mat.SetFloat(m, "_Cull", cull) ? 1 : 0;

            // ⑨ 源管线专有但 lilToon 没有的东西，记进报告
            if (c.matcapOn && c.matcapTex == null) c.Drop("MatCap 贴图", "源材质的 MatCap 槽是空的");
            if (c.alpha == PipelineAlphaMode.Transparent)
                c.Note("源的 Transparent 在 lilToon 里写成了 Transparent 变体（预乘混合）");

            return n;
        }
    }
}