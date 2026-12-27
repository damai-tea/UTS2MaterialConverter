// UTS2 材质转换器 · 把「插件内设置」写进材质
// 调用时机：UTS2Defaults.Apply 之后、继承项之前。
// 和 UTS2Defaults 有少量重名项没关系——这里是后写，天然覆盖，以保证"面板上看到的数字就是材质里的数字"。
using UnityEngine;

namespace UTS2MaterialConverter
{
    /// <summary>把用户可调的 28 项设置写进材质。</summary>
    public static class SettingsApplier
    {
        /// <summary>写入全部设置项，返回实际写入个数（shader 没有的属性自动跳过）。</summary>
        public static int Apply(Material m, ConverterSettings s)
        {
            if (m == null) return 0;
            if (s == null) s = new ConverterSettings();

            int n = 0;

            // ---------- 描边 ----------
            n += SetFloat(m, "_Outline_Width",      s.outlineEnabled ? s.outlineWidth : 0f);
            n += SetColor(m, "_Outline_Color",      s.outlineColor);
            n += SetFloat(m, "_Is_BlendBaseColor",  s.blendBaseColorToOutline ? 1f : 0f);
            n += SetFloat(m, "_Offset_Z",           s.outlineOffsetZ);
            n += SetFloat(m, "_OUTLINE",            s.outlineMode == 1 ? 1f : 0f);   // [KeywordEnum] 用 SetFloat

            // ---------- 阴影 / 明暗 ----------
            n += SetColor(m, "_1st_ShadeColor",        s.firstShadeColor);
            n += SetColor(m, "_2nd_ShadeColor",        s.secondShadeColor);
            n += SetFloat(m, "_BaseColor_Step",        s.baseColorStep);
            n += SetFloat(m, "_BaseShade_Feather",     s.baseShadeFeather);
            n += SetFloat(m, "_ShadeColor_Step",       s.shadeColorStep);
            n += SetFloat(m, "_1st_ShadeColor_Step",   s.firstShadeStep);
            n += SetFloat(m, "_1st_ShadeColor_Feather", s.firstShadeFeather);
            n += SetFloat(m, "_2nd_ShadeColor_Step",   s.secondShadeStep);
            n += SetFloat(m, "_2nd_ShadeColor_Feather", s.secondShadeFeather);
            n += SetFloat(m, "_1st2nd_Shades_Feather", s.shades1st2ndFeather);

            // ---------- 高光 ----------
            // 关掉高光 = 强度写 0，但颜色仍按设置写（以后重新打开时颜色还在）
            n += SetFloat(m, "_Is_SpecularToHighColor", s.specularHighColor ? 1f : 0f);
            n += SetFloat(m, "_HighColor_Power",        s.highColorEnabled ? s.highColorPower : 0f);
            n += SetColor(m, "_HighColor",              s.highColor);

            // ---------- 边缘光 ----------
            n += SetFloat(m, "_RimLight",             s.rimLightEnabled ? 1f : 0f);
            n += SetColor(m, "_RimLightColor",        s.rimLightColor);
            n += SetFloat(m, "_RimLight_Power",       s.rimLightPower);
            n += SetFloat(m, "_RimLight_InsideMask",  s.rimLightInsideMask);

            // ---------- MatCap ----------
            n += SetFloat(m, "_MatCap",              s.matCapEnabled ? 1f : 0f);
            n += SetColor(m, "_MatCapColor",         s.matCapColor);
            n += SetFloat(m, "_Is_BlendAddToMatCap", s.blendAddToMatCap ? 1f : 0f);

            // ---------- 渲染 ----------
            // _CullMode 声明是 int，但 UTS2 实际存在 m_Floats 里，所以用 SetFloat（见 11 文档实测）
            n += SetFloat(m, "_CullMode",             s.cullMode);
            n += SetFloat(m, "_Is_Filter_LightColor", s.filterLightColor ? 1f : 0f);
            n += SetFloat(m, "_Unlit_Intensity",      s.unlitIntensity);

            SyncOutlineKeywords(m, s.outlineMode);

            return n;
        }

        /// <summary>
        /// KeywordEnum 的 Float 值不会在所有 Unity 版本上自动同步材质 keyword；
        /// 显式挂接，避免 POS/NML 变体仍使用上一次的 keyword。
        /// </summary>
        static void SyncOutlineKeywords(Material m, int outlineMode)
        {
            if (!m.HasProperty("_OUTLINE")) return;

            bool pos = outlineMode == 1;
            if (pos)
            {
                m.EnableKeyword("_OUTLINE_POS");
                m.DisableKeyword("_OUTLINE_NML");
            }
            else
            {
                m.EnableKeyword("_OUTLINE_NML");
                m.DisableKeyword("_OUTLINE_POS");
            }
        }

        // ---------- 写入辅助（全部走 HasProperty 兜底，坑 15） ----------

        static int SetFloat(Material m, string name, float v)
        {
            if (!m.HasProperty(name)) return 0;
            m.SetFloat(name, v);
            return 1;
        }

        static int SetColor(Material m, string name, Color c)
        {
            if (!m.HasProperty(name)) return 0;
            m.SetColor(name, c);
            return 1;
        }
    }
}