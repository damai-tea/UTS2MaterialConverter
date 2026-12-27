// UTS2 材质转换器 · 114 项模板默认值字典
// 数据来源：用户实际 Base.mat（Base.txt 逐行核对）+ 02_属性总表_114项.md
using UnityEngine;

namespace UTS2MaterialConverter
{
    /// <summary>
    /// 目标变体（Toon_DoubleShadeWithFeather 系列）的模板默认值，硬编码字典。
    /// 数值逐项对齐用户 Base.mat；差异项已标注。
    /// 刻意不写的属性（由继承逻辑 / 跟随开关负责，避免互相打架）：
    ///   _MainTex、_BaseColor（继承源）
    ///   _1st_ShadeMap、_2nd_ShadeMap（_Use_BaseAs1st 跟随）
    ///   _Use_BaseAs1st、_Use_1stAs2nd（Converter 按 ShadeMap 模式显式写入）
    ///   _BaseMap（UTS2 内部死属性，Q23：不写）
    /// 特殊处理：_utsVersion 写死插件基线 2.09（坑 21）。
    /// </summary>
    public static class UTS2Defaults
    {
        /// <summary>
        /// 写入全部模板默认值，返回实际写入的项数（Q13 决策：动态统计）。
        /// 注意：描边 / 阴影 / 高光 / 边缘光 / MatCap / 剔除 等「可调项」由 SettingsApplier 后写覆盖，
        /// 这里保留它们的出厂值是当兜底——即使设置里没写，材质也不会是脏的。
        /// </summary>
        public const float UtsVersion = 2.09f;

        public static int Apply(Material m)
        {
            int n = 0;

            // 坑 21：shader 声明值本身是 2.08，不能靠 GetFloat 得到材质基线 2.09。
            n += SetFloat(m, "_utsVersion", UtsVersion);

            n += ApplyTextures(m);   // 13 项
            n += ApplyColors(m);     // 11 项
            n += ApplyFloats(m);     // 47 项
            n += ApplyRanges(m);     // 32 项
            n += ApplyInts(m);       // 3 项
            return n;                // 合计 107
        }

        // ---------- 2D 贴图（17 项中写 13 项；Main/Shade 槽由继承逻辑处理，_BaseMap 不写） ----------

        static int ApplyTextures(Material m)
        {
            int n = 0;
            n += SetEmptyTex(m, "_NormalMap");
            n += SetEmptyTex(m, "_Set_1st_ShadePosition");
            n += SetEmptyTex(m, "_Set_2nd_ShadePosition");
            n += SetEmptyTex(m, "_HighColor_Tex");
            n += SetEmptyTex(m, "_Set_HighColorMask");
            n += SetEmptyTex(m, "_Set_RimLightMask");
            n += SetEmptyTex(m, "_MatCap_Sampler");
            n += SetEmptyTex(m, "_NormalMapForMatCap");
            n += SetEmptyTex(m, "_Set_MatcapMask");
            n += SetEmptyTex(m, "_Emissive_Tex");
            n += SetEmptyTex(m, "_Outline_Sampler");
            n += SetEmptyTex(m, "_OutlineTex");
            n += SetEmptyTex(m, "_BakedNormal");
            return n;
        }

        // ---------- Color 颜色（12 项中写 11 项） ----------

        static int ApplyColors(Material m)
        {
            int n = 0;
            n += SetColor(m, "_Color",           new Color(1f, 1f, 1f, 1f));
            // 阴影色这里先铺纯白（与你现有 8 个材质一致），真正的值由 SettingsApplier 后写覆盖
            n += SetColor(m, "_1st_ShadeColor",  new Color(1f, 1f, 1f, 1f));
            n += SetColor(m, "_2nd_ShadeColor",  new Color(1f, 1f, 1f, 1f));
            n += SetColor(m, "_HighColor",       new Color(0f, 0f, 0f, 1f));
            n += SetColor(m, "_RimLightColor",   new Color(1f, 1f, 1f, 1f));
            n += SetColor(m, "_Ap_RimLightColor", new Color(1f, 1f, 1f, 1f));
            n += SetColor(m, "_MatCapColor",     new Color(1f, 1f, 1f, 1f));
            n += SetColor(m, "_Emissive_Color",  new Color(0f, 0f, 0f, 1f));
            n += SetColor(m, "_ColorShift",      new Color(0f, 0f, 0f, 1f));
            n += SetColor(m, "_ViewShift",       new Color(0f, 0f, 0f, 1f));
            n += SetColor(m, "_Outline_Color",   new Color(0f, 0f, 0f, 1f)); // ⚠ 模板值：纯黑描边
            return n;
        }

