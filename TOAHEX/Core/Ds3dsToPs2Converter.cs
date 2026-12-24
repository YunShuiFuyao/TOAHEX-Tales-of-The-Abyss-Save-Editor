using System;
using System.IO;
using System.Reflection;

namespace TOAHEX
{
    /// <summary>
    /// 3DS → PS2 存档转换器（与 Ps2To3dsConverter 互为逆映射；2026-12-24 新增）。
    /// 以 PS2 初始存档模板（Resources/Ps2_template.bin 49096B / Resources/Ps2_sys.bin 1832B）为底稿，
    /// 由 convert_3ds_to_ps2.py 逐行移植；主存档与系统存档双向转换均与 Python 版逐字节一致。
    /// </summary>
    public static class Ds3dsToPs2Converter
    {
        public const int DsMainSize = 49120;
        public const int Ps2MainSize = 49096;
        public const int DsSysSize = 1860;
        public const int Ps2SysSize = 1832;
        private const int HeaderSize = 0x214;
        private const int Ps2BodySize = Ps2MainSize - HeaderSize;
        private const int ScriptVarBase = 0x2BA1;
        private const int Plus4 = 4;   // 3DS [0x528,0xABCC) → PS2 +4
        private const int SettingsTailSize = 80;

        // 头部 0x4C 地名（64B，0x4C..0x8C）随头部整体原样透传：
        // 3DS TBL 与 PS2 Shift-JIS 同属 JIS 码空间（ASCII 1:1、假名码位一致），无需查表/词典。
        // 系统存档布局（实测 3ds_sys.bin / Ps2_sys.bin）
        private const int Ps2SysKeysOffset = 0x610;         // 8B PS2 键位（保留模板）
        private const int Ps2SysSettingsOffset = 0x618;     // 80B 设置
        private const int DsSysSettingsOffset = 0x634;      // 3DS 80B 设置
        private const int Ps2SysTailOffset = 0x668;
        private const int DsSysTailOffset = 0x684;
        private const int SYS_DATA_OFFSET = 0x08;

        private static readonly (int Start, int End, int Delta)[] TailFieldSegments =
        {
            (0xB50C, 0xB530, 24),
            (0xB53C, 0xB5D0, 32),   // 相机数值字段：3DS blob620 ↔ PS2 blob612（Δ8）
            (0xB5D0, 0xB800, 24)
        };
        // 相机标志/标量字段（3DS blob 608..616/616 与 PS2 blob 608/609）
        private const int DsCameraFlagsOffset = 0xB530;     // 3DS: 8 个 bool 字节
        private const int DsCameraScalarOffset = 0xB538;    // 3DS: 1 字节
        private const int Ps2CameraFlagsOffset = 0xB518;    // PS2: 1 字节位掩码
        private const int Ps2CameraScalarOffset = 0xB519;   // PS2: 1 字节标量

        private static readonly uint[,] PointerBands =
        {
            { 0x00100000, 0x00200000 },
            { 0x00400000, 0x00A00000 },
            { 0x08000000, 0x0A000000 }
        };

        private static readonly int[] PlatformSpecificVars =
        {
            148, 333, 446, 447, 448, 449, 450, 461,
            483, 484, 485, 486, 487, 488, 489, 490, 491, 492, 493, 494, 495, 496, 497, 498,
            499, 500, 501, 502, 503, 504, 505, 506, 507, 508,
            527, 528, 529, 530, 531, 532, 533, 534, 535, 536, 537,
            553, 554, 555, 556, 557, 558, 559, 560, 561, 562, 563,
            595, 621,
            711, 712, 713, 714, 715, 716, 717, 718, 719, 720, 721, 722, 723, 724, 725, 726,
            727, 728, 729, 730, 731, 732, 733, 734, 735, 736
        };

        // 3DS 存/读档循环 1..8 → 8 个 848B 角色块；第 8 块语义基址 = 0x7D0 + 848*7 = 0x1F00
        private static readonly int[] CharBlockBases = { 0x7D0, 0xB20, 0xE70, 0x11C0, 0x1510, 0x1860, 0x1BB0, 0x1F00 };
        private static readonly int[,] CharTemplateKeep = { { 0x04, 0x14 }, { 0xAC, 0xB0 }, { 0x320, 0x324 } };
        private const int PresetRecordBase = 10384;
        private const int PresetRecordSize = 120;
        private const int PresetRecordCount = 4;
        private const int PresetNameSize = 16;

        private static bool IsPlatformPointer(uint value)
        {
            for (int i = 0; i < PointerBands.GetLength(0); i++)
                if (value >= PointerBands[i, 0] && value < PointerBands[i, 1]) return true;
            return false;
        }

        /// <summary>加载内嵌 PS2 初始存档模板（Resources/Ps2_template.bin）。</summary>
        public static byte[] LoadEmbeddedPs2Template()
        {
            return LoadEmbeddedResource("TOAHEX.Resources.Ps2_template.bin", Ps2MainSize);
        }

