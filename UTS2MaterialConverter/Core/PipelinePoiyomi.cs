// Poiyomi Toon 适配器：读 + 写
// 关键事实（2026-12-27 读 Poiyomi Toon 10.0.33 源码核实）：
//   1. shader 名是 ".poiyomi/Poiyomi Toon"——开头有个点，按 "Poiyomi" 开头判断会失效
//   2. _Mode 的枚举值和 Standard 完全不同：Opaque 0 / Cutout 1 / Fade 2 / Transparent 3 /
//      TransClipping 9 / Additive 4 / Soft Additive 5 / Multiplicative 6 / 2xMultiplicative 7
//   3. 描边宽度叫 _LineWidth（"Outline Size"），不叫 _OutlineWidth
using UnityEngine;

namespace UTS2MaterialConverter
{
    public class PoiyomiPipeline : PipelineBase
    {
        public const string ToonShader = ".poiyomi/Poiyomi Toon";

        // Poiyomi 自己的 _Mode 取值（不是 Standard 那套）
        const int ModeOpaque = 0;
        const int ModeCutout = 1;
        const int ModeFade = 2;
        const int ModeTransparent = 3;
        const int ModeTransClipping = 9;

        public override string Id => "poiyomi";
        public override string DisplayName => "Poiyomi";
        public override string ProbeShaderName => ToonShader;

