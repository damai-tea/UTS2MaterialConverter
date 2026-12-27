// 多管线材质转换器 · 转换主流程
// 顺序铁律：读源 → 结算目标 shader → 换 shader → 写默认值/设置/继承 → 清理 → 落盘。
// 本文件还收纳了：ShaderLocator（shader 查找）与 ConversionReport（转换报告）。
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UTS2MaterialConverter
{
    /// <summary>
    /// 任意受支持管线 → 任意受支持管线。
    /// 源/目标都由 PipelineRegistry 决定，本类只负责编排，不认识任何具体 shader。
    /// </summary>
    public static class Converter
    {
        public static ConversionReport Convert(Material src, ConverterSettings settings = null, bool saveAssets = true)
        {
            if (settings == null) settings = new ConverterSettings();
            settings.Clamp();   // 防御：不经面板直接调 API 时也保证值在合法范围

            var report = new ConversionReport { material = src };

            // ① 前置校验
            if (src == null) return report.Fail("材质为空");
            if (src.shader == null) return report.Fail("材质没有 shader");

            string shaderName = src.shader.name;

            var source = PipelineRegistry.Detect(shaderName);
            if (source == null)
                return report.Fail($"不认识的源管线：{shaderName}（当前支持 Standard / UTS2 / lilToon / Poiyomi）");

            var target = PipelineRegistry.Get(settings.targetPipeline);
            if (target == null)
                return report.Fail($"未知的目标管线：{settings.targetPipeline}");

            report.sourcePipeline = source.DisplayName;
            report.targetPipeline = target.DisplayName;

            if (source.Id == target.Id && target.IsTargetShader(shaderName))
                return report.Skip($"已经是 {target.DisplayName} 材质，跳过");

            // ② 读源 → 语义中间层（必须在换 shader 之前，坑 1）
            var c = new CanonicalMaterial
            {
                source = src,
                sourcePipelineId = source.Id,
                sourcePipelineName = source.DisplayName,
                sourceShaderName = shaderName,
            };
            source.Read(src, c);

            // ③ 透明策略（auto / 强制不透明 / 强制 Cutout）
            if (settings.alphaPolicy == 1)
            {
                if (c.alpha != PipelineAlphaMode.Opaque) c.Note($"按设置把 {c.AlphaText} 强制转成 Opaque");
                c.alpha = PipelineAlphaMode.Opaque;
            }
            else if (settings.alphaPolicy == 2 && c.alpha != PipelineAlphaMode.Cutout)
            {
                // 强制 Cutout 对 Opaque / Fade / Transparent 一律生效（原实现只改 Opaque，半透源会漏掉）
                if (c.alpha != PipelineAlphaMode.Opaque)
                    c.Note($"按设置把 {c.AlphaText} 强制转成 Cutout");
                c.alpha = PipelineAlphaMode.Cutout;
            }

            // ④ 结算目标 shader
            string targetName = target.ResolveTargetName(c, settings);
            Shader targetShader = ShaderLocator.Find(targetName);

            if (targetShader == null)
            {
                // 目标变体缺失时退回该管线的代表 shader，并如实记一笔
                targetShader = ShaderLocator.Find(target.ProbeShaderName);
                if (targetShader == null)
                    return report.Fail($"未检测到 {target.DisplayName}（找不到 {targetName}），请先导入");
                c.Note($"找不到目标变体 {targetName}，退回 {target.ProbeShaderName}");
                targetName = target.ProbeShaderName;
            }

            // ⑤ Undo（Q9 决策：完整对象快照）
            Undo.RegisterCompleteObjectUndo(src, $"Convert to {target.DisplayName}");

            // ⑥ 换 shader
            src.shader = targetShader;

            // ⑦ 写默认值 + 面板设置 + 继承项（由目标适配器负责；defaultsWritten / settingsApplied 由适配器分别回报，
            //    返回值是三层合计，单独存 totalWritten，避免把「默认值 107 项」覆盖成总数）
            report.totalWritten = target.Write(src, c, settings, report);

            // ⑧ 清理（可在设置里关掉）
            if (settings.cleanOrphanProperties)
                report.orphansRemoved = MaterialCleaner.RemoveUnusedProperties(src);
            if (settings.cleanResidualKeywords)
                report.keywordsRemoved = MaterialCleaner.RemoveUnusedKeywords(src);

            // ⑨ 落盘（坑 12：SetDirty + SaveAssets 都要）
            EditorUtility.SetDirty(src);
            if (saveAssets) AssetDatabase.SaveAssets();

            // ⑩ 报告
            return report.Success(c, targetName);
        }
    }

    /// <summary>单材质转换结果，成功/失败/跳过都会打 Console。</summary>
    public class ConversionReport
    {
        public Material material;
        public bool success;
        public bool skipped;
        public string error;
        public string skipReason;

        public string sourcePipeline;
        public string targetPipeline;

        public Texture inheritedMainTex;
        public Color   inheritedBaseColor;
        public int     defaultsWritten;     // 目标默认值层写入数（仅默认值，不含设置与继承）
        public int     settingsApplied;     // 面板 / 导入配置写入项数
        public int     totalWritten;        // 默认值 + 面板设置 + 继承项 合计
        public int     orphansRemoved;
        public int     keywordsRemoved;
        public string  alphaMode;
        public string  targetShaderName;
        public bool    normalInherited;
        public bool    emissionInherited;

        public readonly List<string> dropped = new List<string>();
        public readonly List<string> notes = new List<string>();

        public ConversionReport Fail(string msg)
        {
            success = false;
            error = msg;
            Debug.LogWarning($"[MaterialPipeline] ✘ {Name(material)}：{msg}");
            return this;
        }

        public ConversionReport Skip(string reason)
        {
            skipped = true;
            skipReason = reason;
            Debug.Log($"[MaterialPipeline] ⏭ {Name(material)}：{reason}");
            return this;
        }

        public ConversionReport Success(CanonicalMaterial c, string targetName)
        {
            success = true;
            targetShaderName = targetName;
            alphaMode = c.AlphaText;
            inheritedMainTex = c.mainTex;
            inheritedBaseColor = c.baseColor;

            dropped.AddRange(c.dropped);
            notes.AddRange(c.notes);

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"[MaterialPipeline] ✔ {Name(material)}：{sourcePipeline} → {targetPipeline}（{ShortName(targetName)}，{alphaMode}）");
            sb.AppendLine($"    继承：贴图 {(c.mainTex != null ? c.mainTex.name : "无")}    主色 {c.baseColor}    " +
                          $"法线 {(normalInherited ? "已继承" : "无")}    发光 {(emissionInherited ? "已继承" : "无")}");
            sb.AppendLine($"    写入：共 {totalWritten} 项（默认值 {defaultsWritten} + 面板设置 {settingsApplied} + 继承）    " +
                          $"孤儿属性 {orphansRemoved} 项    残留 keyword {keywordsRemoved} 个");

            if (dropped.Count > 0)
                sb.AppendLine("    丢弃：" + string.Join("；", dropped));
            if (notes.Count > 0)
                sb.AppendLine("    说明：" + string.Join("；", notes));

            Debug.Log(sb.ToString());
            return this;
        }

        static string ShortName(string shaderName)
        {
            if (string.IsNullOrEmpty(shaderName)) return "—";
            const string uts2 = "UnityChanToonShader/";
            if (shaderName.StartsWith(uts2, System.StringComparison.Ordinal))
                return shaderName.Substring(uts2.Length);
            return shaderName;
        }

        static string Name(Material m)
        {
            return m != null ? m.name : "(null)";
        }
    }

    /// <summary>
    /// 按名字找 shader（Q10 决策）：Shader.Find 失败后，
    /// 用 AssetDatabase 遍历兜底（shader 未被任何资产引用时 Shader.Find 可能返回 null）。
    /// 找不到也要缓存（负缓存）——否则列表里每个材质都触发一次全项目 shader 遍历，材质一多就卡死。
    /// </summary>
    public static class ShaderLocator
    {
        static readonly Dictionary<string, Shader> Cache = new Dictionary<string, Shader>();

        public static Shader Find(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (Cache.TryGetValue(name, out var hit)) return hit;   // 命中缓存（含 null）直接返回

            var s = Shader.Find(name);
            if (s == null)
            {
                foreach (var guid in AssetDatabase.FindAssets("t:Shader"))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    var candidate = AssetDatabase.LoadAssetAtPath<Shader>(path);
                    if (candidate != null && candidate.name == name)
                    {
                        s = candidate;
                        break;
                    }
                }
            }

            Cache[name] = s;
            return s;
        }

        /// <summary>清空查找缓存。每次重新扫描列表前调一次，保证新装/新导入的 shader 能被重新发现。</summary>
        public static void ClearCache()
        {
            Cache.Clear();
        }
    }
}