        /// <summary>加载内嵌 PS2 初始系统存档模板（Resources/Ps2_sys.bin，保留 PS2 8B 键位）。</summary>
        public static byte[] LoadEmbeddedPs2SysTemplate()
        {
            return LoadEmbeddedResource("TOAHEX.Resources.Ps2_sys.bin", Ps2SysSize);
        }

        private static byte[] LoadEmbeddedResource(string name, int expectedSize)
        {
            Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
            if (stream == null)
                throw new InvalidOperationException("找不到内嵌资源 " + name + "。");
            using (stream)
            using (var ms = new MemoryStream())
            {
                stream.CopyTo(ms);
                byte[] data = ms.ToArray();
                if (data.Length != expectedSize)
                    throw new InvalidOperationException(string.Format("内嵌资源 {0} 大小错误：期望 {1}，实际 {2}。", name, expectedSize, data.Length));
                return data;
            }
        }

        public static byte[] ConvertMain(byte[] dsMain, byte[] ps2Template, int slot = 0)
        {
            if (dsMain == null || dsMain.Length != DsMainSize)
                throw new ArgumentException(string.Format("3DS 主存档大小错误：期望 {0} 字节。", DsMainSize));
            if (ps2Template == null || ps2Template.Length != Ps2MainSize)
                throw new ArgumentException(string.Format("PS2 模板大小错误：期望 {0} 字节。", Ps2MainSize));

            byte[] dst = (byte[])ps2Template.Clone();

            // 同位区 [0, 0x528)：头部 + flag 位图前段（0x18..0x20 保持 PS2 模板）
            Buffer.BlockCopy(dsMain, 0, dst, 0, 0x528);
            PutU32(dst, 0x24, (uint)(slot & 0xF));

            // +4 平移区：3DS [0x528, 0xABCC) → PS2 [0x52C, 0xABD0)
            Buffer.BlockCopy(dsMain, 0x528, dst, 0x52C, 0xABCC - 0x528);

            // 设置区 80B（含难度 0xABF3 ↔ PS2 0xABDB）→ 来自 3DS 摘要块尾段；PS2 8×u8 键位保留模板
            Buffer.BlockCopy(dsMain, 0xABF0, dst, 0xABD8, SettingsTailSize);

            // -24 平移区：3DS [0xAC40, 0xB2C8) → PS2 [0xAC28, 0xB2B0)
            Buffer.BlockCopy(dsMain, 0xAC40, dst, 0xAC28, 0xB2C8 - 0xAC40);
            // 尾部 A [0xB2B0, 0xB4F4)：3DS 堆指针区 → 保留 PS2 模板（PS2 运行时指针）

            // 字段/摄像机参考区：分段 Δ=24/32/24，指针槽回退 PS2 模板
            foreach (var (segStart, segEnd, delta) in TailFieldSegments)
            {
                Buffer.BlockCopy(dsMain, segStart, dst, segStart - delta, segEnd - segStart);
                for (int off = segStart; off < segEnd; off += 4)
                {
                    if (IsPlatformPointer(BitConverter.ToUInt32(ps2Template, off - delta)) ||
                        IsPlatformPointer(BitConverter.ToUInt32(dsMain, off)))
                        Buffer.BlockCopy(ps2Template, off - delta, dst, off - delta, 4);
                }
            }
            // 相机标志/标量：3DS 8 个 bool 字节 → PS2 blob608 位掩码字节；3DS blob616 → PS2 blob609；
            // PS2 blob610..612 padding 保留模板（旧版丢弃这段导致 PS2 相机 flag 全 0、镜头不能移动）。
            byte camFlags = 0;
            for (int i = 0; i < 8; i++)
            {
                if (dsMain[DsCameraFlagsOffset + i] != 0)
                    camFlags |= (byte)(1 << i);
            }
            dst[Ps2CameraFlagsOffset] = camFlags;
            dst[Ps2CameraScalarOffset] = dsMain[DsCameraScalarOffset];
            // PS2 多出的 8B（0xB5B0..0xB5B8）保留模板
            Buffer.BlockCopy(ps2Template, 0xB5B0, dst, 0xB5B0, 8);

            // -24 尾部：3DS [0xB800, 0xBFE0) → PS2 [0xB7E8, 0xBFC8)
            Buffer.BlockCopy(dsMain, 0xB800, dst, 0xB7E8, DsMainSize - 0xB800);

            // 4×120B 编成预设：名称 16B 保留 PS2 模板（PS2 为 Shift-JIS/ASCII 默认名）
            for (int k = 0; k < PresetRecordCount; k++)
            {
                int rec2 = PresetRecordBase + Plus4 + PresetRecordSize * k;
                Buffer.BlockCopy(ps2Template, rec2, dst, rec2, PresetNameSize);
            }

            // 角色块平台专属字段：角色名/表偏移 +0xAC/运行时指针 +0x320 → 保留 PS2 模板
            foreach (int base3 in CharBlockBases)
            {
                int base2 = base3 + Plus4;
                for (int k = 0; k < CharTemplateKeep.GetLength(0); k++)
                {
                    int lo = CharTemplateKeep[k, 0], hi = CharTemplateKeep[k, 1];
                    Buffer.BlockCopy(ps2Template, base2 + lo, dst, base2 + lo, hi - lo);
                }
            }

            // 平台专属脚本变量 + 3DS UI 参数表 var402..426 → 保留 PS2 模板值
            foreach (int v in PlatformSpecificVars)
            {
                int off2 = ScriptVarBase + Plus4 + v * 8;
                Buffer.BlockCopy(ps2Template, off2, dst, off2, 8);
            }
            for (int v = 402; v <= 426; v++)
            {
                int off2 = ScriptVarBase + Plus4 + v * 8;
                Buffer.BlockCopy(ps2Template, off2, dst, off2, 8);
            }

            // 头部 0x4C 地名（64B）随同位区 0..0x528 原样透传（TBL 与 PS2 Shift-JIS 同属 JIS 码空间）

            // 头部字段：@0x0C=0x214；@0x10=头部校验和；@0x14=主体校验和（长度 48564）
            PutU32(dst, 0x0C, HeaderSize);
            PutU32(dst, 0x10, WordSum(dst, 0x20, 0x1F4));
            PutU32(dst, 0x14, WordSum(dst, HeaderSize, Ps2BodySize));
            return dst;
        }

