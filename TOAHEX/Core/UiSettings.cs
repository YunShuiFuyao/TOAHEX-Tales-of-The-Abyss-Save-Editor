using System;
using System.IO;
using System.Text;

namespace TOAHEX
{
    /// <summary>
    /// 界面实验开关（读写 Dictory/ui_settings.txt 持久化；文件缺失时全部为默认关闭）。
    /// compact_resize=1：允许窗口缩到 640×480 并启用紧凑翻页布局。
    /// </summary>
    public static class UiSettings
    {
        public const int CompactMinClientW = 640;
        public const int CompactMinClientH = 480;

        public static bool CompactResizeEnabled { get; private set; }

        private static string FilePath
        {
            get
            {
                string dir = null;
                try { dir = Lang.DictoryPath; } catch { }
                if (string.IsNullOrEmpty(dir))
                    dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Lang.FolderName);
                return Path.Combine(dir, "ui_settings.txt");
            }
        }

        public static void Load()
        {
            CompactResizeEnabled = false;
            try
            {
                string p = FilePath;
                if (!File.Exists(p)) return;
                foreach (string raw in File.ReadAllLines(p, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line[0] == '#' || line[0] == ';') continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim();
                    string v = line.Substring(eq + 1).Trim();
                    if (string.Equals(k, "compact_resize", StringComparison.OrdinalIgnoreCase))
                        CompactResizeEnabled = v == "1" || string.Equals(v, "true", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch { CompactResizeEnabled = false; }
        }

        public static void Save()
        {
            try
            {
                string p = FilePath;
                string dir = Path.GetDirectoryName(p);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                var sb = new StringBuilder();
                sb.AppendLine("# TOAHEX 界面选项（删除本文件可恢复默认）");
                sb.AppendLine("compact_resize=" + (CompactResizeEnabled ? "1" : "0"));
                File.WriteAllText(p, sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }

        public static void SetCompactResizeEnabled(bool on)
        {
            if (CompactResizeEnabled == on) return;
            CompactResizeEnabled = on;
            Save();
        }
    }
}
