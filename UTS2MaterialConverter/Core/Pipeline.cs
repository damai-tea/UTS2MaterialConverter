// 多管线公共层：语义中间层 CanonicalMaterial + 管线基类 + 注册表 + 写入工具
// 设计见 13 文档第二、三节。所有适配器只认这里的 22 个语义槽，互相不知道对方是谁。
using System;
using System.Collections.Generic;
using UnityEngine;

namespace UTS2MaterialConverter
{
    /// <summary>渲染模式四档，取各家交集。</summary>
    public enum PipelineAlphaMode
    {
        Opaque = 0,
        Cutout = 1,
        Fade = 2,
        Transparent = 3,
    }

    /// <summary>
    /// 与管线无关的材质语义。源适配器负责填，目标适配器负责读。
    /// 只放「能跨管线表达」的东西；某条管线没有的语义，转换时丢弃并记进 dropped。
    /// </summary>
    public class CanonicalMaterial
    {
        public Material source;
        public string sourcePipelineId = "";
        public string sourcePipelineName = "";
        public string sourceShaderName = "";

        // 主色 / 主贴图
        public Texture mainTex;
        public Vector2 mainScale = Vector2.one;
        public Vector2 mainOffset = Vector2.zero;
        public Color baseColor = Color.white;

        // 法线
        public Texture normalTex;
        public float normalScale = 1f;

        // 发光
        public bool emissionOn;
        public Texture emissionTex;
        public Color emissionColor = Color.black;

        // 透明
        public PipelineAlphaMode alpha = PipelineAlphaMode.Opaque;
        public float cutoff = 0.5f;

        // 高光/粗糙（只有部分管线有）
        public float metallic;
        public float smoothness;
        public Texture occlusionTex;

        // MatCap / 边缘光
        public bool matcapOn;
        public Texture matcapTex;
        public Color matcapColor = Color.white;

        public bool rimOn;
        public Color rimColor = Color.white;

        // 描边
        public bool outlineOn;
        public float outlineWidth;                 // 源管线原始量纲，只用于报告
        public Color outlineColor = Color.black;

        // 阴影
        public Color shadeColor = Color.white;
        public float shadeBorder = 0.5f;

        public bool doubleSided;

        /// <summary>没搬走的东西（写进报告，让用户知道丢了什么）。</summary>
        public readonly List<string> dropped = new List<string>();
        /// <summary>需要用户注意但不算丢弃的（例如透明被降级）。</summary>
        public readonly List<string> notes = new List<string>();

        public void Drop(string what, string reason = null)
        {
            if (string.IsNullOrEmpty(what)) return;
            dropped.Add(string.IsNullOrEmpty(reason) ? what : what + "（" + reason + "）");
        }

        public void Note(string text)
        {
            if (!string.IsNullOrEmpty(text)) notes.Add(text);
        }

        public string AlphaText
        {
            get
            {
                switch (alpha)
                {
                    case PipelineAlphaMode.Cutout: return "Cutout";
                    case PipelineAlphaMode.Fade: return "Fade";
                    case PipelineAlphaMode.Transparent: return "Transparent";
                    default: return "Opaque";
                }
            }
        }
    }

    /// <summary>一条管线的适配器基类：判定 + 读 + 写。</summary>
    public abstract class PipelineBase
    {
        public abstract string Id { get; }
        public abstract string DisplayName { get; }

        /// <summary>用来判断「这条管线装没装」的代表性 shader。</summary>
        public abstract string ProbeShaderName { get; }

        /// <summary>这个 shader 名属不属于本条管线。</summary>
        public abstract bool Matches(string shaderName);

        /// <summary>这个 shader 名是不是本插件的目标（用于「已经是目标」判断）。</summary>
        public abstract bool IsTargetShader(string shaderName);

        /// <summary>按语义 + 设置算出要换成的目标 shader 名。</summary>
        public abstract string ResolveTargetName(CanonicalMaterial c, ConverterSettings s);

        /// <summary>把材质读成语义中间层。</summary>
        public abstract void Read(Material m, CanonicalMaterial c);

        /// <summary>把语义中间层写进材质（默认值 + 面板设置 + 继承项），返回写入项数。</summary>
        public abstract int Write(Material m, CanonicalMaterial c, ConverterSettings s, ConversionReport report);
    }

    /// <summary>管线注册表：判定源、取目标、查装没装。</summary>
    public static class PipelineRegistry
    {
        static readonly PipelineBase[] All =
        {
            new Uts2Pipeline(),
            new LilToonPipeline(),
            new PoiyomiPipeline(),
            new StandardPipeline(),
        };

        public static PipelineBase[] Pipelines => All;

