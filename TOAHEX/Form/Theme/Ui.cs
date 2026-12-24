using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace TOAHEX
{
    /// <summary>
    /// 深绿主题（redesign-v4）设计令牌与绘制助手。
    /// 所有尺寸以 96DPI 为基准，布局代码统一用 Ui.S(px) 缩放。
    /// </summary>
    internal static class Ui
    {
        // ---------- 缩放 ----------
        public static float Scale = 1f;
        public static int S(float v) { return (int)Math.Round(v * Scale); }
        public static float SF(float v) { return v * Scale; }

        // ---------- 颜色令牌（与 UI-Prototype/redesign-v4/render.html 一致） ----------
        public static readonly Color Paper = Hex("#E9E6DF");
        public static readonly Color Card = Hex("#FFFFFF");
        public static readonly Color Card2 = Hex("#FAF8F2");
        public static readonly Color Line = Hex("#E6E1D4");
        public static readonly Color Line2 = Hex("#F0ECE2");
        public static readonly Color Line3 = Hex("#EFEADD");
        public static readonly Color RowLine = Hex("#F3EFE6");
        public static readonly Color Ink = Hex("#16211D");
        public static readonly Color Ink2 = Hex("#5E6B64");
        public static readonly Color Ink3 = Hex("#8C9791");
        public static readonly Color Label = Hex("#64716A");
        public static readonly Color Faint = Hex("#88948E");
        public static readonly Color Faint2 = Hex("#93A09A");
        public static readonly Color Faint3 = Hex("#8F9C96");

        public static readonly Color Pine950 = Hex("#0B1F1A");
        public static readonly Color Pine900 = Hex("#10271F");
        public static readonly Color Pine800 = Hex("#173A2E");
        public static readonly Color Pine700 = Hex("#1C5B45");
        public static readonly Color Accent = Hex("#1F7557");
        public static readonly Color AccentHover = Hex("#268B68");
        public static readonly Color AccentDown = Hex("#175B44");
        public static readonly Color Primary = Hex("#1C5B45");
        public static readonly Color PrimaryHover = Hex("#236B52");
        public static readonly Color PrimaryDown = Hex("#124434");
        public static readonly Color Mint = Hex("#DCEFE5");
        public static readonly Color MintText = Hex("#1B6A51");
        public static readonly Color MintChip = Hex("#DFF0E7");
        public static readonly Color MintChipText = Hex("#1B6A52");
        public static readonly Color Valid = Hex("#1B6B4E");
        public static readonly Color ValidSoft = Hex("#E1F1E7");
        // 校验待定：缓冲已修改但未保存，Save() 会重算校验和，此时不应报「校验失败」
        public static readonly Color Pending = Hex("#9A6A16");
        public static readonly Color PendingSoft = Hex("#FBF1DC");
        public static readonly Color SwitchOn = Hex("#23805F");
        public static readonly Color SwitchOff = Hex("#D6D2C8");
        public static readonly Color SwitchKnob = Color.White;

        public static readonly Color Blue = Hex("#3F6BC9");
        public static readonly Color Gold = Hex("#D99A1F");
        public static readonly Color Leaf = Hex("#3E9C72");
        public static readonly Color PineData = Hex("#1D4438");
        public static readonly Color Danger = Hex("#D9534F");
        public static readonly Color DangerSoft = Hex("#FDECEA");
        public static readonly Color DangerText = Hex("#B3261E");

        // 顶栏
        public static readonly Color TopStart = Hex("#0D1F1A");
        public static readonly Color TopMid = Hex("#142F26");
        public static readonly Color TopEnd = Hex("#1A3B30");
        public static readonly Color TopBtnText = Hex("#D4E1D7");
        public static readonly Color NavInactive = Hex("#B6C9BD");
        public static readonly Color NavActiveText = Hex("#F7F2E4");
        public static readonly Color BrandSub = Hex("#8FA99B");
        public static readonly Color BrandTagBg = Hex("#EBE4D2");
        public static readonly Color BrandTagFg = Hex("#153F33");
        public static readonly Color LoadChipText = Hex("#C8D9CD");
        public static readonly Color LoadDot = Hex("#4FD69B");
        public static readonly Color LoadDotDirty = Hex("#F2B33D");
        public static readonly Color LoadDotNone = Hex("#7C8D82");
        public static readonly Color SaveBtnText = Hex("#F8F4E7");

        // 输入 / chip / 控件
        public static readonly Color InputBorder = Hex("#E1DCCF");
        public static readonly Color InputDisabledBg = Hex("#F4F1E9");
        public static readonly Color DisabledText = Hex("#A6A29A");
        public static readonly Color ChipLeadBg = Hex("#1C5B45");
        public static readonly Color ChipLeadFg = Hex("#F7F3E7");
        public static readonly Color ChipDarkBg = Hex("#17362D");
        public static readonly Color ChipPlainBg = Hex("#EDF0EC");
        public static readonly Color ChipPlainFg = Hex("#46544D");
        public static readonly Color ChipMutedBg = Hex("#F0F0EE");
        public static readonly Color ChipMutedFg = Hex("#76827B");

        // 状态条
        public static readonly Color StatusBg = Hex("#E4E1D9");
        public static readonly Color StatusLine = Hex("#D8D4C9");
        public static readonly Color StatusText = Hex("#5C6862");
        public static readonly Color StatusStrong = Hex("#22302A");
        public static readonly Color PlatChipBg = Hex("#D9EBE1");
        public static readonly Color PlatChipFg = Hex("#1B5B46");

        public static Color Hex(string hex)
        {
            hex = hex.TrimStart('#');
            int r = Convert.ToInt32(hex.Substring(0, 2), 16);
            int g = Convert.ToInt32(hex.Substring(2, 2), 16);
            int b = Convert.ToInt32(hex.Substring(4, 2), 16);
            return Color.FromArgb(r, g, b);
        }

        public static Color Alpha(Color c, int a) { return Color.FromArgb(a, c.R, c.G, c.B); }

        public static Color Blend(Color a, Color b, float t)
        {
            return Color.FromArgb(
                (int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        // ---------- 字体 ----------
        private static readonly Dictionary<string, Font> _fonts = new Dictionary<string, Font>();
        private static string _cjkFamily;
        private static string _latinFamily;

        private static void ResolveFamilies()
        {
            if (_cjkFamily != null) return;
            _cjkFamily = PickFamily("Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Segoe UI");
            _latinFamily = PickFamily("Segoe UI", "Microsoft YaHei UI", "Microsoft YaHei", "Arial");
        }

        private static string PickFamily(params string[] candidates)
        {
            try
            {
                using (var installed = new InstalledFontCollection())
                {
                    var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var f in installed.Families) names.Add(f.Name);
                    foreach (var c in candidates)
                        if (names.Contains(c)) return c;
                }
            }
            catch { }
            return candidates[0];
        }

        /// <summary>像素字号字体（96DPI 基准 × Scale）。latin=true 用 Segoe UI（数字/英文）。</summary>
        public static Font Font(float px, bool bold = false, bool latin = false)
        {
            ResolveFamilies();
            float size = Math.Max(6f, px * Scale);
            string key = (latin ? "L" : "C") + (bold ? "B" : "R") + size.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            Font f;
            if (_fonts.TryGetValue(key, out f)) return f;
            f = new Font(latin ? _latinFamily : _cjkFamily, size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
            _fonts[key] = f;
            return f;
        }

        /// <summary>缩放变化后仅清空缓存（不可 Dispose：旧字体仍被已创建的控件引用，Dispose 会引发“参数无效”异常）。</summary>
        public static void ResetFontCache()
        {
            _fonts.Clear();
            _textWidthCache.Clear();
        }

        /// <summary>在创建任何控件之前按屏幕 DPI 初始化缩放（96DPI=1.0）。</summary>
        public static void InitDpi()
        {
            try
            {
                using (var g = Graphics.FromHwnd(IntPtr.Zero))
                    Scale = Math.Max(1f, g.DpiX / 96f);
            }
            catch { Scale = 1f; }
            // DEBUG：允许模拟高 DPI（如 TOAHEX_DPI=1.6）复现缩放相关的裁字问题
            string dbg = Environment.GetEnvironmentVariable("TOAHEX_DPI");
            float ov;
            if (!string.IsNullOrEmpty(dbg) && float.TryParse(dbg,
                    System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out ov)
                && ov > 0.5f && ov < 4f) Scale = ov;
        }

        // ---------- 路径 / 填充 ----------
        public static GraphicsPath Round(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
            if (d <= 0.5f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRound(Graphics g, RectangleF r, float radius, Color color)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            using (var p = Round(r, radius))
            using (var b = new SolidBrush(color))
                g.FillPath(b, p);
        }

        public static void DrawRound(Graphics g, RectangleF r, float radius, Color color, float width = 1f)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            float inset = width / 2f;
            var rr = RectangleF.Inflate(r, -inset, -inset);
            using (var p = Round(rr, Math.Max(0, radius - inset)))
            using (var pen = new Pen(color, width))
                g.DrawPath(pen, p);
        }

        public static void FillRoundGradient(Graphics g, RectangleF r, float radius, Color c1, Color c2, float angleDeg)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            using (var p = Round(r, radius))
            using (var b = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), c1, c2, angleDeg))
                g.FillPath(b, p);
        }

        public static void FillRect(Graphics g, RectangleF r, Color c)
        {
            using (var b = new SolidBrush(c)) g.FillRectangle(b, r);
        }

        public static void FillEllipse(Graphics g, RectangleF r, Color c)
        {
            using (var b = new SolidBrush(c)) g.FillEllipse(b, r);
        }

        public static void DrawEllipse(Graphics g, RectangleF r, Color c, float width)
        {
            using (var pen = new Pen(c, width)) g.DrawEllipse(pen, r);
        }

        public static void VLine(Graphics g, float x, float y1, float y2, Color c)
        {
            using (var pen = new Pen(c, 1f)) g.DrawLine(pen, x, y1, x, y2);
        }

        public static void HLine(Graphics g, float x1, float x2, float y, Color c)
        {
            using (var pen = new Pen(c, 1f)) g.DrawLine(pen, x1, y, x2, y);
        }

        // ---------- 文本 ----------
        public const TextFormatFlags LeftMid = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
        public const TextFormatFlags LeftTop = TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
        public const TextFormatFlags CenterMid = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
        public const TextFormatFlags RightMid = TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

        public static void DrawText(Graphics g, string text, Font font, Color color, RectangleF rect, TextFormatFlags flags)
        {
            if (string.IsNullOrEmpty(text)) return;
            TextRenderer.DrawText(g, text, font, Rectangle.Round(rect), color, flags);
        }

        public static void DrawTextEllipsis(Graphics g, string text, Font font, Color color, RectangleF rect, TextFormatFlags flags)
        {
            if (string.IsNullOrEmpty(text)) return;
            TextRenderer.DrawText(g, text, font, Rectangle.Round(rect), color, flags | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private static readonly Dictionary<string, int> _textWidthCache = new Dictionary<string, int>(StringComparer.Ordinal);

        public static Size Measure(string text, Font font)
        {
            if (string.IsNullOrEmpty(text)) return Size.Empty;
            return TextRenderer.MeasureText(text, font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }

        /// <summary>按给定宽度折行后的文本高度（与 Label 默认 GDI 折行一致）。</summary>
        public static int TextHeightWrapped(string text, Font font, int width)
        {
            if (string.IsNullOrEmpty(text) || font == null || width <= 0) return 0;
            return TextRenderer.MeasureText(text, font, new Size(width, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Height;
        }

        public static int TextWidth(string text, Font font)
        {
            if (string.IsNullOrEmpty(text) || font == null) return 0;
            // 布局（尤其窗口缩放/最大化动画逐帧重排）会反复测同一文本，缓存宽度显著加快重排
            string key = font.GetHashCode().ToString("X8") + ":" + text;
            int w;
            if (_textWidthCache.TryGetValue(key, out w)) return w;
            w = Measure(text, font).Width;
            if (_textWidthCache.Count > 4096) _textWidthCache.Clear();
            _textWidthCache[key] = w;
            return w;
        }

        // ---------- 常用复合绘制 ----------
        /// <summary>圆角 chip；返回占用宽度。</summary>
        public static int DrawChip(Graphics g, string text, Font font, RectangleF origin, Color bg, Color fg, float height = 21f, float padX = 8f, float radius = 6f, float leftTopY = -1f)
        {
            float w = Math.Max(height, TextWidth(text, font) + padX * 2f);
            var r = new RectangleF(origin.X, leftTopY < 0 ? origin.Y : leftTopY, w, height);
            FillRound(g, r, radius, bg);
            var tr = new RectangleF(r.X, r.Y + (r.Height - font.GetHeight(g)) / 2f - SF(0.5f), r.Width, r.Height);
            DrawText(g, text, font, fg, tr, CenterMid);
            return (int)Math.Ceiling(w);
        }

        /// <summary>头像圆形裁剪绘制（按尺寸缓存缩放位图）。path 为 null 时画占位底色。</summary>
        public static void DrawAvatar(Graphics g, RectangleF rect, Image img, Color? ring, float ringWidth, Color? back = null)
        {
            var clip = rect;
            if (ring.HasValue && ringWidth > 0)
            {
                float rw = SF(ringWidth);
                FillEllipse(g, rect, ring.Value);
                clip = RectangleF.Inflate(rect, -rw, -rw);
            }
            using (var gp = new GraphicsPath())
            {
                gp.AddEllipse(clip);
                var state = g.Save();
                g.SetClip(gp);
                if (img != null)
                {
                    // 居中偏上裁切（头肩像）
                    int tw = Math.Max(1, (int)Math.Ceiling(clip.Width));
                    int th = Math.Max(1, (int)Math.Ceiling(clip.Height));
                    var key = img.GetHashCode() + ":" + tw + "x" + th;
                    Bitmap bmp = _avatarCache.TryGetValue(key, out var cached) ? cached : null;
                    if (bmp == null)
                    {
                        bmp = new Bitmap(tw, th);
                        using (var gg = Graphics.FromImage(bmp))
                        {
                            gg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            gg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            gg.Clear(back ?? Hex("#E9E2D2"));
                            // source crop: 3:4 原图 → 取中上区域
                            float sw = img.Width, sh = img.Height;
                            float cropH = sw * (float)th / tw * 1.12f;
                            if (cropH > sh) cropH = sh;
                            float srcY = Math.Max(0, (sh - cropH) * 0.10f);
                            float cropW = cropH * tw / th;
                            if (cropW > sw) { cropW = sw; cropH = cropW * th / tw; }
                            float srcX = (sw - cropW) / 2f;
                            gg.DrawImage(img, new RectangleF(0, 0, tw, th), new RectangleF(srcX, srcY, cropW, cropH), GraphicsUnit.Pixel);
                        }
                        _avatarCache[key] = bmp;
                    }
                    g.DrawImage(bmp, clip.X, clip.Y, clip.Width, clip.Height);
                }
                else
                {
                    FillEllipse(g, clip, back ?? Hex("#E9E2D2"));
                }
                g.Restore(state);
            }
        }

        private static readonly Dictionary<string, Bitmap> _avatarCache = new Dictionary<string, Bitmap>();

        public static void ClearAvatarCache()
        {
            foreach (var b in _avatarCache.Values) { try { b.Dispose(); } catch { } }
            _avatarCache.Clear();
        }

        /// <summary>字体是否偏拉丁（用于自动选择字体族）。</summary>
        public static bool LooksLatin(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (char c in s) if (c > 127) return false;
            return true;
        }
    }

    /// <summary>矢量图标（路径数据与 UI-Prototype/redesign-v4/render.html 的 symbol 同源，24×24 坐标系）。</summary>
    internal static class UiIcon
    {
        private static readonly Dictionary<string, string> Data = new Dictionary<string, string>
        {
            {"check","M 4.50 12.50 L 9.50 17.50 L 19.50 6.50"},
            {"cross","M 6.00 6.00 L 18.00 18.00 M 18.00 6.00 L 6.00 18.00"},
            {"search","M 4.00 10.50 C 4.00 6.91 6.91 4.00 10.50 4.00 C 14.09 4.00 17.00 6.91 17.00 10.50 C 17.00 14.09 14.09 17.00 10.50 17.00 C 6.91 17.00 4.00 14.09 4.00 10.50 Z M 15.40 15.40 L 20.00 20.00"},
            {"folder","M 3.00 7.50 C 3.00 6.12 4.12 5.00 5.50 5.00 L 9.00 5.00 L 11.00 7.20 L 18.50 7.20 C 19.88 7.20 21.00 8.32 21.00 9.70 L 21.00 17.50 C 21.00 18.88 19.88 20.00 18.50 20.00 L 5.50 20.00 C 4.12 20.00 3.00 18.88 3.00 17.50 Z"},
            {"save","M 5.00 3.50 L 15.50 3.50 L 19.50 7.50 L 19.50 20.00 L 5.00 20.00 Z M 8.00 3.50 L 8.00 9.00 L 15.00 9.00 L 15.00 3.50 M 8.00 20.00 L 8.00 14.50 L 16.00 14.50 L 16.00 20.00"},
            {"chev","M 6.00 9.00 L 12.00 15.00 L 18.00 9.00"},
            // 三个小圆点已从 SVG <circle> 转成贝塞尔路径（圆半径 2）
            {"tools","M 15.50 4.00 C 16.60 4.00 17.50 4.90 17.50 6.00 C 17.50 7.10 16.60 8.00 15.50 8.00 C 14.40 8.00 13.50 7.10 13.50 6.00 C 13.50 4.90 14.40 4.00 15.50 4.00 Z M 8.50 10.00 C 9.60 10.00 10.50 10.90 10.50 12.00 C 10.50 13.10 9.60 14.00 8.50 14.00 C 7.40 14.00 6.50 13.10 6.50 12.00 C 6.50 10.90 7.40 10.00 8.50 10.00 Z M 12.50 16.00 C 13.60 16.00 14.50 16.90 14.50 18.00 C 14.50 19.10 13.60 20.00 12.50 20.00 C 11.40 20.00 10.50 19.10 10.50 18.00 C 10.50 16.90 11.40 16.00 12.50 16.00 Z M 4.00 6.00 L 13.00 6.00 M 18.00 6.00 L 20.00 6.00 M 4.00 12.00 L 6.00 12.00 M 11.00 12.00 L 20.00 12.00 M 4.00 18.00 L 10.00 18.00 M 15.00 18.00 L 20.00 18.00"},
            {"globe","M 12.00 3.50 C 7.31 3.50 3.50 7.31 3.50 12.00 C 3.50 16.69 7.31 20.50 12.00 20.50 C 16.69 20.50 20.50 16.69 20.50 12.00 C 20.50 7.31 16.69 3.50 12.00 3.50 Z M 3.50 12.00 L 20.50 12.00 M 12.00 3.50 C 15.00 6.00 15.50 18.00 12.00 20.50 M 12.00 3.50 C 9.00 6.00 8.50 18.00 12.00 20.50"},
            {"sword","M 20.50 3.50 L 20.50 8.70 L 11.20 18.00 L 9.00 15.80 L 18.30 6.50 Z M 6.60 12.40 L 11.60 17.40 M 4.00 20.00 L 7.30 19.00 L 8.40 15.70"},
            {"shield","M 12.00 3.20 L 19.00 5.70 L 19.00 11.20 C 19.00 15.30 16.20 18.70 12.00 20.40 C 7.80 18.70 5.00 15.30 5.00 11.20 L 5.00 5.70 Z M 9.00 11.80 L 11.20 14.00 L 15.20 9.60"},
            // SVG 里的 <circle cx=12 cy=14.3 r=5.2> 必须转成路径，否则只剩 "^" 箭头
            {"ring","M 12.00 9.10 C 14.87 9.10 17.20 11.43 17.20 14.30 C 17.20 17.17 14.87 19.50 12.00 19.50 C 9.13 19.50 6.80 17.17 6.80 14.30 C 6.80 11.43 9.13 9.10 12.00 9.10 Z M 9.30 9.50 L 12.00 4.60 L 14.70 9.50 M 10.40 5.70 L 13.60 5.70"},
            {"boot","M 8.50 3.50 L 8.50 12.70 L 5.30 16.80 L 5.30 20.00 L 16.20 20.00 C 18.02 20.00 19.50 18.52 19.50 16.70 L 19.50 15.50 C 19.50 13.80 18.40 12.90 16.70 12.40 L 11.80 11.00 L 11.80 3.50 Z M 5.30 17.20 L 19.50 17.20"},
            // SVG <circle cx=12 cy=12 r=8>
            {"orb","M 12.00 4.00 C 16.42 4.00 20.00 7.58 20.00 12.00 C 20.00 16.42 16.42 20.00 12.00 20.00 C 7.58 20.00 4.00 16.42 4.00 12.00 C 4.00 7.58 7.58 4.00 12.00 4.00 Z M 12.00 4.00 C 14.70 6.30 14.70 17.70 12.00 20.00 M 4.70 9.40 L 19.30 9.40 M 4.70 14.60 L 19.30 14.60"},
            // SVG <circle cx=12 cy=12 r=8.5> + <circle cx=12 cy=7.9 r=.7>
            {"info","M 12.00 3.50 C 16.69 3.50 20.50 7.31 20.50 12.00 C 20.50 16.69 16.69 20.50 12.00 20.50 C 7.31 20.50 3.50 16.69 3.50 12.00 C 3.50 7.31 7.31 3.50 12.00 3.50 Z M 12.00 11.00 L 12.00 16.00 M 12.00 7.20 C 12.39 7.20 12.70 7.51 12.70 7.90 C 12.70 8.29 12.39 8.60 12.00 8.60 C 11.61 8.60 11.30 8.29 11.30 7.90 C 11.30 7.51 11.61 7.20 12.00 7.20 Z"},
            {"step","M 7.00 10.60 L 12.00 6.60 L 17.00 10.60 M 7.00 13.40 L 12.00 17.40 L 17.00 13.40"},
            {"book","M 4.50 5.50 C 6.90 4.70 9.50 4.70 12.00 6.40 C 14.50 4.70 17.10 4.70 19.50 5.50 L 19.50 17.70 C 17.10 16.90 14.50 16.90 12.00 18.60 C 9.50 16.90 6.90 16.90 4.50 17.70 Z M 12.00 6.40 L 12.00 18.60"},
            // 4 个圆角方块（原为空串 → 道具图鉴全开磁贴无图标）
            {"grid","M 5.60 4.00 L 9.40 4.00 Q 11.00 4.00 11.00 5.60 L 11.00 9.40 Q 11.00 11.00 9.40 11.00 L 5.60 11.00 Q 4.00 11.00 4.00 9.40 L 4.00 5.60 Q 4.00 4.00 5.60 4.00 Z M 14.60 4.00 L 18.40 4.00 Q 20.00 4.00 20.00 5.60 L 20.00 9.40 Q 20.00 11.00 18.40 11.00 L 14.60 11.00 Q 13.00 11.00 13.00 9.40 L 13.00 5.60 Q 13.00 4.00 14.60 4.00 Z M 5.60 13.00 L 9.40 13.00 Q 11.00 13.00 11.00 14.60 L 11.00 18.40 Q 11.00 20.00 9.40 20.00 L 5.60 20.00 Q 4.00 20.00 4.00 18.40 L 4.00 14.60 Q 4.00 13.00 5.60 13.00 Z M 14.60 13.00 L 18.40 13.00 Q 20.00 13.00 20.00 14.60 L 20.00 18.40 Q 20.00 20.00 18.40 20.00 L 14.60 20.00 Q 13.00 20.00 13.00 18.40 L 13.00 14.60 Q 13.00 13.00 14.60 13.00 Z"},
            {"star","M 12.00 3.60 L 14.60 8.90 L 20.50 9.80 L 16.20 13.90 L 17.20 19.70 L 12.00 17.00 L 6.80 19.70 L 7.80 13.90 L 3.50 9.80 L 9.40 8.90 Z"},
            // SVG <circle cx=12 cy=9.5 r=5.5>
            {"medal","M 12.00 4.00 C 15.04 4.00 17.50 6.46 17.50 9.50 C 17.50 12.54 15.04 15.00 12.00 15.00 C 8.96 15.00 6.50 12.54 6.50 9.50 C 6.50 6.46 8.96 4.00 12.00 4.00 Z M 8.60 14.30 L 7.00 21.00 L 12.00 18.40 L 17.00 21.00 L 15.40 14.30"},
            {"bolt","M 13.00 3.50 L 5.50 13.50 L 11.00 13.50 L 10.00 20.50 L 18.00 10.00 L 12.50 10.00 Z"},
            {"hex","M 12.00 3.20 L 19.30 7.40 L 19.30 16.60 L 12.00 20.80 L 4.70 16.60 L 4.70 7.40 Z M 12.00 8.00 L 15.30 9.90 L 15.30 14.10 L 12.00 16.00 L 8.70 14.10 L 8.70 9.90 Z"},
            {"bowl","M 4.50 11.50 L 19.50 11.50 C 19.50 15.64 16.14 19.00 12.00 19.00 C 7.86 19.00 4.50 15.64 4.50 11.50 Z M 9.00 8.00 C 9.00 6.40 10.50 6.00 10.50 4.40 M 13.50 8.00 C 13.50 6.40 15.00 6.00 15.00 4.40"},
            {"box","M 4.00 8.00 L 12.00 4.00 L 20.00 8.00 L 20.00 16.00 L 12.00 20.00 L 4.00 16.00 Z M 4.00 8.00 L 12.00 12.00 L 20.00 8.00 M 12.00 12.00 L 12.00 20.00"},
            {"map","M 3.50 6.50 L 9.00 4.50 L 15.00 6.50 L 20.50 4.50 L 20.50 17.50 L 15.00 19.50 L 9.00 17.50 L 3.50 19.50 Z M 9.00 4.50 L 9.00 17.50 M 15.00 6.50 L 15.00 19.50"},
            {"pencil","M 4.00 20.00 L 8.20 19.00 L 18.20 9.00 C 18.94 8.13 18.88 6.83 18.07 6.03 C 17.27 5.22 15.97 5.16 15.10 5.90 L 5.10 15.90 Z M 13.60 7.40 L 16.60 10.40"},
            // 拖放载入：向下箭头落入托盘
            {"drop","M 12.00 3.20 L 12.00 14.60 M 7.20 10.00 L 12.00 14.80 L 16.80 10.00 M 4.00 15.60 L 4.00 18.60 C 4.00 19.66 4.86 20.50 5.90 20.50 L 18.10 20.50 C 19.14 20.50 20.00 19.66 20.00 18.60 L 20.00 15.60"},
            // 查看立绘（眼睛）
            {"eye","M 2.50 12.00 C 5.20 7.60 8.40 5.40 12.00 5.40 C 15.60 5.40 18.80 7.60 21.50 12.00 C 18.80 16.40 15.60 18.60 12.00 18.60 C 8.40 18.60 5.20 16.40 2.50 12.00 Z M 12.00 9.20 C 13.55 9.20 14.80 10.45 14.80 12.00 C 14.80 13.55 13.55 14.80 12.00 14.80 C 10.45 14.80 9.20 13.55 9.20 12.00 C 9.20 10.45 10.45 9.20 12.00 9.20 Z"},
        };

        private static readonly Dictionary<string, GraphicsPath> Cache = new Dictionary<string, GraphicsPath>();

        private static GraphicsPath Parse(string data)
        {
            var path = new GraphicsPath();
            if (string.IsNullOrEmpty(data)) return path;
            // 数据为 "M x y L x y C x1 y1 x2 y2 x y Q x1 y1 x y Z" 形式（仅绝对坐标）
            var tokens = data.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            int i = 0;
            string cmd = null;
            float cx = 0, cy = 0, sx = 0, sy = 0;
            Func<float> next = () =>
            {
                return float.Parse(tokens[i++], System.Globalization.CultureInfo.InvariantCulture);
            };
            while (i < tokens.Length)
            {
                string t = tokens[i];
                if (t.Length == 1 && char.IsLetter(t[0]))
                {
                    cmd = t; i++;
                    if (cmd == "Z") { path.CloseFigure(); cx = sx; cy = sy; cmd = null; continue; }
                }
                if (cmd == null) { i++; continue; }
                switch (cmd)
                {
                    case "M":
                        cx = next(); cy = next();
                        path.StartFigure();
                        sx = cx; sy = cy; cmd = "L";
                        break;
                    case "L":
                        { float x = next(), y = next(); path.AddLine(cx, cy, x, y); cx = x; cy = y; }
                        break;
                    case "C":
                        {
                            float x1 = next(), y1 = next(), x2 = next(), y2 = next(), x = next(), y = next();
                            path.AddBezier(cx, cy, x1, y1, x2, y2, x, y); cx = x; cy = y;
                        }
                        break;
                    case "Q":
                        {
                            float qx = next(), qy = next(), x = next(), y = next();
                            // 二次贝塞尔转三次
                            float c1x = cx + (qx - cx) * 2f / 3f, c1y = cy + (qy - cy) * 2f / 3f;
                            float c2x = x + (qx - x) * 2f / 3f, c2y = y + (qy - y) * 2f / 3f;
                            path.AddBezier(cx, cy, c1x, c1y, c2x, c2y, x, y); cx = x; cy = y;
                        }
                        break;
                    default:
                        i++;
                        break;
                }
            }
            return path;
        }

        public static GraphicsPath Get(string name)
        {
            GraphicsPath p;
            if (Cache.TryGetValue(name, out p)) return p;
            string data;
            if (!Data.TryGetValue(name, out data)) data = "";
            p = Parse(data);
            Cache[name] = p;
            return p;
        }

        public static void Draw(Graphics g, string name, RectangleF rect, Color color, float thickness = 1.8f)
        {
            var path = Get(name);
            if (path.PointCount == 0) return;
            float k = rect.Width / 24f;
            using (var clone = (GraphicsPath)path.Clone())
            using (var pen = new Pen(color, Math.Max(1f, thickness * k)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                using (var m = new Matrix())
                {
                    m.Translate(rect.X, rect.Y);
                    m.Scale(k, k);
                    clone.Transform(m);
                }
                g.DrawPath(pen, clone);
            }
        }

        /// <summary>填充方式绘制矢量图标（星级评分等需要实心图形的场景）。</summary>
        public static void DrawFilled(Graphics g, string name, RectangleF rect, Color color)
        {
            var path = Get(name);
            if (path.PointCount == 0) return;
            float k = rect.Width / 24f;
            using (var clone = (GraphicsPath)path.Clone())
            using (var brush = new SolidBrush(color))
            {
                using (var m = new Matrix())
                {
                    m.Translate(rect.X, rect.Y);
                    m.Scale(k, k);
                    clone.Transform(m);
                }
                g.FillPath(brush, clone);
            }
        }
    }
}
