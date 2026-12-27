// ============================================================================
//  ConvertConfirmWindow.cs
//  批量转换前的确认弹窗（复用 ShapeKeyExpressionsMenuGenerator 冲突弹窗的
//  「三步解锁」机制：① 勾选已读 ② 手打关键字 ③ 长按确认）。
//  视觉冲击弱化：去掉旧弹窗的全屏横幅 / 警戒条纹 / 暗角 / 闪烁红字，
//  用琥珀色标题 + WarningPanel 的深色小单元格面板；但三步解锁完整保留——
//  转换是原地覆盖材质资产，误触会覆盖做好的材质，必须防呆。
//  关闭窗口 / Esc = 取消，不会转换任何材质。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UTS2MaterialConverter
{
    /// <summary>确认弹窗的内容模型。</summary>
    public class ConvertConfirmContext
    {
        public int Count = 1;                                   // 将转换的材质数
        public string ScopeText = "";                           // 扫描范围一句话说明
        public readonly List<string> Items = new List<string>();       // 本次将转换的材质名单
        public readonly List<string> DangerItems = new List<string>(); // 红框：不可逆操作
        public readonly List<string> WarnItems = new List<string>();   // 琥珀框：提示
        public string RequiredWord = "转换";
        public float HoldSeconds = 2.0f;
    }

    public class ConvertConfirmWindow : EditorWindow
    {
        ConvertConfirmContext ctx;
        bool confirmed;
        bool closeRequested;

        bool ack;
        string typed = "";
        bool holding;
        float hold;
        double holdStart;

        Vector2 scroll;
        bool expandItems, expandDanger, expandWarn;

        GUIStyle _btnLabel;

        /// <summary>弹模态窗，返回 true 才执行转换。</summary>
        public static bool Prompt(ConvertConfirmContext c)
        {
            var w = CreateInstance<ConvertConfirmWindow>();
            w.ctx = c ?? new ConvertConfirmContext();
            w.titleContent = new GUIContent("转换确认");

            // 以主窗口为锚点居中；窗口大小克制，不做全屏铺开
            EditorWindow anchor = EditorWindow.focusedWindow;
            Rect a = anchor != null ? anchor.position : new Rect(0f, 0f, 900f, 700f);
            float wW = Mathf.Clamp(a.width - 160f, 520f, 660f);
            float wH = Mathf.Clamp(a.height - 60f, 560f, 860f);
            w.minSize = new Vector2(480f, 480f);
            w.position = new Rect(a.x + (a.width - wW) * 0.5f, a.y + (a.height - wH) * 0.5f, wW, wH);
            w.ShowModalUtility();
            return w.confirmed;
        }

        void OnEnable()  { EditorApplication.update += Tick; }
        void OnDisable() { EditorApplication.update -= Tick; }

        // 真正关窗放在 update 回调里，不在 OnGUI 中间关——
        // 否则 GUILayout 组栈会被打断，出现「弹窗关了但主窗口点不动」。
        void Tick()
        {
            if (closeRequested)
            {
                closeRequested = false;
                Close();
            }
        }

        void RequestClose(bool result)
        {
            confirmed = result;
            closeRequested = true;
        }

        void OnGUI()
        {
            try
            {
                OnGUICore();

                // 兜底关闭：ShowModalUtility 的模态循环不一定 tick EditorApplication.update，
                // 只靠 Tick 有可能关不掉窗口。这里在本次布局全部结束（组栈已平衡）后再关。
                if (closeRequested)
                {
                    closeRequested = false;
                    Close();
                    GUIUtility.ExitGUI();
                }
            }
            catch (ExitGUIException)
            {
                throw;
            }
            catch (Exception ex)
            {
                // 弹窗里任何意外都按「取消」处理：宁可不转换，也不能带着半截状态往下走
                Debug.LogException(ex);
                closeRequested = false;
                Close();
                GUIUtility.ExitGUI();
            }
        }

        void OnGUICore()
        {
            if (ctx == null) ctx = new ConvertConfirmContext();

            // Esc = 取消（与关窗同义，不转换任何材质）
            var ev = Event.current;
            if (ev.type == EventType.KeyDown && ev.keyCode == KeyCode.Escape)
            {
                ev.Use();
                RequestClose(false);
                return;
            }

            if (_btnLabel == null)
            {
                _btnLabel = new GUIStyle(EditorStyles.boldLabel)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 13,
                    wordWrap = true
                };
            }

            scroll = EditorGUILayout.BeginScrollView(scroll);
            GUILayout.Space(12f);

            // 标题：琥珀色（旧弹窗用紧急红，这里刻意弱化冲击力）
            GUILayout.Label(
                $"<size=17><b><color=#FFC46B>确认转换 {ctx.Count} 个材质？</color></b></size>", WarningPanel.RichHeavy);
            GUILayout.Space(4f);
            GUILayout.Label(
                "<size=12><color=#C9B9B9>转换是原地覆盖材质资产。先读完下面三条清单，再决定要不要执行。</color></size>",
                WarningPanel.Rich);
            if (!string.IsNullOrEmpty(ctx.ScopeText))
                GUILayout.Label($"<size=12><color=#C9B9B9>{ctx.ScopeText}</color></size>", WarningPanel.Rich);
            GUILayout.Space(8f);

            if (ctx.Items.Count > 0)
            {
                GUILayout.BeginVertical(WarningPanel.PanelDark);
                GUILayout.Label($"<size=13><b><color=#C9C9C9>本次将转换（{ctx.Items.Count}）</color></b></size>", WarningPanel.RichHeavy);
                GUILayout.Space(2f);
                WarningPanel.DrawItems(ctx.Items, new Color(0.78f, 0.78f, 0.82f, 1f), ref expandItems);
                GUILayout.EndVertical();
            }

            if (ctx.DangerItems.Count > 0)
            {
                GUILayout.BeginVertical(WarningPanel.PanelRed);
                GUILayout.Label($"<size=13><b><color=#FF6B60>不可逆操作（{ctx.DangerItems.Count}）</color></b></size>", WarningPanel.RichHeavy);
                GUILayout.Space(2f);
                WarningPanel.DrawItems(ctx.DangerItems, new Color(0.95f, 0.62f, 0.6f, 1f), ref expandDanger);
                GUILayout.EndVertical();
            }

            if (ctx.WarnItems.Count > 0)
            {
                GUILayout.BeginVertical(WarningPanel.PanelAmber);
                GUILayout.Label($"<size=13><b><color=#FFC46B>提示（{ctx.WarnItems.Count}）</color></b></size>", WarningPanel.RichHeavy);
                GUILayout.Space(2f);
                WarningPanel.DrawItems(ctx.WarnItems, new Color(1f, 0.82f, 0.55f, 1f), ref expandWarn);
                GUILayout.EndVertical();
            }

            GUILayout.Space(14f);

            // ── 三步解锁（顺序：勾选 → 手打关键字 → 长按）──
            string requiredWord = string.IsNullOrEmpty(ctx.RequiredWord) ? "转换" : ctx.RequiredWord;
            bool wordOk = string.Equals((typed ?? "").Trim(), requiredWord, StringComparison.Ordinal);
            bool unlocked = ack && wordOk;

            GUILayout.Label("<size=14><b><color=#E8DCC8>要真正执行，必须依次完成这三步</color></b></size>", WarningPanel.RichHeavy);
            GUILayout.Space(8f);

            GUILayout.Label("<size=13><color=#FFFFFF>① 我已阅读并理解后果</color></size>", WarningPanel.RichHeavy);
            ack = EditorGUILayout.ToggleLeft("  我确认：看清了上面的后果，愿意继续", ack);
            GUILayout.Space(10f);

            GUILayout.Label($"<size=13><color=#FFFFFF>② 手打关键字 <color=#FFC46B>「{requiredWord}」</color></color></size>", WarningPanel.RichHeavy);
            typed = EditorGUILayout.TextField(typed ?? "");
            GUILayout.Label(
                wordOk
                    ? "<size=12><color=#7EDC8A>● 关键字正确</color></size>"
                    : $"<size=12><color=#A09191>关键字必须输入「{requiredWord}」（复制粘贴也算）</color></size>",
                WarningPanel.Rich);
            GUILayout.Space(10f);

            GUILayout.Label($"<size=13><color=#FFFFFF>③ 按住 {ctx.HoldSeconds:0.0} 秒不松手</color></size>", WarningPanel.RichHeavy);
            DrawHoldButton(unlocked);
            GUILayout.Space(8f);
            GUILayout.Label(
                $"<size=12><color=#A09191>完成度 {(ack ? 1 : 0) + (wordOk ? 1 : 0)}/2（长按按钮算第三步）· 关闭窗口 = 取消，不会执行任何操作</color></size>",
                WarningPanel.Rich);

            GUILayout.Space(14f);
            GUILayout.EndScrollView();

            if (GUILayout.Button("取消（不会转换任何材质）", GUILayout.Height(36f)))
                RequestClose(false);
            GUILayout.Space(8f);
        }

        // 长按确认：用绝对时间戳判定，不依赖「这一帧有没有重绘」。
        // 即使模态窗口在按住期间一帧都不刷新，松手时按真实时长结算也能通过。
        void DrawHoldButton(bool unlocked)
        {
            string label = unlocked ? $"按住 {ctx.HoldSeconds:0.0} 秒：确认转换" : "未完成前两步，确认键锁定";

            var rect = GUILayoutUtility.GetRect(new GUIContent(label), _btnLabel,
                GUILayout.Height(56f), GUILayout.ExpandWidth(true));

            double now = EditorApplication.timeSinceStartup;

            EditorGUI.DrawRect(rect, unlocked
                ? new Color(0.24f, 0.13f, 0.03f, 1f)
                : new Color(0.10f, 0.08f, 0.08f, 1f));

            DrawBorder(rect, unlocked
                ? new Color(0.9f, 0.62f, 0.25f, 1f)
                : new Color(0.3f, 0.22f, 0.22f, 1f), 2f);

            if (!unlocked)
            {
                holding = false;
                hold = 0f;
                GUI.Label(rect, label, _btnLabel);
                return;
            }

            var e = Event.current;

            if (e.type == EventType.MouseDown && rect.Contains(e.mousePosition))
            {
                holding = true;
                holdStart = now;
                hold = 0f;
                e.Use();
            }

            if (holding)
            {
                hold = (float)(now - holdStart);

                if (e.type == EventType.MouseUp)
                {
                    // 松手结算：只按真实按住时长算，中途没重绘、松手时鼠标飘出去都不影响
                    if (hold >= ctx.HoldSeconds)
                        RequestClose(true);
                    holding = false;
                    hold = 0f;
                }
                else if (hold >= ctx.HoldSeconds && !Input.GetMouseButton(0))
                {
                    // 够时长但鼠标还按着时先不关：窗口在按住状态下被销毁，
                    // Unity 会把这个「热控件」留在已死的窗口上，下层窗口就收不到鼠标事件了
                    RequestClose(true);
                }
                else
                {
                    Repaint();
                }
            }

            float p = Mathf.Clamp01(hold / Mathf.Max(0.1f, ctx.HoldSeconds));
            if (holding && p > 0f)
            {
                EditorGUI.DrawRect(new Rect(rect.x + 2f, rect.y + 2f,
                    (rect.width - 4f) * p, rect.height - 4f),
                    new Color(0.95f, 0.55f, 0.18f, 0.5f));
            }

            GUI.Label(rect, holding
                ? $"别松手… {Mathf.Clamp(hold, 0f, ctx.HoldSeconds):0.0}s"
                : label, _btnLabel);
        }

        static void DrawBorder(Rect r, Color c, float w)
        {
            EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, w), c);
            EditorGUI.DrawRect(new Rect(r.x, r.yMax - w, r.width, w), c);
            EditorGUI.DrawRect(new Rect(r.x, r.y, w, r.height), c);
            EditorGUI.DrawRect(new Rect(r.xMax - w, r.y, w, r.height), c);
        }
    }
}