        // ---------- Float 数值（50 项中写 47 项） ----------

        static int ApplyFloats(Material m)
        {
            int n = 0;
            n += SetFloat(m, "_Is_LightColor_Base",             1f);
            n += SetFloat(m, "_Is_LightColor_1st_Shade",        1f);
            n += SetFloat(m, "_Is_LightColor_2nd_Shade",        1f);
            n += SetFloat(m, "_Is_NormalMapToBase",             0f);
            n += SetFloat(m, "_Set_SystemShadowsToBase",        1f);
            n += SetFloat(m, "_Is_Filter_HiCutPointLightColor", 1f);
            n += SetFloat(m, "_Is_LightColor_HighColor",        1f);
            n += SetFloat(m, "_Is_NormalMapToHighColor",        0f);
            n += SetFloat(m, "_Is_SpecularToHighColor",         0f);
            n += SetFloat(m, "_Is_BlendAddToHiColor",           0f);
            n += SetFloat(m, "_Is_UseTweakHighColorOnShadow",   0f);
            n += SetFloat(m, "_RimLight",                       0f);
            n += SetFloat(m, "_Is_LightColor_RimLight",         1f);
            n += SetFloat(m, "_Is_NormalMapToRimLight",         0f);
            n += SetFloat(m, "_RimLight_FeatherOff",            0f);
            n += SetFloat(m, "_LightDirection_MaskOn",          0f);
            n += SetFloat(m, "_Add_Antipodean_RimLight",        0f);
            n += SetFloat(m, "_Is_LightColor_Ap_RimLight",      1f);
            n += SetFloat(m, "_Ap_RimLight_FeatherOff",         0f);
            n += SetFloat(m, "_MatCap",                         0f);
            n += SetFloat(m, "_Is_LightColor_MatCap",           1f);
            n += SetFloat(m, "_Is_BlendAddToMatCap",            1f);
            n += SetFloat(m, "_CameraRolling_Stabilizer",       0f);
            n += SetFloat(m, "_Is_NormalMapForMatCap",          0f);
            n += SetFloat(m, "_Is_UseTweakMatCapOnShadow",      0f);
            n += SetFloat(m, "_Inverse_MatcapMask",             0f);
            n += SetFloat(m, "_Is_Ortho",                       0f);
            n += SetFloat(m, "_EMISSIVE",                       0f); // [KeywordEnum] 用 SetFloat（坑 16）
            n += SetFloat(m, "_Base_Speed",                     0f);
            n += SetFloat(m, "_Rotate_EmissiveUV",              0f);
            n += SetFloat(m, "_Is_PingPong_Base",               0f);
            n += SetFloat(m, "_Is_ColorShift",                  0f);
            n += SetFloat(m, "_ColorShift_Speed",               0f);
            n += SetFloat(m, "_Is_ViewShift",                   0f);
            n += SetFloat(m, "_Is_ViewCoord_Scroll",            0f);
            n += SetFloat(m, "_OUTLINE",                        0f); // [KeywordEnum] 用 SetFloat（坑 16）
            n += SetFloat(m, "_Outline_Width",                  8f); // ⚠ 模板值（出厂 0）
            n += SetFloat(m, "_Farthest_Distance",              100f);
            n += SetFloat(m, "_Nearest_Distance",               0.5f);
            n += SetFloat(m, "_Is_BlendBaseColor",              1f); // ⚠ 模板值（出厂 0）
            n += SetFloat(m, "_Is_LightColor_Outline",          1f);
            n += SetFloat(m, "_Is_OutlineTex",                  0f);
            n += SetFloat(m, "_Offset_Z",                       13.76f); // ⚠ Base.mat 实测 13.76（出厂 0）
            n += SetFloat(m, "_Is_BakedNormal",                 0f);
            n += SetFloat(m, "_Is_Filter_LightColor",           0f);
            n += SetFloat(m, "_Is_BLD",                         0f);
            n += SetFloat(m, "_Inverse_Z_Axis_BLD",             1f);
            return n;
        }

