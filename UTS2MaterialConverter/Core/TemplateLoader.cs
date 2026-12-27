// UTS2 材质转换器 · 用一个现成的 UTS2 材质把设置面板填满
//
// 设计变更（v1.1.0）：原来转换时会隐式拿模板材质覆盖一遍，现在改成显式「填充设置」。
// 原因：模板层 + 设置层 + 继承层三层优先级，用户根本记不住谁赢；
// 改成「填充」之后，设置面板永远是唯一真相源 —— 调完能导出成 json，所见即所得。
using UnityEngine;

namespace UTS2MaterialConverter
{
    public static class TemplateLoader
    {
        /// <summary>这个材质能不能用来填充设置（必须是 UTS2，且带 DSF 的核心属性）。</summary>
        public static bool IsUsable(Material template, out string reason)
        {
            if (template == null) { reason = "未指定材质"; return false; }
            if (template.shader == null) { reason = "该材质没有 shader"; return false; }

            if (!template.shader.name.StartsWith("UnityChanToonShader/"))
            {
                reason = "该材质是 " + template.shader.name + "，不是 UTS2 材质";
                return false;
            }

            // 排除 Helper/Toon_OutlineObject 这类只有 21 个属性的辅助 shader，以及 NoOutline 变体
            if (template.shader.name.Contains("/Helper/"))
            {
                reason = "该材质是辅助 shader，不能当填充来源";
                return false;
            }
            if (!template.HasProperty("_Outline_Width"))
            {
                reason = "该材质是 UTS2 的无描边变体（没有描边属性），不能当填充来源";
                return false;
            }

            reason = "可以作为填充来源：" + template.name;
            return true;
        }

        /// <summary>把材质里能读到的可调项抄进设置，返回抄了几项。</summary>
        public static int FillFrom(Material template, ConverterSettings s)
        {
            if (s == null) return 0;
            if (!IsUsable(template, out _)) return 0;

            int n = 0;
            float f;
            Color c;

            // ---------- 描边 ----------
            if (TryFloat(template, "_Outline_Width", out f))
            {
                s.outlineEnabled = f > 0.0001f;
                s.outlineWidth = f;
                n++;
            }
            if (TryColor(template, "_Outline_Color", out c))  { s.outlineColor = c; n++; }
            if (TryFloat(template, "_Is_BlendBaseColor", out f)) { s.blendBaseColorToOutline = f > 0.5f; n++; }
            if (TryFloat(template, "_Offset_Z", out f))       { s.outlineOffsetZ = f; n++; }
            if (TryFloat(template, "_OUTLINE", out f))        { s.outlineMode = f > 0.5f ? 1 : 0; n++; }

            // ---------- 阴影 / 明暗 ----------
            // 用开关还是塞贴图，直接看这个材质是哪种做法
            if (TryFloat(template, "_Use_BaseAs1st", out f))  { s.shadeMapMode = f > 0.5f ? 1 : 0; n++; }

            if (TryColor(template, "_1st_ShadeColor", out c))         { s.firstShadeColor = c; n++; }
            if (TryColor(template, "_2nd_ShadeColor", out c))         { s.secondShadeColor = c; n++; }
            if (TryFloat(template, "_BaseColor_Step", out f))         { s.baseColorStep = f; n++; }
            if (TryFloat(template, "_BaseShade_Feather", out f))      { s.baseShadeFeather = f; n++; }
            if (TryFloat(template, "_ShadeColor_Step", out f))        { s.shadeColorStep = f; n++; }
            if (TryFloat(template, "_1st_ShadeColor_Step", out f))    { s.firstShadeStep = f; n++; }
            if (TryFloat(template, "_1st_ShadeColor_Feather", out f)) { s.firstShadeFeather = f; n++; }
            if (TryFloat(template, "_2nd_ShadeColor_Step", out f))    { s.secondShadeStep = f; n++; }
            if (TryFloat(template, "_2nd_ShadeColor_Feather", out f)) { s.secondShadeFeather = f; n++; }
            if (TryFloat(template, "_1st2nd_Shades_Feather", out f))  { s.shades1st2ndFeather = f; n++; }

            // ---------- 高光 ----------
            if (TryFloat(template, "_HighColor_Power", out f))
            {
                s.highColorEnabled = f > 0.0001f;
                s.highColorPower = f;
                n++;
            }
            if (TryColor(template, "_HighColor", out c))                { s.highColor = c; n++; }
            if (TryFloat(template, "_Is_SpecularToHighColor", out f))   { s.specularHighColor = f > 0.5f; n++; }

            // ---------- 边缘光 ----------
            if (TryFloat(template, "_RimLight", out f))        { s.rimLightEnabled = f > 0.5f; n++; }
            if (TryColor(template, "_RimLightColor", out c))   { s.rimLightColor = c; n++; }
            if (TryFloat(template, "_RimLight_Power", out f))  { s.rimLightPower = f; n++; }
            if (TryFloat(template, "_RimLight_InsideMask", out f)) { s.rimLightInsideMask = f; n++; }

            // ---------- MatCap ----------
            if (TryFloat(template, "_MatCap", out f))              { s.matCapEnabled = f > 0.5f; n++; }
            if (TryColor(template, "_MatCapColor", out c))         { s.matCapColor = c; n++; }
            if (TryFloat(template, "_Is_BlendAddToMatCap", out f)) { s.blendAddToMatCap = f > 0.5f; n++; }

            // ---------- 渲染 ----------
            if (TryFloat(template, "_CullMode", out f))             { s.cullMode = Mathf.RoundToInt(f); n++; }
            if (TryFloat(template, "_Is_Filter_LightColor", out f)) { s.filterLightColor = f > 0.5f; n++; }
            if (TryFloat(template, "_Unlit_Intensity", out f))      { s.unlitIntensity = f; n++; }

            s.profileName = template.name;
            s.Clamp();
            return n;
        }

        // ---------- 读取辅助 ----------

        static bool TryFloat(Material m, string name, out float v)
        {
            v = 0f;
            if (!m.HasProperty(name)) return false;
            v = m.GetFloat(name);
            return true;
        }

        static bool TryColor(Material m, string name, out Color c)
        {
            c = Color.white;
            if (!m.HasProperty(name)) return false;
            c = m.GetColor(name);
            return true;
        }
    }
}