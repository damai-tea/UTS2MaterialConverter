// UTS2 材质转换器 · 配置文件导入导出 + 编辑器内自动记忆
// 导出：完整 json（缩进排版，可直接用记事本改）
// 导入：任何键缺失都会被填成默认值，数值越界会被 Clamp 拉回合法范围，脏文件不会把材质写坏
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace UTS2MaterialConverter
{
    /// <summary>设置的持久化：文件读写 + EditorPrefs 记忆。</summary>
    public static class SettingsIO
    {
        const string PrefsKey = "UTS2MaterialConverter.Settings.v1";
        const string DefaultFileName = "UTS2Converter_配置.json";

        /// <summary>序列化成 json（缩进 + 不转义中文，方便手改）。</summary>
        public static string ToJson(ConverterSettings s)
        {
            return JsonUtility.ToJson(s ?? new ConverterSettings(), true);
        }

        /// <summary>解析 json 文本。失败时 error 里是给人看的原因。</summary>
        public static bool TryParse(string json, out ConverterSettings settings, out string error)
        {
            settings = null;
            error = null;

            if (string.IsNullOrEmpty(json) || json.Trim().Length == 0)
            {
                error = "文件内容为空";
                return false;
            }

            if (!json.TrimStart().StartsWith("{", StringComparison.Ordinal))
            {
                error = "不是 JSON 配置文件（开头不是 {）";
                return false;
            }

            if (!LooksLikeConverterConfig(json))
            {
                error = "不是 UTS2 材质转换器的 JSON 配置文件";
                return false;
            }

            try
            {
                var parsed = JsonUtility.FromJson<ConverterSettings>(json);
                if (parsed == null)
                {
                    error = "内容无法解析（可能不是本插件导出的文件）";
                    return false;
                }

                if (parsed.schemaVersion <= 0) parsed.schemaVersion = 1;
                if (parsed.schemaVersion > ConverterSettings.CurrentSchema)
                {
                    Debug.LogWarning(
                        $"[UTS2Converter] 配置版本 {parsed.schemaVersion} 高于当前插件支持的 " +
                        $"{ConverterSettings.CurrentSchema}，缺失字段将使用默认值。");
                }

                parsed.Clamp();   // 脏值/越界值一律拉回合法范围
                settings = parsed;
                return true;
            }
            catch (Exception e)
            {
                error = "解析失败：" + e.Message;
                return false;
            }
        }

        static bool LooksLikeConverterConfig(string json)
        {
            // JsonUtility 会把任意 JSON 中不认识的字段全部忽略；用一个稳定字段避免误导入别的 JSON。
            return json.IndexOf("\"schemaVersion\"", StringComparison.Ordinal) >= 0
                || json.IndexOf("\"outlineWidth\"", StringComparison.Ordinal) >= 0
                || json.IndexOf("\"firstShadeColor\"", StringComparison.Ordinal) >= 0;
        }

        /// <summary>弹出保存面板并写文件。cancelled = 用户点了取消。</summary>
        public static bool Export(ConverterSettings s, out string message, out bool cancelled)
        {
            message = null;
            cancelled = false;

            string path = EditorUtility.SaveFilePanel(
                "导出 UTS2 转换器配置", "", DefaultFileName, "json");

            // SaveFilePanel 不自动补扩展名，用户手输文件名时兜底
            if (!string.IsNullOrEmpty(path) && !path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                path += ".json";

            if (string.IsNullOrEmpty(path))
            {
                cancelled = true;
                message = "已取消导出";
                return false;
            }

            try
            {
                File.WriteAllText(path, ToJson(s), new UTF8Encoding(false));
                message = "配置已导出：" + path;
                Debug.Log("[UTS2Converter] " + message);
                return true;
            }
            catch (Exception e)
            {
                message = "导出失败：" + e.Message;
                Debug.LogWarning("[UTS2Converter] " + message);
                return false;
            }
        }

        /// <summary>弹出打开面板并读文件。cancelled = 用户点了取消。</summary>
        public static bool Import(out ConverterSettings settings, out string message, out bool cancelled)
        {
            settings = null;
            message = null;
            cancelled = false;

            string path = EditorUtility.OpenFilePanel("导入 UTS2 转换器配置", "", "json");

            if (string.IsNullOrEmpty(path))
            {
                cancelled = true;
                message = "已取消导入";
                return false;
            }

            string json;
            try
            {
                json = File.ReadAllText(path);
            }
            catch (Exception e)
            {
                message = "读文件失败：" + e.Message;
                Debug.LogWarning("[UTS2Converter] " + message);
                return false;
            }

            if (!TryParse(json, out var parsed, out var error))
            {
                message = "导入失败：" + error + "（" + path + "）";
                Debug.LogWarning("[UTS2Converter] " + message);
                return false;
            }

            settings = parsed;
            message = "已导入配置「" + parsed.profileName + "」：" + path;
            Debug.Log("[UTS2Converter] " + message);
            return true;
        }

        // ---------- EditorPrefs 记忆（关窗、重启 Unity 都不丢） ----------

        public static void SaveToPrefs(ConverterSettings s)
        {
            if (s == null) return;
            EditorPrefs.SetString(PrefsKey, ToJson(s));
        }

        public static ConverterSettings LoadFromPrefs()
        {
            string json = EditorPrefs.GetString(PrefsKey, string.Empty);
            if (string.IsNullOrEmpty(json)) return new ConverterSettings();

            if (TryParse(json, out var s, out _)) return s;

            Debug.LogWarning("[UTS2Converter] 记住的设置读不出来，已回到默认值");
            return new ConverterSettings();
        }
    }
}