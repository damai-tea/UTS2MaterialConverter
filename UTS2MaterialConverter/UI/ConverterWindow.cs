// UTS2 材质转换器 · 复选框批量转换窗口
// 布局对应 05 文档第四节；设置区字段对应 12 文档第三章；界面细节见 12 文档第五章。
// 本文件还收纳了：菜单入口（Tools 菜单项）、MaterialEntry（列表行模型）、ConverterStyles（窗口样式）。
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace UTS2MaterialConverter
{
    public class ConverterWindow : EditorWindow
    {
        enum ScanScope
        {
            SelectionObjects = 0,   // 选中物体（Hierarchy）
            SelectionAssets = 1,    // 选中材质（Project 多选）
            WholeProject = 2,       // 整个项目（仅 Assets/，Q11 决策）
        }

        ScanScope scope = ScanScope.SelectionObjects;
        readonly List<MaterialEntry> entries = new List<MaterialEntry>();
        Vector2 scroll;
        string summaryMessage = "";

        /// <summary>面板上的 28 项设置（自动记忆，见 12 文档 4.3）。</summary>
        ConverterSettings settings = new ConverterSettings();

        /// <summary>只当「填充设置」的来源，不再参与转换时的隐式覆盖（Q17）。</summary>
        Material templateMaterial;

        // 折叠状态（不持久化，每次开窗回到默认展示）
        bool showOutline = true;
        bool showShade;
        bool showHigh;
        bool showRim;
        bool showMatCap;
        bool showMisc;
        bool showLilToon = true;
        bool showPoiyomi = true;
        bool showCommon = true;

        // 转换按钮点击后先置位，交给 delayCall 真正执行——
        // 确认弹窗是模态窗，绝不能在 GUI 事件里直接弹（会打断 GUILayout 组栈，
        // 出现「弹窗关了但主窗口点不动」）。
        bool convertRequested;

        // 菜单入口：Tools > 材质管线转换器
        [MenuItem("Tools/材质管线转换器")]
        public static void Open()
        {
            var w = GetWindow<ConverterWindow>("材质管线转换器");
            w.minSize = new Vector2(860, 560);
            w.Show();
        }

        void OnEnable()
        {
            ConverterStyles.Init();
            settings = SettingsIO.LoadFromPrefs();
            Rescan();
        }

        void OnDisable()
        {
            // 关窗即落盘，下次打开还是这套值
            SettingsIO.SaveToPrefs(settings);
        }

        void OnSelectionChange()
        {
            if (scope == ScanScope.SelectionObjects || scope == ScanScope.SelectionAssets)
                Rescan();
            else
                Repaint();
        }

        bool CanConvert => entries.Any(e => e.convert && e.convertable);

        // ---------- 扫描 ----------

        void Rescan()
        {
            entries.Clear();
            var byMat = new Dictionary<Material, MaterialEntry>();

            // 每次重新扫描都丢掉 shader 查找缓存：装了 UTS2 或新导入变体后，下次刷新能重新认出来
            ShaderLocator.ClearCache();

            switch (scope)
            {
                case ScanScope.SelectionObjects:
                    CollectFromSelection(byMat);
                    break;

                case ScanScope.SelectionAssets:
                    foreach (var o in Selection.objects)
                        if (o is Material m && m != null)
                            GetOrAdd(byMat, m);
                    break;

                case ScanScope.WholeProject:
                    // Q11 决策：限制 Assets/，不扫 Packages/（否则会扫到 UTS2 包里的示例材质）
                    foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
                    {
                        var path = AssetDatabase.GUIDToAssetPath(guid);
                        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                        if (m != null) GetOrAdd(byMat, m);
                    }
                    break;
            }

            entries.AddRange(byMat.Values);
            foreach (var e in entries) ComputeStatus(e);
            entries.Sort((a, b) => string.CompareOrdinal(a.DisplayName, b.DisplayName));

            if (entries.Count == 0)
                summaryMessage = "扫描范围内没有材质。选中物体或材质后点“刷新”。";

            Repaint();
        }

        void CollectFromSelection(Dictionary<Material, MaterialEntry> byMat)
        {
            // Q7 决策：共用次数只在“选中物体”范围内统计，全项目不做
            foreach (var go in Selection.gameObjects)
            {
                if (go == null) continue;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    // 坑 11：操作 sharedMaterial（资产），不是 material（场景实例）
                    // 同一个 Renderer 上多个槽位引用同一材质，只算 1 处
                    var seen = new HashSet<Material>();
                    foreach (var m in r.sharedMaterials)
                    {
                        if (m == null || !seen.Add(m)) continue;
                        var e = GetOrAdd(byMat, m);
                        e.sharedCount = e.sharedCount < 0 ? 1 : e.sharedCount + 1;
                    }
                }
            }
        }

        static MaterialEntry GetOrAdd(Dictionary<Material, MaterialEntry> byMat, Material m)
        {
            if (!byMat.TryGetValue(m, out var e))
            {
                e = new MaterialEntry { material = m };
                byMat[m] = e;
            }
            return e;
        }

        void ComputeStatus(MaterialEntry e)
        {
            var m = e.material;
            if (m == null || m.shader == null)
            {
                e.convertable = false; e.convert = false;
                e.status = "无效材质"; e.statusStyle = ConverterStyles.StatusBad;
                e.pipelineName = "—"; e.stateText = "—";
                return;
            }

            string shaderName = m.shader.name;
            var source = PipelineRegistry.Detect(shaderName);
            var target = PipelineRegistry.Get(settings.targetPipeline);

            e.pipelineName = source != null ? source.DisplayName : "不支持";
            e.stateText = source != null ? DescribeState(source, m) : "—";

            if (source == null)
            {
                e.convertable = false; e.convert = false;
                e.status = "不支持的管线"; e.statusStyle = ConverterStyles.StatusBad;
                return;
            }

            if (target == null)
            {
                e.convertable = false; e.convert = false;
                e.status = "目标管线无效"; e.statusStyle = ConverterStyles.StatusBad;
                return;
            }

            if (source.Id == target.Id && target.IsTargetShader(shaderName))
            {
                e.convertable = false; e.convert = false;
                e.status = "已是目标管线"; e.statusStyle = ConverterStyles.StatusGood;
                return;
            }

            if (!PipelineRegistry.IsInstalled(target))
            {
                e.convertable = false; e.convert = false;
                e.status = $"⚠ 未安装 {target.DisplayName}"; e.statusStyle = ConverterStyles.StatusBad;
                return;
            }

            e.convertable = true; e.convert = true;

            // 目标能力不足时提前标出来（例如 Standard 目标会丢描边/MatCap/边缘光）
            if (target.Id == "standard" && source.Id != "standard")
            {
                e.status = "⚠ 会丢失描边/MatCap/边缘光"; e.statusStyle = ConverterStyles.StatusWarn;
                return;
            }

            if (e.stateText == "Cutout" || e.stateText == "Fade" || e.stateText == "Transparent")
            {
                e.status = $"⚠ {e.stateText} → {target.DisplayName}"; e.statusStyle = ConverterStyles.StatusWarn;
            }
            else
            {
                e.status = "待转换"; e.statusStyle = ConverterStyles.StatusNormal;
            }
        }

        /// <summary>读一次源适配器，拿渲染模式文字（列表里显示的「模式」列）。</summary>
        static string DescribeState(PipelineBase pipeline, Material m)
        {
            try
            {
                var c = new CanonicalMaterial();
                pipeline.Read(m, c);
                return c.AlphaText;
            }
            catch
            {
                return "—";
            }
        }

        // ---------- 界面 ----------

        void OnGUI()
        {
            // 模态确认窗必须在 GUI 事件之外弹：拦在 OnGUI 最开头，这一帧什么都不画
            if (convertRequested)
            {
                convertRequested = false;
                EditorApplication.delayCall += ConvertSelected;
                return;
            }

            ConverterStyles.Init();

            EditorGUILayout.LabelField("材质管线转换器", ConverterStyles.Header);

            var targetPipelineForHint = PipelineRegistry.Get(settings.targetPipeline);
            string targetNameForHint = targetPipelineForHint != null ? targetPipelineForHint.DisplayName : settings.targetPipeline;

            EditorGUILayout.HelpBox(
                $"把材质从任意受支持的管线转到「{targetNameForHint}」。\n" +
                "支持的管线：Standard / UTS2 / lilToon / Poiyomi（目标未安装时列表会标红）。\n" +
                "继承：贴图与 Tiling / 主色 / 法线 / 发光 / MatCap / 边缘光；描边与阴影按目标管线自己的设置写入，其余用目标 shader 的出厂值。\n" +
                "转不了的模块会写进 Console 报告的「丢弃」一栏，不会静默消失。",
                MessageType.Info);

            DrawSettingsArea();
            EditorGUILayout.Space(2f);
            DrawTemplateField();
            EditorGUILayout.Space(4f);

            // 扫描范围
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("扫描范围", GUILayout.Width(56));
            var newScope = (ScanScope)GUILayout.Toolbar((int)scope, new[] { "选中物体", "选中材质", "整个项目" });
            if (newScope != scope)
            {
                scope = newScope;
                Rescan();
            }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("刷新", GUILayout.Width(64))) Rescan();
            EditorGUILayout.EndHorizontal();

            DrawHeaderRow();

            scroll = EditorGUILayout.BeginScrollView(scroll, GUILayout.MinHeight(130));
            foreach (var e in entries) DrawRow(e);
            EditorGUILayout.EndScrollView();

            // 全选 / 全不选
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("全选", GUILayout.Width(64))) SetAll(true);
            if (GUILayout.Button("全不选", GUILayout.Width(64))) SetAll(false);
            GUILayout.FlexibleSpace();
            int checkedCount = entries.Count(e => e.convert);
            EditorGUILayout.LabelField($"已选 {checkedCount} / {entries.Count}");
            EditorGUILayout.EndHorizontal();

            // Q6 决策：原地改 + 备份提示 —— 警告区复用 ShapeKeyExpressionsMenuGenerator 的深色小单元格面板
            DrawWarningArea();

            EditorGUI.BeginDisabledGroup(!CanConvert);
            if (GUILayout.Button("转换选中材质（可 Undo）", ConverterStyles.BigButton, GUILayout.Height(32)))
                convertRequested = true;
            EditorGUI.EndDisabledGroup();

            if (!string.IsNullOrEmpty(summaryMessage))
                EditorGUILayout.HelpBox(summaryMessage, MessageType.None);
        }

        // ---------- 警告区 ----------

        void DrawWarningArea()
        {
            var ctx = new WarningPanelContext
            {
                DangerTitle = "不可逆操作",
                DangerNote = "建议先备份工程，再点下方转换按钮。",
            };
            ctx.DangerItems.Add("转换是原地修改材质资产，只能靠 Ctrl+Z 回滚，没有其他还原手段。");
            ctx.DangerItems.Add("重启 Unity 后 Undo 记录清空，将无法再 Ctrl+Z。");
            if (settings.cleanOrphanProperties || settings.cleanResidualKeywords)
                ctx.DangerItems.Add("「清理残留」已开启：旧 shader 的孤儿属性与 keyword 会被永久删除，转回 Standard 也不会恢复。");
            if (scope == ScanScope.WholeProject)
                ctx.DangerItems.Add("当前扫描范围是「整个项目」：请逐项核对，取消勾选这次不需要转换的材质。");
            int sharedChecked = entries.Count(e => e.convert && e.sharedCount > 1);
            if (sharedChecked > 0)
                ctx.DangerItems.Add($"{sharedChecked} 个已勾选材质被多个 Renderer 共用，转换会影响所有引用它的物体。");

            ctx.WarnTitle = "提示";
            ctx.WarnItems.Add("描边宽度按面板设置全局写入；眼睛、牙齿、指甲等小件若不该有描边，请取消勾选或转后单独把宽度改 0。");
            ctx.WarnItems.Add("Cutout / Fade / Transparent（头发、衣摆等常见部件）转换后渲染语义有变化，列表状态列有 ⚠ 标记。");
            ctx.WarnItems.Add("想先试效果：只勾一个材质再转换，转换后可整体 Ctrl+Z 回滚。");

            WarningPanel.Draw(ctx);
        }

        string DescribeScope()
        {
            switch (scope)
            {
                case ScanScope.SelectionObjects: return "扫描范围：选中物体";
                case ScanScope.SelectionAssets:  return "扫描范围：选中材质";
                default:                         return "扫描范围：整个项目（影响面最大）";
            }
        }

        // ---------- 设置区 ----------

        void DrawSettingsArea()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            // 标题 + 配置名 + 三个按钮
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("转换设置", EditorStyles.boldLabel, GUILayout.Width(64));
            EditorGUILayout.LabelField("配置名", GUILayout.Width(44));
            settings.profileName = EditorGUILayout.TextField(settings.profileName, GUILayout.Width(110));
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("导出配置…", GUILayout.Width(82))) DoExport();
            if (GUILayout.Button("导入配置…", GUILayout.Width(82))) DoImport();
            if (GUILayout.Button("重置", GUILayout.Width(48))) DoReset();
            EditorGUILayout.EndHorizontal();

            DrawPipelineRow();

            switch (settings.targetPipeline)
            {
                case "liltoon":
                    DrawLilToonGroup();
                    DrawCommonGroup();
                    break;

                case "poiyomi":
                    DrawPoiyomiGroup();
                    DrawCommonGroup();
                    break;

                case "standard":
                    EditorGUILayout.HelpBox(
                        "目标管线是 Unity 内置 Standard。它没有描边 / 阴影色 / MatCap / 边缘光，这些模块会被丢弃并写进报告。",
                        MessageType.Warning);
                    DrawCommonGroup();
                    break;

                default:
                    DrawOutlineGroup();
                    DrawShadeGroup();
                    DrawHighGroup();
                    DrawRimGroup();
                    DrawMatCapGroup();
                    DrawMiscGroup();
                    break;
            }

            EditorGUILayout.EndVertical();
        }

        void DrawPipelineRow()
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("目标管线", GUILayout.Width(56));

            int idx = PipelineRegistry.IndexOf(settings.targetPipeline);
            int newIdx = EditorGUILayout.Popup(idx, PipelineRegistry.DisplayNames, GUILayout.Width(140));
            var chosen = PipelineRegistry.Pipelines[newIdx];
            if (chosen.Id != settings.targetPipeline)
            {
                settings.targetPipeline = chosen.Id;
                SettingsIO.SaveToPrefs(settings);
                Rescan();
            }

            bool installed = PipelineRegistry.IsInstalled(chosen);
            EditorGUILayout.LabelField(
                installed ? "✔ 已检测到" : "✘ 未检测到（先导入该 shader）",
                installed ? ConverterStyles.StatusGood : ConverterStyles.StatusBad,
                GUILayout.Width(160));

            GUILayout.FlexibleSpace();
            settings.alphaPolicy = EditorGUILayout.Popup("透明处理", settings.alphaPolicy,
                new[] { "按源自动", "强制 Opaque", "强制 Cutout" }, GUILayout.Width(120));
            EditorGUILayout.EndHorizontal();
        }

        void DrawLilToonGroup()
        {
            showLilToon = EditorGUILayout.Foldout(showLilToon, "lilToon 参数", true);
            if (!showLilToon) return;

            EditorGUI.indentLevel++;
            settings.lilToonOutlineEnabled = EditorGUILayout.Toggle("启用描边", settings.lilToonOutlineEnabled);

            using (new EditorGUI.DisabledScope(!settings.lilToonOutlineEnabled))
            {
                // lilToon 的描边宽度是 0–1，和 UTS2 的 0–100 不是一个量纲，不能照抄
                settings.lilToonOutlineWidth = EditorGUILayout.Slider("描边宽度（0–1）", settings.lilToonOutlineWidth, 0f, 1f);
                settings.lilToonOutlineColor = EditorGUILayout.ColorField("描边颜色", settings.lilToonOutlineColor);
            }

            settings.lilToonShadowColor  = EditorGUILayout.ColorField("阴影色（ShadowColor）", settings.lilToonShadowColor);
            settings.lilToonShadowBorder = EditorGUILayout.Slider("阴影分界（ShadowBorder）", settings.lilToonShadowBorder, 0f, 1f);
            settings.lilToonShadowBlur   = EditorGUILayout.Slider("阴影柔化（ShadowBlur）", settings.lilToonShadowBlur, 0f, 1f);
            settings.lilToonCull = EditorGUILayout.Popup("剔除模式（Cull）",
                settings.lilToonCull, new[] { "OFF（双面）", "FRONT", "BACK" });

            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(16f);
            if (GUILayout.Button("细描边 (0.05)", EditorStyles.miniButton, GUILayout.Width(110)))
            {
                settings.lilToonOutlineEnabled = true;
                settings.lilToonOutlineWidth = 0.05f;
            }
            if (GUILayout.Button("默认 (0.08)", EditorStyles.miniButton, GUILayout.Width(100)))
            {
                settings.lilToonOutlineEnabled = true;
                settings.lilToonOutlineWidth = 0.08f;
            }
            if (GUILayout.Button("无描边", EditorStyles.miniButton, GUILayout.Width(70)))
            {
                settings.lilToonOutlineEnabled = false;
            }
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            EditorGUI.indentLevel--;
        }

        void DrawPoiyomiGroup()
        {
            showPoiyomi = EditorGUILayout.Foldout(showPoiyomi, "Poiyomi 参数", true);
            if (!showPoiyomi) return;

            EditorGUI.indentLevel++;
            settings.poiyomiOutlineEnabled = EditorGUILayout.Toggle("启用描边", settings.poiyomiOutlineEnabled);

            using (new EditorGUI.DisabledScope(!settings.poiyomiOutlineEnabled))
            {
                settings.poiyomiOutlineWidth = EditorGUILayout.FloatField("描边宽度（_LineWidth）", settings.poiyomiOutlineWidth);
                settings.poiyomiOutlineColor = EditorGUILayout.ColorField("描边颜色（_LineColor）", settings.poiyomiOutlineColor);
            }

            settings.poiyomiShadowColor = EditorGUILayout.ColorField("阴影色（ShadowColor）", settings.poiyomiShadowColor);
            settings.poiyomiCull = EditorGUILayout.Popup("剔除模式（_Cull）",
                settings.poiyomiCull, new[] { "OFF（双面）", "FRONT", "BACK" });
            EditorGUI.indentLevel--;
        }

        /// <summary>非 UTS2 目标时显示的公共区：继承 + 清理。</summary>
        void DrawCommonGroup()
        {
            showCommon = EditorGUILayout.Foldout(showCommon, "继承 / 清理", true);
            if (!showCommon) return;

            EditorGUI.indentLevel++;
            settings.inheritNormalMap = EditorGUILayout.Toggle("继承法线贴图", settings.inheritNormalMap);
            settings.inheritEmission  = EditorGUILayout.Toggle("继承发光（Emission）", settings.inheritEmission);
            EditorGUILayout.Space(2f);
            settings.cleanOrphanProperties = EditorGUILayout.Toggle("清理源 shader 的孤儿属性", settings.cleanOrphanProperties);
            settings.cleanResidualKeywords = EditorGUILayout.Toggle("清理残留 keyword", settings.cleanResidualKeywords);
            EditorGUI.indentLevel--;
        }

        void DrawOutlineGroup()
        {
            showOutline = EditorGUILayout.Foldout(showOutline, "描边", true);
            if (!showOutline) return;

            EditorGUI.indentLevel++;
            settings.outlineEnabled = EditorGUILayout.Toggle("启用描边", settings.outlineEnabled);

            using (new EditorGUI.DisabledScope(!settings.outlineEnabled))
            {
                settings.outlineWidth   = EditorGUILayout.FloatField("描边宽度", settings.outlineWidth);
                settings.outlineColor   = EditorGUILayout.ColorField("描边颜色", settings.outlineColor);
                settings.outlineOffsetZ = EditorGUILayout.FloatField("Z 偏移（Offset_Z）", settings.outlineOffsetZ);
                settings.blendBaseColorToOutline =
                    EditorGUILayout.Toggle("混合基础色（Is_BlendBaseColor）", settings.blendBaseColorToOutline);
                settings.outlineMode = EditorGUILayout.Popup("描边模式",
                    settings.outlineMode, new[] { "NML（法线外扩）", "POS（位置图）" });
            }

            // 快捷预设
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(16f);
            if (GUILayout.Button("无描边 (0)", EditorStyles.miniButton, GUILayout.Width(90)))
            {
                settings.outlineEnabled = false;
                settings.outlineWidth = 0f;
            }
            if (GUILayout.Button("细 (3)", EditorStyles.miniButton, GUILayout.Width(70)))
            {
                settings.outlineEnabled = true;
                settings.outlineWidth = 3f;
            }
            if (GUILayout.Button("默认 (8)", EditorStyles.miniButton, GUILayout.Width(76)))
            {
                settings.outlineEnabled = true;
                settings.outlineWidth = 8f;
            }
            if (GUILayout.Button("Base.mat (8 / 13.76)", EditorStyles.miniButton, GUILayout.Width(150)))
            {
                settings.outlineEnabled = true;
                settings.outlineWidth = 8f;
                settings.outlineOffsetZ = 13.76f;
            }
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            EditorGUI.indentLevel--;
        }

        void DrawShadeGroup()
        {
            showShade = EditorGUILayout.Foldout(showShade, "阴影 / 明暗", true);
            if (!showShade) return;

            EditorGUI.indentLevel++;

            settings.shadeMapMode = EditorGUILayout.Popup("ShadeMap 方式", settings.shadeMapMode,
                new[] { "塞贴图（与现有材质一致）", "开跟随开关（Use_BaseAs1st）" });

            settings.firstShadeColor  = EditorGUILayout.ColorField("1st 阴影色", settings.firstShadeColor);
            settings.secondShadeColor = EditorGUILayout.ColorField("2nd 阴影色", settings.secondShadeColor);

            settings.baseColorStep     = EditorGUILayout.Slider("亮暗分界（BaseColor_Step）", settings.baseColorStep, 0f, 1f);
            settings.baseShadeFeather  = EditorGUILayout.Slider("分界柔化（BaseShade_Feather）", settings.baseShadeFeather, 0.0001f, 1f);
            settings.shadeColorStep    = EditorGUILayout.Slider("ShadeColor_Step", settings.shadeColorStep, 0f, 1f);
            settings.firstShadeStep    = EditorGUILayout.Slider("1st 分界（1st_ShadeColor_Step）", settings.firstShadeStep, 0f, 1f);
            settings.firstShadeFeather = EditorGUILayout.Slider("1st 柔化（1st_ShadeColor_Feather）", settings.firstShadeFeather, 0.0001f, 1f);
            settings.secondShadeStep   = EditorGUILayout.Slider("2nd 分界（2nd_ShadeColor_Step）", settings.secondShadeStep, 0f, 1f);
            settings.secondShadeFeather = EditorGUILayout.Slider("2nd 柔化（2nd_ShadeColor_Feather）", settings.secondShadeFeather, 0.0001f, 1f);
            settings.shades1st2ndFeather = EditorGUILayout.Slider("1st/2nd 交接柔化", settings.shades1st2ndFeather, 0.0001f, 1f);

            // 快捷：现有 8 个材质都是纯白
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(16f);
            if (GUILayout.Button("阴影=纯白（同现有材质）", EditorStyles.miniButton, GUILayout.Width(184)))
                settings.firstShadeColor = new Color(1f, 1f, 1f, 1f);
            if (GUILayout.Button("阴影加深（0.8 灰）", EditorStyles.miniButton, GUILayout.Width(150)))
                settings.firstShadeColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            EditorGUI.indentLevel--;
        }

        void DrawHighGroup()
        {
            showHigh = EditorGUILayout.Foldout(showHigh, "高光", true);
            if (!showHigh) return;

            EditorGUI.indentLevel++;
            settings.highColorEnabled = EditorGUILayout.Toggle("启用高光", settings.highColorEnabled);

            using (new EditorGUI.DisabledScope(!settings.highColorEnabled))
            {
                settings.highColor      = EditorGUILayout.ColorField("高光颜色", settings.highColor);
                settings.highColorPower = EditorGUILayout.Slider("高光强度（HighColor_Power）", settings.highColorPower, 0f, 1f);
                settings.specularHighColor =
                    EditorGUILayout.Toggle("镜面形状（Is_SpecularToHighColor）", settings.specularHighColor);
            }
            EditorGUI.indentLevel--;
        }

        void DrawRimGroup()
        {
            showRim = EditorGUILayout.Foldout(showRim, "边缘光", true);
            if (!showRim) return;

            EditorGUI.indentLevel++;
            settings.rimLightEnabled = EditorGUILayout.Toggle("启用边缘光", settings.rimLightEnabled);

            using (new EditorGUI.DisabledScope(!settings.rimLightEnabled))
            {
                settings.rimLightColor      = EditorGUILayout.ColorField("边缘光颜色", settings.rimLightColor);
                settings.rimLightPower      = EditorGUILayout.Slider("强度（RimLight_Power）", settings.rimLightPower, 0f, 1f);
                settings.rimLightInsideMask = EditorGUILayout.Slider("内部遮罩（InsideMask）", settings.rimLightInsideMask, 0.0001f, 1f);
            }
            EditorGUI.indentLevel--;
        }

        void DrawMatCapGroup()
        {
            showMatCap = EditorGUILayout.Foldout(showMatCap, "MatCap", true);
            if (!showMatCap) return;

            EditorGUI.indentLevel++;
            settings.matCapEnabled = EditorGUILayout.Toggle("启用 MatCap", settings.matCapEnabled);

            using (new EditorGUI.DisabledScope(!settings.matCapEnabled))
            {
                settings.matCapColor = EditorGUILayout.ColorField("MatCap 颜色", settings.matCapColor);
                settings.blendAddToMatCap =
                    EditorGUILayout.Toggle("叠加混合（Is_BlendAddToMatCap）", settings.blendAddToMatCap);
            }
            EditorGUI.indentLevel--;
        }

        void DrawMiscGroup()
        {
            showMisc = EditorGUILayout.Foldout(showMisc, "渲染 / 继承 / 清理", true);
            if (!showMisc) return;

            EditorGUI.indentLevel++;

            settings.cullMode = EditorGUILayout.Popup("剔除模式（CullMode）",
                settings.cullMode, new[] { "OFF（双面）", "FRONT", "BACK" });
            settings.filterLightColor = EditorGUILayout.Toggle("场景灯过滤（HiCut_Filter）", settings.filterLightColor);
            settings.unlitIntensity   = EditorGUILayout.Slider("Unlit_Intensity", settings.unlitIntensity, 0.001f, 4f);

            EditorGUILayout.Space(2f);
            settings.inheritNormalMap = EditorGUILayout.Toggle("继承法线贴图（并开 Is_NormalMapToBase）", settings.inheritNormalMap);
            settings.inheritEmission  = EditorGUILayout.Toggle("继承发光（Emission）", settings.inheritEmission);

            EditorGUILayout.Space(2f);
            settings.cleanOrphanProperties = EditorGUILayout.Toggle("清理 Standard 孤儿属性", settings.cleanOrphanProperties);
            settings.cleanResidualKeywords = EditorGUILayout.Toggle("清理残留 keyword", settings.cleanResidualKeywords);

            EditorGUI.indentLevel--;
        }

        // ---------- 模板材质（填充来源） ----------

        void DrawTemplateField()
        {
            bool uts2Target = settings.targetPipeline == "uts2";

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("模板材质", GUILayout.Width(56));

            using (new EditorGUI.DisabledScope(!uts2Target))
            {
                templateMaterial = (Material)EditorGUILayout.ObjectField(
                    templateMaterial, typeof(Material), false, GUILayout.Width(210));

                if (!uts2Target)
                    EditorGUILayout.LabelField("只有目标管线是 UTS2 时才能填充", ConverterStyles.StatusNormal);
                else if (TemplateLoader.IsUsable(templateMaterial, out var msg))
                    EditorGUILayout.LabelField(msg, ConverterStyles.StatusGood);
                else
                    EditorGUILayout.LabelField(msg, ConverterStyles.StatusNormal);

                using (new EditorGUI.DisabledScope(templateMaterial == null))
                {
                    if (GUILayout.Button("从该材质填充设置", GUILayout.Width(130))) DoFillFromTemplate();
                }
            }

            EditorGUILayout.EndHorizontal();
        }

        void DoFillFromTemplate()
        {
            if (!TemplateLoader.IsUsable(templateMaterial, out var why))
            {
                summaryMessage = why;
                return;
            }

            int n = TemplateLoader.FillFrom(templateMaterial, settings);
            SettingsIO.SaveToPrefs(settings);
            summaryMessage = $"已从「{templateMaterial.name}」填充 {n} 项设置";
            Debug.Log("[UTS2Converter] " + summaryMessage);
            Repaint();
        }

        // ---------- 配置导入导出 ----------

        void DoExport()
        {
            settings.Clamp();

            if (SettingsIO.Export(settings, out var msg, out bool cancelled))
            {
                SettingsIO.SaveToPrefs(settings);
                summaryMessage = msg;
            }
            else
            {
                summaryMessage = msg;
                if (!cancelled) EditorUtility.DisplayDialog("导出配置", msg, "知道了");
            }
            Repaint();
        }

        void DoImport()
        {
            if (SettingsIO.Import(out var imported, out var msg, out bool cancelled))
            {
                settings = imported;
                SettingsIO.SaveToPrefs(settings);
                summaryMessage = msg;
            }
            else
            {
                summaryMessage = msg;
                if (!cancelled) EditorUtility.DisplayDialog("导入配置", msg, "知道了");
            }
            Repaint();
        }

        void DoReset()
        {
            if (!EditorUtility.DisplayDialog("重置设置",
                "把所有参数恢复成出厂默认？\n（不影响已经转换过的材质）", "重置", "取消"))
                return;

            settings.ResetToDefault();
            SettingsIO.SaveToPrefs(settings);
            summaryMessage = "设置已重置为默认值";
            Repaint();
        }

        // ---------- 列表 ----------

        void DrawHeaderRow()
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(16);
            GUILayout.Label(new GUIContent("材质名"), GUILayout.Width(180));
            GUILayout.Label(new GUIContent("当前 Shader"), GUILayout.Width(230));
            GUILayout.Label(new GUIContent("源管线"), GUILayout.Width(80));
            GUILayout.Label(new GUIContent("模式"), GUILayout.Width(90));
            GUILayout.Label(new GUIContent("共用"), GUILayout.Width(56));
            GUILayout.Label(new GUIContent("状态"));
            EditorGUILayout.EndHorizontal();
        }

        void DrawRow(MaterialEntry e)
        {
            var style = e.statusStyle != null ? e.statusStyle : ConverterStyles.StatusNormal;

            EditorGUILayout.BeginHorizontal();
            bool on = EditorGUILayout.Toggle(e.convert && e.convertable, GUILayout.Width(16));
            e.convert = on && e.convertable;   // 状态不允许转的项勾不上（避免带进确认窗）
            GUILayout.Label(new GUIContent(e.DisplayName, e.material != null ? AssetDatabase.GetAssetPath(e.material) : ""), GUILayout.Width(180));
            GUILayout.Label(new GUIContent(e.ShaderShortName, e.material != null && e.material.shader != null ? e.material.shader.name : ""), GUILayout.Width(230));
            GUILayout.Label(e.pipelineName, GUILayout.Width(80));
            GUILayout.Label(e.stateText, GUILayout.Width(90));
            GUILayout.Label(e.sharedCount > 0 ? $"{e.sharedCount} 处" : "—", GUILayout.Width(56));
            GUILayout.Label(e.status, style);
            EditorGUILayout.EndHorizontal();
        }

        void SetAll(bool on)
        {
            foreach (var e in entries)
                e.convert = on && e.convertable;   // 只勾能转的
        }

        // ---------- 批量转换 ----------

        void ConvertSelected()
        {
            if (this == null) return;   // 排队到 delayCall 期间窗口被关掉了

            var targets = entries.Where(e => e.convert && e.convertable && e.material != null).ToList();
            if (targets.Count == 0)
            {
                summaryMessage = "没有勾选任何材质。";
                Repaint();
                return;
            }

            settings.Clamp();   // 防御：手改过 json 或极端滑条值

            // 破坏性操作确认弹窗（三步解锁：勾选已读 → 手打「转换」→ 长按 2.0 秒）。
            // 原地覆盖做好的材质破坏性大，防呆必须保留；Q7 的共用材质提醒并进弹窗的清单里。
            var confirmCtx = new ConvertConfirmContext
            {
                Count = targets.Count,
                ScopeText = DescribeScope(),
            };
            foreach (var e in targets) confirmCtx.Items.Add(e.DisplayName);
            confirmCtx.DangerItems.Add("转换是原地修改材质资产，只能靠 Ctrl+Z 回滚。");
            confirmCtx.DangerItems.Add("重启 Unity 后 Undo 记录清空，将无法再 Ctrl+Z。");
            if (scope == ScanScope.WholeProject)
                confirmCtx.DangerItems.Add("本次扫描范围是「整个项目」：请再次核对清单，只保留确实要改的材质。");
            if (settings.cleanOrphanProperties || settings.cleanResidualKeywords)
                confirmCtx.DangerItems.Add("「清理残留」已开启：旧 shader 的孤儿属性与 keyword 会被永久删除。");
            int shared = targets.Count(e => e.sharedCount > 1);
            if (shared > 0)
                confirmCtx.DangerItems.Add($"{shared} 个勾选材质被多个 Renderer 共用，转换会影响所有引用它的物体。");
            confirmCtx.WarnItems.Add("描边宽度按面板设置全局写入；眼睛、牙齿、指甲等小件若不该有描边，请取消勾选或转后单独设 0。");
            confirmCtx.WarnItems.Add("Cutout / Fade / Transparent 转换后渲染语义有变化。");

            if (!ConvertConfirmWindow.Prompt(confirmCtx))
            {
                summaryMessage = "已取消：未转换任何材质。";
                Repaint();
                return;
            }

            // Undo 分组：一次 Ctrl+Z 整体回滚
            var targetPipeline = PipelineRegistry.Get(settings.targetPipeline);
            string targetLabel = targetPipeline != null ? targetPipeline.DisplayName : settings.targetPipeline;

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName($"{targetLabel} 转换 x{targets.Count}");

            int ok = 0, fail = 0, skip = 0;
            try
            {
                bool single = targets.Count == 1;
                for (int i = 0; i < targets.Count; i++)
                {
                    var e = targets[i];
                    if (!single)   // 单材质不弹进度条，避免一闪而过
                        EditorUtility.DisplayProgressBar(
                            $"转换到 {targetLabel}",
                            $"{e.DisplayName}（{i + 1}/{targets.Count}）",
                            (float)i / targets.Count);

                    try
                    {
                        var report = Converter.Convert(e.material, settings, saveAssets: false);
                        if (report.success) ok++;
                        else if (report.skipped) skip++;
                        else fail++;
                    }
                    catch (Exception ex)
                    {
                        fail++;
                        Debug.LogError($"[UTS2Converter] 转换「{e.DisplayName}」时发生异常：{ex}", e.material);
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                Undo.IncrementCurrentGroup();
                AssetDatabase.SaveAssets();   // 批量只在最后统一落盘一次；即使某个材质异常，也保存已成功的修改。
                SettingsIO.SaveToPrefs(settings);
            }

            summaryMessage = $"批量转换完成（目标 {targetLabel}）：成功 {ok}，失败 {fail}，跳过 {skip}。（配置：{settings.profileName}）";
            Debug.Log($"[MaterialPipeline] 批量转换结束：目标 {targetLabel}，共 {targets.Count} 个，成功 {ok}，失败 {fail}，跳过 {skip}；配置「{settings.profileName}」");
            Rescan();
        }
    }

    /// <summary>窗口列表里的一行：材质 + 勾选 + 扫描状态。</summary>
    public class MaterialEntry
    {
        public Material material;
        public bool convert = true;
        public bool convertable = true;
        public int sharedCount = -1;   // -1 = 未统计（只有“选中物体”范围才统计，Q7 决策）
        public string status = "";
        public string pipelineName = "";
        public string stateText = "";
        public GUIStyle statusStyle;

        public string DisplayName => material != null ? material.name : "(空)";

        /// <summary>列表显示用的 shader 短名（去掉 UTS2 公共前缀）。</summary>
        public string ShaderShortName
        {
            get
            {
                if (material == null || material.shader == null) return "—";
                const string prefix = "UnityChanToonShader/";
                var name = material.shader.name;
                return name.StartsWith(prefix) ? name.Substring(prefix.Length) : name;
            }
        }
    }

    /// <summary>EditorWindow 用到的 GUIStyle，首次使用时初始化。</summary>
    // 注意：这里只用 EditorStyles 派生样式，不碰 GUI.skin——
    // GUI.skin 只能在 OnGUI 内访问，而本类可能在 OnEnable 阶段就被初始化。
    public static class ConverterStyles
    {
        public static GUIStyle Header;
        public static GUIStyle BigButton;
        public static GUIStyle StatusNormal;
        public static GUIStyle StatusWarn;
        public static GUIStyle StatusGood;
        public static GUIStyle StatusBad;

        static bool ready;

        public static void Init()
        {
            if (ready) return;
            ready = true;

            Header = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 16,
                margin = new RectOffset(0, 0, 4, 8),
            };

            BigButton = new GUIStyle(EditorStyles.miniButton)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                padding = new RectOffset(0, 0, 6, 6),
            };

            StatusNormal = new GUIStyle(EditorStyles.label);
            StatusWarn   = new GUIStyle(EditorStyles.label) { normal = { textColor = new Color(0.85f, 0.55f, 0.10f) } };
            StatusGood   = new GUIStyle(EditorStyles.label) { normal = { textColor = new Color(0.25f, 0.60f, 0.30f) } };
            StatusBad    = new GUIStyle(EditorStyles.label) { normal = { textColor = new Color(0.80f, 0.20f, 0.20f) } };
        }
    }
}