        /// <summary>
        /// 3DS 系统存档 (1860B) → PS2 系统存档 (1832B)。与 Python convert_system 完全一致：
        /// 以 ps2SysTemplate（Resources/Ps2_sys.bin）为底稿，保留 PS2 专属 8B 键位 0x610..0x618：
        ///   [0, 0x610)                    ← 3DS [0, 0x610)
        ///   [0x610, 0x618) 8B PS2 键位    ← PS2 模板
        ///   [0x618, 0x668) 80B 设置区     ← 3DS [0x634, 0x684)
        ///   [0x668, 0x728) 192B 尾区      ← 3DS [0x684, 0x744)（-28 平移）
        ///   @0x00 = WordSum(data[8:1832])
        /// </summary>
        public static byte[] ConvertSystem(byte[] dsSys, byte[] ps2SysTemplate)
        {
            if (dsSys == null || dsSys.Length != DsSysSize)
                throw new ArgumentException(string.Format("3DS 系统存档大小错误：期望 {0} 字节。", DsSysSize));
            if (ps2SysTemplate == null || ps2SysTemplate.Length != Ps2SysSize)
                throw new ArgumentException(string.Format("PS2 系统模板大小错误：期望 {0} 字节。", Ps2SysSize));

            byte[] dst = (byte[])ps2SysTemplate.Clone();
            Buffer.BlockCopy(dsSys, 0, dst, 0, Ps2SysKeysOffset);
            // [0x610, 0x618) PS2 8B 键位保留模板
            Buffer.BlockCopy(dsSys, DsSysSettingsOffset, dst, Ps2SysSettingsOffset, SettingsTailSize);
            Buffer.BlockCopy(dsSys, DsSysTailOffset, dst, Ps2SysTailOffset, DsSysSize - DsSysTailOffset);
            PutU32(dst, 0, WordSum(dst, SYS_DATA_OFFSET, Ps2SysSize - SYS_DATA_OFFSET));
            return dst;
        }

        public static void VerifySystem(byte[] ps2Sys)
        {
            if (ps2Sys == null || ps2Sys.Length != Ps2SysSize)
                throw new InvalidOperationException("PS2 系统存档长度错误。");
            if (BitConverter.ToUInt32(ps2Sys, 0) != WordSum(ps2Sys, SYS_DATA_OFFSET, Ps2SysSize - SYS_DATA_OFFSET))
                throw new InvalidOperationException("PS2 系统存档校验和不匹配。");
        }

        public static void VerifyMain(byte[] ps2Main)
        {
            if (ps2Main == null || ps2Main.Length != Ps2MainSize)
                throw new InvalidOperationException("PS2 主存档长度错误。");
            if (BitConverter.ToUInt32(ps2Main, 0x10) != WordSum(ps2Main, 0x20, 0x1F4))
                throw new InvalidOperationException("PS2 主存档头部校验和不匹配。");
            if (BitConverter.ToUInt32(ps2Main, 0x14) != WordSum(ps2Main, HeaderSize, Ps2BodySize))
                throw new InvalidOperationException("PS2 主存档主体校验和不匹配。");
        }

        private static uint WordSum(byte[] data, int offset, int count)
        {
            uint sum = 0;
            int end = offset + count;
            for (int pos = offset; pos < end; pos += 4)
                sum += BitConverter.ToUInt32(data, pos);
            return sum;
        }

        private static void PutU32(byte[] data, int offset, uint value)
        {
            data[offset] = (byte)(value & 0xFF);
            data[offset + 1] = (byte)((value >> 8) & 0xFF);
            data[offset + 2] = (byte)((value >> 16) & 0xFF);
            data[offset + 3] = (byte)((value >> 24) & 0xFF);
        }
    }
}