        public static PipelineBase Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return All[0];
            foreach (var p in All)
                if (string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase))
                    return p;
            return null;
        }

        public static string[] Ids
        {
            get
            {
                var ids = new string[All.Length];
                for (int i = 0; i < All.Length; i++) ids[i] = All[i].Id;
                return ids;
            }
        }

        public static string[] DisplayNames
        {
            get
            {
                var names = new string[All.Length];
                for (int i = 0; i < All.Length; i++) names[i] = All[i].DisplayName;
                return names;
            }
        }

        public static int IndexOf(string id)
        {
            for (int i = 0; i < All.Length; i++)
                if (string.Equals(All[i].Id, id, StringComparison.OrdinalIgnoreCase)) return i;
            return 0;
        }

        /// <summary>按 shader 名判断属于哪条管线；不认识的返回 null。</summary>
        public static PipelineBase Detect(string shaderName)
        {
            if (string.IsNullOrEmpty(shaderName)) return null;
            foreach (var p in All)
                if (p.Matches(shaderName)) return p;
            return null;
        }

        public static PipelineBase Detect(Material m)
        {
            return m != null && m.shader != null ? Detect(m.shader.name) : null;
        }

        /// <summary>这条管线的 shader 装了没。</summary>
        public static bool IsInstalled(PipelineBase p)
        {
            return p != null && ShaderLocator.Find(p.ProbeShaderName) != null;
        }
    }

    /// <summary>材质读写的零碎工具，全部带 HasProperty 兜底（坑 15）。</summary>
    public static class Mat
    {
        public static bool Has(Material m, string p)
        {
            return m != null && !string.IsNullOrEmpty(p) && m.HasProperty(p);
        }

        public static float GetFloat(Material m, string p, float d = 0f)
        {
            return Has(m, p) ? m.GetFloat(p) : d;
        }

        public static int GetInt(Material m, string p, int d = 0)
        {
            return Has(m, p) ? Mathf.RoundToInt(m.GetFloat(p)) : d;
        }

        public static Color GetColor(Material m, string p, Color d)
        {
            return Has(m, p) ? m.GetColor(p) : d;
        }

        public static Texture GetTex(Material m, string p)
        {
            return Has(m, p) ? m.GetTexture(p) : null;
        }

        public static Vector2 GetScale(Material m, string p)
        {
            return Has(m, p) ? m.GetTextureScale(p) : Vector2.one;
        }

        public static Vector2 GetOffset(Material m, string p)
        {
            return Has(m, p) ? m.GetTextureOffset(p) : Vector2.zero;
        }

        public static bool SetFloat(Material m, string p, float v)
        {
            if (!Has(m, p)) return false;
            m.SetFloat(p, v);
            return true;
        }

        public static bool SetInt(Material m, string p, int v)
        {
            if (!Has(m, p)) return false;
            m.SetFloat(p, v);
            return true;
        }

        public static bool SetColor(Material m, string p, Color v)
        {
            if (!Has(m, p)) return false;
            m.SetColor(p, v);
            return true;
        }

        public static bool SetTex(Material m, string p, Texture t)
        {
            if (!Has(m, p)) return false;
            m.SetTexture(p, t);
            return true;
        }

        /// <summary>写贴图并一起搬 Tiling/Offset（否则源材质缩放过贴图会错位）。</summary>
        public static bool SetTexST(Material m, string p, Texture t, Vector2 scale, Vector2 offset)
        {
            if (!Has(m, p)) return false;
            m.SetTexture(p, t);
            m.SetTextureScale(p, scale);
            m.SetTextureOffset(p, offset);
            return true;
        }

        public static bool SetKeyword(Material m, string keyword, bool on)
        {
            if (m == null || string.IsNullOrEmpty(keyword)) return false;
            if (on) m.EnableKeyword(keyword);
            else m.DisableKeyword(keyword);
            return true;
        }

        public static bool KeywordOn(Material m, string keyword)
        {
            return m != null && !string.IsNullOrEmpty(keyword) && m.IsKeywordEnabled(keyword);
        }

        /// <summary>颜色是否「不是纯黑」，用于判断发光开没开。</summary>
        public static bool NotBlack(Color c)
        {
            return c.r > 0.001f || c.g > 0.001f || c.b > 0.001f;
        }

        /// <summary>颜色是否「不是纯白」，用于判断贴图有没有真的被染色。</summary>
        public static bool NotWhite(Color c)
        {
            return c.r < 0.999f || c.g < 0.999f || c.b < 0.999f;
        }

        /// <summary>混合状态（Standard / Poiyomi 靠材质属性控制，必须显式写）。</summary>
        public static int ApplyBlend(Material m, PipelineAlphaMode alpha, int cullMode)
        {
            int n = 0;
            switch (alpha)
            {
                case PipelineAlphaMode.Cutout:
                    n += SetFloat(m, "_SrcBlend", 1f) ? 1 : 0;
                    n += SetFloat(m, "_DstBlend", 0f) ? 1 : 0;
                    n += SetFloat(m, "_ZWrite", 1f) ? 1 : 0;
                    break;
                case PipelineAlphaMode.Fade:
                    n += SetFloat(m, "_SrcBlend", 5f) ? 1 : 0;    // SrcAlpha
                    n += SetFloat(m, "_DstBlend", 10f) ? 1 : 0;   // OneMinusSrcAlpha
                    n += SetFloat(m, "_ZWrite", 0f) ? 1 : 0;
                    break;
                case PipelineAlphaMode.Transparent:
                    n += SetFloat(m, "_SrcBlend", 1f) ? 1 : 0;    // One（预乘）
                    n += SetFloat(m, "_DstBlend", 10f) ? 1 : 0;
                    n += SetFloat(m, "_ZWrite", 0f) ? 1 : 0;
                    break;
                default:
                    n += SetFloat(m, "_SrcBlend", 1f) ? 1 : 0;
                    n += SetFloat(m, "_DstBlend", 0f) ? 1 : 0;
                    n += SetFloat(m, "_ZWrite", 1f) ? 1 : 0;
                    break;
            }

            n += SetFloat(m, "_Cull", cullMode) ? 1 : 0;
            n += SetFloat(m, "_CullMode", cullMode) ? 1 : 0;   // UTS2/MToon 用这个名

            m.renderQueue = alpha == PipelineAlphaMode.Opaque ? -1
                          : alpha == PipelineAlphaMode.Cutout ? 2450
                          : 3000;
            return n;
        }
    }
}