        public override bool Matches(string shaderName)
        {
            if (string.IsNullOrEmpty(shaderName)) return false;
            return shaderName.StartsWith(".poiyomi/", System.StringComparison.Ordinal)
                || shaderName.IndexOf("Poiyomi", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public override bool IsTargetShader(string shaderName)
        {
            return !string.IsNullOrEmpty(shaderName)
                && shaderName.StartsWith(".poiyomi/", System.StringComparison.Ordinal);
        }

        public override string ResolveTargetName(CanonicalMaterial c, ConverterSettings s)
        {
            // Poiyomi 是单 shader + _Mode 切换，不换 shader
            return ToonShader;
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
            c.emissionTex = Mat.GetTex(m, "_EmissionMap");
            c.emissionColor = emis;
            c.emissionOn = Mat.GetFloat(m, "_EnableEmission", 0f) > 0.5f || Mat.NotBlack(emis);

            int mode = Mathf.RoundToInt(Mat.GetFloat(m, "_Mode", 0f));
            switch (mode)
            {
                case ModeOpaque:
                    c.alpha = PipelineAlphaMode.Opaque;
                    break;
                case ModeCutout:
                    c.alpha = PipelineAlphaMode.Cutout;
                    break;
                case ModeFade:
                    c.alpha = PipelineAlphaMode.Fade;
                    break;
                case ModeTransClipping:
                    c.alpha = PipelineAlphaMode.Transparent;
                    c.Note("源的 Poiyomi 渲染模式是 TransClipping（透明 + 裁切），已按 Transparent 处理");
                    break;
                case ModeTransparent:
                    c.alpha = PipelineAlphaMode.Transparent;
                    break;
                default:
                    c.alpha = PipelineAlphaMode.Transparent;
                    c.Note($"源的 Poiyomi 渲染模式是 {ModeName(mode)}，目标管线没有对应混合方式，按 Transparent 处理");
                    break;
            }
            c.cutoff = Mat.GetFloat(m, "_Cutoff", 0.5f);

            c.outlineOn    = Mat.GetFloat(m, "_EnableOutlines", 0f) > 0.5f;
            c.outlineWidth = Mat.GetFloat(m, "_LineWidth", 0f);
            c.outlineColor = Mat.GetColor(m, "_LineColor", Color.black);

            c.shadeColor = Mat.GetColor(m, "_ShadowColor", Color.white);

            c.matcapOn    = Mat.GetFloat(m, "_MatcapEnable", 0f) > 0.5f;
            c.matcapTex   = Mat.GetTex(m, "_Matcap");
            c.matcapColor = Mat.GetColor(m, "_MatcapColor", Color.white);

            c.rimOn    = Mat.GetFloat(m, "_EnableRimLighting", 0f) > 0.5f;
            c.rimColor = Mat.GetColor(m, "_RimLightColor", Color.white);

            c.doubleSided = Mathf.RoundToInt(Mat.GetFloat(m, "_Cull", 2f)) == 0;

            // Poiyomi 有、目标管线没有的模块，逐项记进丢弃清单（13 文档第七节）
            DropIfOn(m, c, "_EnableAudioLink", "AudioLink");
            DropIfOn(m, c, "_EnableDissolve", "Dissolve 溶解");
            if (Mat.GetTex(m, "_DecalTexture") != null) c.Drop("Decal 贴花");
            if (Mat.GetFloat(m, "_EmissiveScroll_Width", 0f) > 0.0001f)
                c.Drop("发光贴图动画（Emissive Scroll）");
        }

        static void DropIfOn(Material m, CanonicalMaterial c, string prop, string label)
        {
            if (Mat.GetFloat(m, prop, 0f) > 0.5f) c.Drop(label);
        }

        static string ModeName(int mode)
        {
            switch (mode)
            {
                case 4: return "Additive";
                case 5: return "Soft Additive";
                case 6: return "Multiplicative";
                case 7: return "2x Multiplicative";
                default: return mode.ToString();
            }
        }

        // ---------------- 写 ----------------

        public override int Write(Material m, CanonicalMaterial c, ConverterSettings s, ConversionReport report)
        {
            int n = 0;

            // ① 渲染模式：Poiyomi 用 _Mode + 混合状态两套一起写，缺一个都会花
            int mode = c.alpha == PipelineAlphaMode.Cutout ? ModeCutout
                     : c.alpha == PipelineAlphaMode.Fade ? ModeFade
                     : c.alpha == PipelineAlphaMode.Transparent ? ModeTransparent
                     : ModeOpaque;

            n += Mat.SetFloat(m, "_Mode", mode) ? 1 : 0;

            int cull = c.doubleSided ? 0 : s.poiyomiCull;
            if (c.doubleSided && s.poiyomiCull != 0) c.Note("源材质是双面，已把 _Cull 改成 OFF");
            n += Mat.ApplyBlend(m, c.alpha, cull);
            report.settingsApplied = 5;   // 描边开关/宽/色 + 阴影色 + 剔除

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
                report.normalInherited = true;
            }

            // ④ 发光
            if (s.inheritEmission && c.emissionOn)
            {
                if (c.emissionTex != null) n += Mat.SetTex(m, "_EmissionMap", c.emissionTex) ? 1 : 0;
                n += Mat.SetColor(m, "_EmissionColor", c.emissionColor) ? 1 : 0;
                n += Mat.SetFloat(m, "_EnableEmission", 1f) ? 1 : 0;
                report.emissionInherited = true;
            }
            else
            {
                n += Mat.SetFloat(m, "_EnableEmission", 0f) ? 1 : 0;
                if (c.emissionOn && !s.inheritEmission)
                    c.Drop("发光", "设置里关掉了「继承发光」");
            }

            // ⑤ 裁切阈值
            n += Mat.SetFloat(m, "_Cutoff", c.cutoff) ? 1 : 0;

            // ⑥ 描边：宽度取 Poiyomi 自己的面板设置
            bool outline = s.poiyomiOutlineEnabled;
            n += Mat.SetFloat(m, "_EnableOutlines", outline ? 1f : 0f) ? 1 : 0;
            n += Mat.SetFloat(m, "_LineWidth", outline ? s.poiyomiOutlineWidth : 0f) ? 1 : 0;
            n += Mat.SetColor(m, "_LineColor", s.poiyomiOutlineColor) ? 1 : 0;

            // ⑦ 阴影色
            n += Mat.SetColor(m, "_ShadowColor", s.poiyomiShadowColor) ? 1 : 0;

            // ⑧ MatCap / 边缘光
            if (c.matcapOn && c.matcapTex != null)
            {
                n += Mat.SetFloat(m, "_MatcapEnable", 1f) ? 1 : 0;
                n += Mat.SetTex(m, "_Matcap", c.matcapTex) ? 1 : 0;
                n += Mat.SetColor(m, "_MatcapColor", c.matcapColor) ? 1 : 0;
            }

            if (c.rimOn)
            {
                n += Mat.SetFloat(m, "_EnableRimLighting", 1f) ? 1 : 0;
                n += Mat.SetColor(m, "_RimLightColor", c.rimColor) ? 1 : 0;
            }

            return n;
        }
    }
}