        // ---------- Range 区间（32 项） ----------

        static int ApplyRanges(Material m)
        {
            int n = 0;
            n += SetFloat(m, "_BumpScale",                        1f);
            n += SetFloat(m, "_Tweak_SystemShadowsLevel",         0f);
            n += SetFloat(m, "_BaseColor_Step",                   0.5f);
            n += SetFloat(m, "_BaseShade_Feather",                0.0001f);
            n += SetFloat(m, "_ShadeColor_Step",                  0f);
            n += SetFloat(m, "_1st2nd_Shades_Feather",            0.0001f);
            n += SetFloat(m, "_1st_ShadeColor_Step",              0.5f);
            n += SetFloat(m, "_1st_ShadeColor_Feather",           0.0001f);
            n += SetFloat(m, "_2nd_ShadeColor_Step",              0f);
            n += SetFloat(m, "_2nd_ShadeColor_Feather",           0.0001f);
            n += SetFloat(m, "_StepOffset",                       0f);
            n += SetFloat(m, "_HighColor_Power",                  0f);
            n += SetFloat(m, "_TweakHighColorOnShadow",           0f);
            n += SetFloat(m, "_Tweak_HighColorMaskLevel",         0f);
            n += SetFloat(m, "_RimLight_Power",                   0.1f);
            n += SetFloat(m, "_RimLight_InsideMask",              0.0001f);
            n += SetFloat(m, "_Tweak_LightDirection_MaskLevel",   0f);
            n += SetFloat(m, "_Ap_RimLight_Power",                0.1f);
            n += SetFloat(m, "_Tweak_RimLightMaskLevel",          0f);
            n += SetFloat(m, "_BlurLevelMatcap",                  0f);
            n += SetFloat(m, "_Tweak_MatCapUV",                   0f);
            n += SetFloat(m, "_Rotate_MatCapUV",                  0f);
            n += SetFloat(m, "_BumpScaleMatcap",                  1f);
            n += SetFloat(m, "_Rotate_NormalMapForMatCapUV",      0f);
            n += SetFloat(m, "_TweakMatCapOnShadow",              0f);
            n += SetFloat(m, "_Tweak_MatcapMaskLevel",            0f);
            n += SetFloat(m, "_Scroll_EmissiveU",                 0f);
            n += SetFloat(m, "_Scroll_EmissiveV",                 0f);
            n += SetFloat(m, "_GI_Intensity",                     0f);
            n += SetFloat(m, "_Unlit_Intensity",                  1f);
            n += SetFloat(m, "_Offset_X_Axis_BLD",                -0.05f);
            n += SetFloat(m, "_Offset_Y_Axis_BLD",                0.09f);
            return n;
        }

        // ---------- Int 整数（3 项） ----------
        // Base.mat 实测：这三项存在 m_Floats 里而不是 m_Ints，
        // 所以用 SetFloat 写，才能和模板的数据形态保持一致。

        static int ApplyInts(Material m)
        {
            int n = 0;
            n += SetFloat(m, "_simpleUI",     0f);
            n += SetFloat(m, "_utsTechnique", 0f);
            n += SetFloat(m, "_CullMode",     2f);
            return n;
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

        static int SetEmptyTex(Material m, string name)
        {
            if (!m.HasProperty(name)) return 0;
            // 与 Base.mat 一致：未使用的贴图槽序列化为 {fileID: 0}，而不是显式引用内置白/黑/法线贴图。
            m.SetTexture(name, null);
            return 1;
        }
    }
}
