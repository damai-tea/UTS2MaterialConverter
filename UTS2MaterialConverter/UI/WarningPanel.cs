// ============================================================================
//  WarningPanel.cs
//  警告区（复用自 ShapeKeyExpressionsMenuGenerator 的「已有资产冲突」弹窗）：
//    · 危险项（红）/ 提示项（琥珀）分组，各封装成深色小单元格面板
//    · 条目超过 8 个自动折叠，可展开 / 收起
//    · 面板底色与边框由 MakeBorderTex 程序化生成，不依赖外部贴图与字体
//  本工具里用在转换按钮上方，集中提示破坏性操作（Q6 决策：原地改 + 备份提示）。
// ============================================================================

using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

namespace UTS2MaterialConverter
{
    /// <summary>警告区内容模型：危险项（红）+ 提示项（琥珀）。</summary>
    public class WarningPanelContext
    {
        public string DangerTitle = "不可逆操作";
        public string DangerNote = "";
        public readonly List<string> DangerItems = new List<string>();

        public string WarnTitle = "提示";
        public string WarnNote = "";
        public readonly List<string> WarnItems = new List<string>();
    }

    /// <summary>把警告内容画成深色小单元格面板（样式与 ShapeKeyExpressionsMenuGenerator 的冲突弹窗一致）。</summary>
    public static class WarningPanel
    {
        private static GUIStyle _panelRed, _panelAmber, _panelDark;
        private static GUIStyle _rich, _richHeavy;
        private static bool _expandRed, _expandAmber;

        private const int FoldLimit = 8;

        // 供确认弹窗（ConvertConfirmWindow）复用同一套样式，避免两处各画一遍
        public static GUIStyle PanelRed   { get { EnsureStyles(); return _panelRed; } }
        public static GUIStyle PanelAmber { get { EnsureStyles(); return _panelAmber; } }
        public static GUIStyle PanelDark  { get { EnsureStyles(); return _panelDark; } }
        public static GUIStyle Rich       { get { EnsureStyles(); return _rich; } }
        public static GUIStyle RichHeavy  { get { EnsureStyles(); return _richHeavy; } }

        /// <summary>画一列条目小单元格（超出 8 个自动折叠），供警告区与确认弹窗共用。</summary>
        public static void DrawItems(List<string> items, Color color, ref bool expand)
        {
            DrawList(items, color, ref expand);
        }

        public static void Draw(WarningPanelContext ctx)
        {
            if (ctx == null) return;
            EnsureStyles();

            if (ctx.DangerItems.Count > 0)
            {
                GUILayout.BeginVertical(_panelRed);
                GUILayout.Label(
                    $"<size=13><b><color=#FF6B60>{ctx.DangerTitle}（{ctx.DangerItems.Count}）</color></b></size>", _richHeavy);
                if (!string.IsNullOrEmpty(ctx.DangerNote))
                    GUILayout.Label($"<size=12><color=#C9A3A3>{ctx.DangerNote}</color></size>", _rich);
                GUILayout.Space(2f);
                DrawList(ctx.DangerItems, new Color(0.95f, 0.62f, 0.6f, 1f), ref _expandRed);
                GUILayout.EndVertical();
            }

            if (ctx.WarnItems.Count > 0)
            {
                GUILayout.BeginVertical(_panelAmber);
                GUILayout.Label(
                    $"<size=13><b><color=#FFC46B>{ctx.WarnTitle}（{ctx.WarnItems.Count}）</color></b></size>", _richHeavy);
                if (!string.IsNullOrEmpty(ctx.WarnNote))
                    GUILayout.Label($"<size=12><color=#E4CDA6>{ctx.WarnNote}</color></size>", _rich);
                GUILayout.Space(2f);
                DrawList(ctx.WarnItems, new Color(1f, 0.82f, 0.55f, 1f), ref _expandAmber);
                GUILayout.EndVertical();
            }

            if (ctx.DangerItems.Count == 0 && ctx.WarnItems.Count == 0)
            {
                GUILayout.BeginVertical(_panelDark);
                GUILayout.Label("<size=12><color=#C9C9C9>本次没有需要特别警告的内容。</color></size>", _rich);
                GUILayout.EndVertical();
            }
        }

        private static void DrawList(List<string> items, Color color, ref bool expand)
        {
            int limit = expand ? items.Count : Mathf.Min(items.Count, FoldLimit);
            string hex = ColorUtility.ToHtmlStringRGB(color);
            for (int i = 0; i < limit; i++)
                GUILayout.Label($"<size=12><color=#{hex}>  ▪ {items[i]}</color></size>", _rich);
            if (items.Count > FoldLimit)
            {
                if (GUILayout.Button(expand ? "收起" : $"展开其余 {items.Count - FoldLimit} 项", EditorStyles.miniButton))
                    expand = !expand;
            }
        }

        private static void EnsureStyles()
        {
            if (_rich != null) return;

            _rich = new GUIStyle(EditorStyles.label)
            {
                richText = true,
                wordWrap = true,
                fontSize = 12,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 2, 2)
            };
            _rich.normal.textColor = new Color(0.88f, 0.83f, 0.83f, 1f);

            _richHeavy = new GUIStyle(_rich) { fontStyle = FontStyle.Bold, margin = new RectOffset(0, 0, 0, 0) };
            _richHeavy.normal.textColor = _rich.normal.textColor;

            // 三块面板配色沿用旧插件（红=危险、琥珀=提示、深灰=占位）
            _panelRed = MakePanel(new Color(0.16f, 0.03f, 0.035f, 0.96f), new Color(0.85f, 0.16f, 0.14f, 0.9f), 12);
            _panelAmber = MakePanel(new Color(0.13f, 0.09f, 0.03f, 0.96f), new Color(0.85f, 0.6f, 0.18f, 0.9f), 12);
            _panelDark = MakePanel(new Color(0.09f, 0.08f, 0.08f, 0.96f), new Color(0.3f, 0.27f, 0.27f, 0.9f), 12);
        }

        private static GUIStyle MakePanel(Color fill, Color border, int padding)
        {
            var st = new GUIStyle(GUIStyle.none);
            st.normal.background = MakeBorderTex(fill, border);
            st.border = new RectOffset(5, 5, 5, 5);
            st.padding = new RectOffset(padding, padding, padding, padding);
            st.margin = new RectOffset(0, 0, 4, 4);
            return st;
        }

        private static Texture2D MakeBorderTex(Color fill, Color border)
        {
            const int s = 12;
            var t = new Texture2D(s, s, TextureFormat.RGBA32, false);
            var px = new Color32[s * s];
            Color32 f = fill, b = border;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                    px[y * s + x] = (x == 0 || y == 0 || x == s - 1 || y == s - 1) ? b : f;
            t.SetPixels32(px);
            t.Apply();
            t.filterMode = FilterMode.Point;
            t.wrapMode = TextureWrapMode.Clamp;
            t.hideFlags = HideFlags.HideAndDontSave;
            return t;
        }
    }
}
