// UTS2 材质转换器 · 孤儿属性与残留 keyword 清理
// 思路：换 shader 后，HasProperty 查的是新 shader，
// 旧 shader 独有的属性会被判定为不存在，据此删除（官方 RemoveUnusedMaterialProperties 同思路）。
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UTS2MaterialConverter
{
    public static class MaterialCleaner
    {
        // ============ 孤儿属性（Q12 决策） ============

        /// <summary>删掉当前 shader 不认识的保存属性，返回删除项数。</summary>
        public static int RemoveUnusedProperties(Material m)
        {
            int removed = 0;
            var so = new SerializedObject(m);
            so.Update();

            var saved = so.FindProperty("m_SavedProperties");
            if (saved != null)
            {
                removed += CleanPropertyArray(saved.FindPropertyRelative("m_TexEnvs"), m);
                removed += CleanPropertyArray(saved.FindPropertyRelative("m_Floats"), m);
                removed += CleanPropertyArray(saved.FindPropertyRelative("m_Colors"), m);
                removed += CleanPropertyArray(saved.FindPropertyRelative("m_Ints"), m);
            }

            if (removed > 0) so.ApplyModifiedProperties();   // 无改动不落盘，避免无谓的序列化开销
            return removed;
        }

        static int CleanPropertyArray(SerializedProperty array, Material m)
        {
            if (array == null) return 0;
            int removed = 0;

            for (int i = array.arraySize - 1; i >= 0; i--)
            {
                var elem = array.GetArrayElementAtIndex(i);
                var key = elem.FindPropertyRelative("first");
                if (key == null || string.IsNullOrEmpty(key.stringValue)) continue;
                if (m.HasProperty(key.stringValue)) continue;

                // m_TexEnvs / m_Floats / m_Colors 的元素是值类型结构体，
                // 单次 DeleteArrayElementAtIndex 即真正移除（对象引用才需要删两次，这里不能用）。
                array.DeleteArrayElementAtIndex(i);
                removed++;
            }

            return removed;
        }

        // ============ 残留 keyword（坑 18 / Q22） ============

        /// <summary>
        /// 保守清理，且不碰当前 shader 真正用到的 keyword：
        /// 1. m_InvalidKeywords 全部清除（Unity 已判定为无效，例如历史数据里的 "_"）；
        /// 2. m_ValidKeywords 只删 Standard 残留名单里的项，并且**当前 shader 的 keywordSpace 声明过的保留**。
        ///    这样「转回 Standard」时刚写好的 _ALPHATEST_ON / _NORMALMAP / _EMISSION 不会被自家清理器删掉。
        /// </summary>
        public static int RemoveUnusedKeywords(Material m)
        {
            if (m == null || m.shader == null) return 0;

            int removed = 0;
            var so = new SerializedObject(m);
            so.Update();

            var used = CollectShaderKeywords(m);
            removed += RemoveStandardResidue(so.FindProperty("m_ValidKeywords"), used);
            removed += ClearAllKeywords(so.FindProperty("m_InvalidKeywords"));

            if (removed > 0) so.ApplyModifiedProperties();   // 无改动不落盘
            return removed;
        }

        /// <summary>当前 shader 声明过、且材质正开着的 keyword 集合（keywordSpace 取不到时也不影响名单兜底）。</summary>
        static HashSet<string> CollectShaderKeywords(Material m)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var shader = m != null ? m.shader : null;
            if (shader == null) return set;

            try
            {
                var space = shader.keywordSpace;
                int count = (int)space.keywordCount;
                if (count > 0)
                {
                    var names = space.keywordNames;
                    for (int i = 0; i < names.Length; i++)
                        if (!string.IsNullOrEmpty(names[i])) set.Add(names[i]);
                }
            }
            catch (Exception)
            {
                // 个别平台 / 老版本没有 keywordSpace：按「unknown」处理，只用名单兜底
            }

            var enabled = m.shaderKeywords;
            if (enabled != null)
                foreach (var k in enabled)
                    if (!string.IsNullOrEmpty(k)) set.Add(k);

            return set;
        }

        static int RemoveStandardResidue(SerializedProperty array, HashSet<string> used)
        {
            if (array == null) return 0;

            int removed = 0;
            for (int i = array.arraySize - 1; i >= 0; i--)
            {
                string keyword = array.GetArrayElementAtIndex(i).stringValue;
                if (!KeywordTools.IsStandardResidue(keyword)) continue;
                if (used != null && used.Contains(keyword)) continue;   // 当前 shader 需要它，保留

                array.DeleteArrayElementAtIndex(i); // string 数组，单次删除即生效
                removed++;
            }
            return removed;
        }

        static int ClearAllKeywords(SerializedProperty array)
        {
            if (array == null || array.arraySize == 0) return 0;

            int count = array.arraySize;
            array.ClearArray();
            return count;
        }
    }

    /// <summary>Standard 残留 keyword 判断工具。</summary>
    public static class KeywordTools
    {
        // Q22 明确列出的 14 项 Standard 残留。只删这份名单，不做未知 keyword 反向清理。
        static readonly string[] StandardResidue =
        {
            "_EMISSION",
            "_ALPHATEST_ON",
            "_ALPHABLEND_ON",
            "_ALPHAPREMULTIPLY_ON",
            "_METALLICGLOSSMAP",
            "_SPECGLOSSMAP",
            "_PARALLAXMAP",
            "_NORMALMAP",
            "_OCCLUSIONMAP",
            "_DETAIL_MULX2",
            "_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A",
            "_SPECULARHIGHLIGHTS_OFF",
            "_GLOSSYREFLECTIONS_OFF",
            "_SPECULAR_SETUP",
        };

        static readonly HashSet<string> ResidueSet =
            new HashSet<string>(StandardResidue, StringComparer.OrdinalIgnoreCase);

        public static bool IsStandardResidue(string keyword)
        {
            if (string.IsNullOrEmpty(keyword)) return false;
            if (ResidueSet.Contains(keyword)) return true;

            // 兼容 "shader:KEYWORD" 前缀和多余下划线：还原成名单里的标准形式（带一个前导下划线）再比。
            // 注意不能直接拿去掉下划线的结果去比名单 —— 名单里存的是 "_EMISSION" 这种带下划线的形式。
            return ResidueSet.Contains("_" + Normalize(keyword));
        }

        /// <summary>剥掉 "shader:" 前缀与全部前导下划线，返回名单形式（不含前导下划线）。</summary>
        static string Normalize(string keyword)
        {
            string s = keyword;
            if (s.StartsWith("shader:", StringComparison.OrdinalIgnoreCase))
                s = s.Substring("shader:".Length);
            return s.TrimStart('_');
        }
    }
}
