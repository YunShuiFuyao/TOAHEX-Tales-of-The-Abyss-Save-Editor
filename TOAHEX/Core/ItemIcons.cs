using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace TOAHEX
{
    /// <summary>
    /// 道具/装备图标图集（Icon/item_icons.png，32 列 × 20 行，每格 32×32 RGBA）。
    /// 由 DAT/tools/extract_item_icons.py 从 AzaharPlus 挂载的 TOTEXK 纹理提取：
    /// 道具 ID n（0..631）对应 TOTEXK 资源 ID = 33589 + 2*n（游戏名 s_item_%03d.tm2）。
    /// </summary>
    public static class ItemIcons
    {
        public const int ItemCount = 632;
        private const int Cell = 32;
        private const int Cols = 32;

        private static Bitmap _atlas;
        private static bool _loaded;
        private static readonly Bitmap[] _cache = new Bitmap[ItemCount];

        private static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            Bitmap atlas = null;
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                using (var stream = asm.GetManifestResourceStream("TOAHEX.Icon.item_icons.png"))
                {
                    if (stream != null)
                    {
                        using (var raw = Image.FromStream(stream))
                            atlas = new Bitmap(raw);
                    }
                }
            }
            catch { atlas = null; }
            if (atlas == null)
            {
                try
                {
                    string path = Path.Combine(Application.StartupPath, "Icon", "item_icons.png");
                    if (File.Exists(path))
                    {
                        using (var raw = Image.FromFile(path)) atlas = new Bitmap(raw);
                    }
                }
                catch { atlas = null; }
            }
            _atlas = atlas;
        }

        /// <summary>
        /// 统一的图标列（绑定时必须用 DataGridViewImageColumn；DataTable 的 Image 列
        /// 若交给 AutoGenerateColumns 会自动退化成文本列并显示 "System.Drawing.Bitmap"）。
        /// </summary>
        public static DataGridViewImageColumn CreateIconColumn()
        {
            var col = new DataGridViewImageColumn();
            col.Name = "Icon";
            col.DataPropertyName = "Icon";
            col.HeaderText = "";
            col.ReadOnly = true;
            col.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            col.Width = Ui.S(32);
            col.ImageLayout = DataGridViewImageCellLayout.Zoom;
            col.SortMode = DataGridViewColumnSortMode.NotSortable;
            col.Resizable = DataGridViewTriState.False;
            col.DefaultCellStyle.Padding = new Padding(0);
            col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            col.DefaultCellStyle.NullValue = null;
            return col;
        }

        /// <summary>获取道具/装备图标缩略图（24×24，带 alpha；无图标返回 null）。</summary>
        public static Image GetIcon(int itemId)
        {
            if (itemId < 0 || itemId >= ItemCount) return null;
            EnsureLoaded();
            if (_atlas == null) return null;
            if (_cache[itemId] != null) return _cache[itemId];
            try
            {
                int srcCol = itemId % Cols;
                int srcRow = itemId / Cols;
                int size = Math.Max(16, Ui.S(24));
                var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.CompositingMode = CompositingMode.SourceOver;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.SmoothingMode = SmoothingMode.HighQuality;
                    g.DrawImage(_atlas,
                        new Rectangle(0, 0, size, size),
                        new Rectangle(srcCol * Cell, srcRow * Cell, Cell, Cell),
                        GraphicsUnit.Pixel);
                }
                _cache[itemId] = bmp;
                return bmp;
            }
            catch { return null; }
        }
    }
}
