using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace TOAHEX
{
    public enum SaveType
    {
        Unknown,
        ToaXxx,
        Toasys
    }

    public enum Platform
    {
        N3ds,
        Ps2
    }

    public class SaveData
    {
        private byte[] _buffer;
        private string _filePath;
        private SaveType _saveType;
        private Platform _platform = Platform.N3ds;

        public byte[] Buffer => _buffer;
        public string FilePath => _filePath;
        public SaveType Type => _saveType;
        public Platform Platform { get { return _platform; } }
        public bool IsLoaded => _buffer != null;

        public float Version
        {
            get => ReadFloat(SaveOffsets.HEADER_VERSION);
        }

        public uint Gald
        {
            get => ReadU32(SaveOffsets.BODY_GALD);
            set
            {
                WriteU32(SaveOffsets.BODY_GALD, value);
                WriteU32(SaveOffsets.HEAD_GALD_COPY, value);
            }
        }

        public uint PlayTime
        {
            get => ReadU32(SaveOffsets.BODY_PLAYTIME);
            set
            {
                WriteU32(SaveOffsets.BODY_PLAYTIME, value);
                WriteU32(SaveOffsets.HEAD_PLAYTIME_COPY, value);
            }
        }

        // 0xB080 当前持有 Grade（游戏 sub_2AA6D0：战斗 +=，上限 1e7）
        public float Grade
        {
            get => ReadFloat(SaveOffsets.BODY_GRADE);
            set => WriteFloat(SaveOffsets.BODY_GRADE, value);
        }

        // 0xB088 累计获得 Grade（游戏 sub_2AA6D0：+= 战斗获得，上限 1e7；与持有是不同字段）
        public float TotalGrade
        {
            get => ReadFloat(SaveOffsets.BODY_GRADE_TOTAL);
            set => WriteFloat(SaveOffsets.BODY_GRADE_TOTAL, value);
        }

        // 赌场 Grade 余额整数缓存 = 脚本变量 #773（进赌场时被 0xABA4 重算覆盖，非源头）
        // 条目布局：type u16 @条首+0, 高位 u16 +2, 值 u32 @+4；float 型(type=0x0300) 变量不覆盖。
        public uint CasinoGrade
        {
            get => ReadU32(SaveOffsets.SCRIPT_VARS + SaveOffsets.SCRIPT_VAR_GRADE * 8);
            set => WriteCachedScriptVarInt(SaveOffsets.SCRIPT_VAR_GRADE, value);
        }

        // 0xABA4 赌场 Grade 余额定点数（×100，含 2 位小数）。游戏显示 = floor(/100)，唯一源头。
        public uint CasinoGradePoint
        {
            get => ReadU32(SaveOffsets.BODY_GRADE_CASINO);
            set => WriteU32(SaveOffsets.BODY_GRADE_CASINO, value);
        }

        // 赌场 Grade 余额（整数，= floor(0xABA4/100)，游戏实际显示值）
        public uint CasinoGradeDisplay
        {
            get => ReadU32(SaveOffsets.BODY_GRADE_CASINO) / 100;
        }

        // 写赌场 Grade 余额：写 0xABA4（保留原小数 0.01），并同步 var#773 整数缓存（float 型变量跳过）
        public void WriteCasinoGrade(uint grade)
        {
            uint frac = ReadU32(SaveOffsets.BODY_GRADE_CASINO) % 100;
            WriteU32(SaveOffsets.BODY_GRADE_CASINO, grade * 100 + frac);
            WriteCachedScriptVarInt(SaveOffsets.SCRIPT_VAR_GRADE, grade);
        }

        /// <summary>同步整型脚本变量缓存：type=0x0000 时补 0x0200；若该变量已被游戏用作 float(0x0300) 则不覆盖。</summary>
        private void WriteCachedScriptVarInt(int index, uint value)
        {
            int entry = SaveOffsets.SCRIPT_VAR_ENTRY_BASE + index * 8;
            if (ReadU16(entry) == 0x0300) return;
            WriteScriptVarInt(index, value);
        }

        // GRADE 商店效果位图（文件 0xABA8；bit0..27 = 官方 28 项效果，bit28 游戏未用。
        // PS2 经 MapOffset +4 自动落到 0xABAC，两平台共用。证据链见 SaveOffsets.BODY_GRADE_SHOP_FLAGS 注释）
        public uint GradeShopFlags
        {
            get => ReadU32(SaveOffsets.BODY_GRADE_SHOP_FLAGS);
            set => WriteU32(SaveOffsets.BODY_GRADE_SHOP_FLAGS, value);
        }

        // 通关次数（该存档线累计通关数：0=未通关，1=通关一次，4=五周目）。
        // 实证四档：头块 0x90 与主区 0x2298 相等，战斗情报区 0x2794 = max(0, 通关数-1)（零基计数）。
        // 主机累计通关次数为 TOASYS 0x18（系统档页修改）。
        public uint ClearCount
        {
            get => ReadU32(SaveOffsets.BODY_CLEAR_COUNT);
            set
            {
                WriteU32(SaveOffsets.BODY_CLEAR_COUNT, value);
                WriteU32(SaveOffsets.BODY_CLEAR_COUNT_STATS, value > 0 ? value - 1 : 0);
                WriteU32(SaveOffsets.HEAD_CLEAR_COUNT, value);
            }
        }

        // 赌场筹码 = 脚本变量 #271（赌场菜单显示的持有筹码数），值在条目 +4；写入走 type 补齐入口。
        public uint CasinoChips
        {
            get => ReadU32(SaveOffsets.SCRIPT_VARS + SaveOffsets.SCRIPT_VAR_CHIPS * 8);
            set => WriteCachedScriptVarInt(SaveOffsets.SCRIPT_VAR_CHIPS, value);
        }

        /// <summary>当前队伍人数：统计 body 队伍顺序 0x7C4 起的非零项（上限 6）。
        /// 0x28 是恒为 6 的队伍上限、0x518 是同源常量，不能当当前人数。</summary>
        public uint PartyCount
        {
            get
            {
                uint n = 0;
                for (int i = 0; i < SaveOffsets.BODY_PARTY_ORDER_COUNT; i++)
                    if (ReadU8(SaveOffsets.BODY_PARTY_ORDER + i) != 0) n++;
                return n;
            }
        }

        /// <summary>
        /// 日记全开：BOOK_SUB(0xBAD0) 前 114 字节全部置 0xFF（日记菜单按此值枚举每条
        /// 日记可见的文本页数，0xFF=全部显示；见 SaveOffsets.DIARY_ENTRY_FLAGS 注释）。
        /// </summary>
        public void UnlockAllDiaryEntries()
        {
            for (int i = 0; i < SaveOffsets.DIARY_ENTRY_COUNT; i++)
                WriteU8(SaveOffsets.DIARY_ENTRY_FLAGS + i, 0xFF);
        }

        /// <summary>
        /// 日记全开联动：把 DIARY_MARK_VARS 列出的脚本变量 type 字段高 16 位置为 0x3F80
        /// （与 Example/TOA_000 参考档逐字节一致，type u32: 0x00000200→0x3F800200）。
        /// 仅动 type=0x0200（有效 int）的变量，value 与其余字段保持不变。
        /// 返回实际标记的变量数。
        /// </summary>
        public int MarkDiaryScriptVars()
        {
            int marked = 0;
            foreach (int n in SaveOffsets.DIARY_MARK_VARS)
            {
                int entry = SaveOffsets.SCRIPT_VAR_ENTRY_BASE + 8 * n;
                if (ReadU16(entry) != 0x0200) continue;
                WriteU16(entry + 2, SaveOffsets.SCRIPT_VAR_MARK_HIGH);
                marked++;
            }
            return marked;
        }

        /// <summary>
        /// 地图全开：置位全局 flag 位图中的 flag 600-618 + 650-686（共 56 个，世界地图地名全开）。
        /// flag 619-649 非地图数据，保持原样。返回本次新置位的 flag 数。
        /// </summary>
        public int UnlockAllMaps()
        {
            int set = 0;
            set += SetFlagRange(SaveOffsets.MAP_UNLOCK_FLAG_RANGES_LO1, SaveOffsets.MAP_UNLOCK_FLAG_RANGES_HI1);
            set += SetFlagRange(SaveOffsets.MAP_UNLOCK_FLAG_RANGES_LO2, SaveOffsets.MAP_UNLOCK_FLAG_RANGES_HI2);
            return set;
        }

        /// <summary>读取全局 flag N（0x218 位图，flag 0~6143）。PS2 存档经 MapOffset 自动同位映射。</summary>
        public bool ReadGlobalFlag(int flag)
        {
            if (flag < 0 || flag >= SaveOffsets.FLAG_BITMAP_SIZE * 8) return false;
            return ((ReadU8(SaveOffsets.FLAG_BITMAP + flag / 8) >> (flag % 8)) & 1) != 0;
        }

        /// <summary>写入全局 flag N（0x218 位图）。用于功能解锁（C·コア=2007、FSチャンバー=2009）等。</summary>
        public void WriteGlobalFlag(int flag, bool on)
        {
            if (flag < 0 || flag >= SaveOffsets.FLAG_BITMAP_SIZE * 8) return;
            int off = SaveOffsets.FLAG_BITMAP + flag / 8;
            byte b = ReadU8(off);
            byte nb = on ? (byte)(b | (1 << (flag % 8))) : (byte)(b & ~(1 << (flag % 8)));
            if (nb != b) WriteU8(off, nb);
        }

        /// <summary>置位 flag 位图(0x218)中 [lo,hi] 闭区间的所有 flag，返回新置位数量（已置位的不计）。</summary>
        private int SetFlagRange(int lo, int hi)
        {
            int set = 0;
            for (int f = lo; f <= hi; f++)
            {
                if (f < 0 || f >= SaveOffsets.FLAG_BITMAP_SIZE * 8) continue;
                int off = SaveOffsets.FLAG_BITMAP + f / 8;
                int bit = f % 8;
                byte b = ReadU8(off);
                byte nb = (byte)(b | (1 << bit));
                if (nb != b) { WriteU8(off, nb); set++; }
            }
            return set;
        }

        /// <summary>地图全开状态：56 个地图 flag 中已置位的数量。</summary>
        public int CountMapUnlockFlags()
        {
            int cnt = 0;
            cnt += CountFlagRange(SaveOffsets.MAP_UNLOCK_FLAG_RANGES_LO1, SaveOffsets.MAP_UNLOCK_FLAG_RANGES_HI1);
            cnt += CountFlagRange(SaveOffsets.MAP_UNLOCK_FLAG_RANGES_LO2, SaveOffsets.MAP_UNLOCK_FLAG_RANGES_HI2);
            return cnt;
        }

        private int CountFlagRange(int lo, int hi)
        {
            int cnt = 0;
            for (int f = lo; f <= hi; f++)
            {
                if (f < 0 || f >= SaveOffsets.FLAG_BITMAP_SIZE * 8) continue;
                if ((ReadU8(SaveOffsets.FLAG_BITMAP + f / 8) & (1 << (f % 8))) != 0) cnt++;
            }
            return cnt;
        }

        // ===== 迪恩的店（DIS_I07 脚本变量 var291..336）=====

        /// <summary>读取脚本变量 N 的整型值（条目布局：type u16 @0x2BA1+8N，value u32 @0x2BA5+8N）。</summary>
        public uint ReadScriptVarValue(int index)
        {
            return ReadU32(SaveOffsets.SCRIPT_VARS + index * 8);
        }

        /// <summary>
        /// 写脚本变量整型值：未初始化条目（type=0x0000，如早期档的 var291..336）先补
        /// type=0x0200（高位 u16 置 0），否则游戏脚本读到的仍是未初始化值。
        /// </summary>
        public void WriteScriptVarInt(int index, uint value)
        {
            int entry = SaveOffsets.SCRIPT_VAR_ENTRY_BASE + index * 8;
            if (ReadU16(entry) != 0x0200)
            {
                WriteU16(entry, 0x0200);
                WriteU16(entry + 2, 0);
            }
            WriteU32(SaveOffsets.SCRIPT_VARS + index * 8, value);
        }

        public uint GetDinCategoryPoints(int category)
        {
            if (category < 0 || category >= SaveOffsets.DIN_CATEGORY_COUNT) return 0;
            return ReadScriptVarValue(SaveOffsets.SCRIPT_VAR_DIN_POINTS_BASE + category);
        }

        public void SetDinCategoryPoints(int category, uint points)
        {
            if (category < 0 || category >= SaveOffsets.DIN_CATEGORY_COUNT) return;
            if (points > SaveOffsets.DIN_POINTS_MAX) points = SaveOffsets.DIN_POINTS_MAX;
            WriteScriptVarInt(SaveOffsets.SCRIPT_VAR_DIN_POINTS_BASE + category, points);
        }

        public byte GetDinCategoryRank(int category)
        {
            if (category < 0 || category >= SaveOffsets.DIN_CATEGORY_COUNT) return 0;
            uint v = ReadScriptVarValue(SaveOffsets.SCRIPT_VAR_DIN_RANK_BASE + category);
            return (byte)(v > SaveOffsets.DIN_RANK_MAX ? SaveOffsets.DIN_RANK_MAX : v);
        }

        public void SetDinCategoryRank(int category, int rank)
        {
            if (category < 0 || category >= SaveOffsets.DIN_CATEGORY_COUNT) return;
            if (rank < 0) rank = 0;
            if (rank > SaveOffsets.DIN_RANK_MAX) rank = SaveOffsets.DIN_RANK_MAX;
            WriteScriptVarInt(SaveOffsets.SCRIPT_VAR_DIN_RANK_BASE + category, (uint)rank);
        }

        public uint GetDinPendingStatus() { return ReadScriptVarValue(SaveOffsets.SCRIPT_VAR_DIN_PENDING); }
        public void SetDinPendingStatus(int v)
        {
            if (v < 0) v = 0;
            if (v > SaveOffsets.DIN_STATUS_MAX) v = SaveOffsets.DIN_STATUS_MAX;
            WriteScriptVarInt(SaveOffsets.SCRIPT_VAR_DIN_PENDING, (uint)v);
        }
        public uint GetDinPendingMask() { return ReadScriptVarValue(SaveOffsets.SCRIPT_VAR_DIN_PENDING_MASK); }
        public void SetDinPendingMask(int v)
        {
            if (v < 0) v = 0;
            if (v > SaveOffsets.DIN_MASK_MAX) v = SaveOffsets.DIN_MASK_MAX;
            WriteScriptVarInt(SaveOffsets.SCRIPT_VAR_DIN_PENDING_MASK, (uint)v);
        }
        public uint GetDinPendingStep() { return ReadScriptVarValue(SaveOffsets.SCRIPT_VAR_DIN_PENDING_STEP); }
        public void SetDinPendingStep(int v)
        {
            if (v < 0) v = 0;
            if (v > SaveOffsets.DIN_STEP_MAX) v = SaveOffsets.DIN_STEP_MAX;
            WriteScriptVarInt(SaveOffsets.SCRIPT_VAR_DIN_PENDING_STEP, (uint)v);
        }
        public uint GetDinOrderCount() { return ReadScriptVarValue(SaveOffsets.SCRIPT_VAR_DIN_ORDER_COUNT); }
        public void SetDinOrderCount(int v)
        {
            if (v < 0) v = 0;
            if (v > SaveOffsets.DIN_ORDER_COUNT_MAX) v = SaveOffsets.DIN_ORDER_COUNT_MAX;
            WriteScriptVarInt(SaveOffsets.SCRIPT_VAR_DIN_ORDER_COUNT, (uint)v);
        }
        public uint GetDinRate() { return ReadScriptVarValue(SaveOffsets.SCRIPT_VAR_DIN_RATE); }
        public void SetDinRate(int v)
        {
            if (v < 0) v = 0;
            if (v > SaveOffsets.DIN_RATE_MAX) v = SaveOffsets.DIN_RATE_MAX;
            WriteScriptVarInt(SaveOffsets.SCRIPT_VAR_DIN_RATE, (uint)v);
        }
        public uint GetDinInvest() { return ReadScriptVarValue(SaveOffsets.SCRIPT_VAR_DIN_INVEST); }
        public void SetDinInvest(int v)
        {
            if (v < 0) v = 0;
            if (v > SaveOffsets.DIN_INVEST_MAX) v = SaveOffsets.DIN_INVEST_MAX;
            WriteScriptVarInt(SaveOffsets.SCRIPT_VAR_DIN_INVEST, (uint)v);
        }

        /// <summary>清除进行中委托：V331/V332/V333 归零（保留 V334/V336 累计统计）。</summary>
        public void ClearDinPending()
        {
            WriteScriptVarInt(SaveOffsets.SCRIPT_VAR_DIN_PENDING, 0);
            WriteScriptVarInt(SaveOffsets.SCRIPT_VAR_DIN_PENDING_MASK, 0);
            WriteScriptVarInt(SaveOffsets.SCRIPT_VAR_DIN_PENDING_STEP, 0);
        }

        /// <summary>全分类满级：V291[i]=900、V311[i]=3（等同游戏内调试菜单「全制作可能状态」）。</summary>
        public void MaxAllDinCategories()
        {
            for (int i = 0; i < SaveOffsets.DIN_CATEGORY_COUNT; i++)
            {
                WriteScriptVarInt(SaveOffsets.SCRIPT_VAR_DIN_POINTS_BASE + i, 900);
                WriteScriptVarInt(SaveOffsets.SCRIPT_VAR_DIN_RANK_BASE + i, SaveOffsets.DIN_RANK_MAX);
            }
        }

        /// <summary>补充交易品：背包道具 ID 126..189 各 +qty（夹取到 99）。返回实际变化的道具数。</summary>
        public int AddDinTradeGoods(int qty)
        {
            if (qty <= 0) return 0;
            int changed = 0;
            int cap = GetItemBagCap();
            for (int id = SaveOffsets.DIN_TRADE_GOOD_MIN; id <= SaveOffsets.DIN_TRADE_GOOD_MAX; id++)
            {
                int off = SaveOffsets.BODY_ITEM_ARRAY + id;
                int cur = ReadU8(off);
                int nv = ItemEquipMeta.ClampBagQty(id, cur + qty, cap);
                if (nv != cur)
                {
                    WriteU8(off, (byte)nv);
                    changed++;
                }
            }
            return changed;
        }

        public uint ReadArteLearnedBitmap(int charIndex)
        {
            int baseOff = GetCharBaseOffset(charIndex);
            if (baseOff == 0) return 0;
            return ReadU32(baseOff + SaveOffsets.CHAR_ARTE_LEARNED_BITMAP);
        }

        public void WriteArteLearnedBitmap(int charIndex, uint bitmap)
        {
            int baseOff = GetCharBaseOffset(charIndex);
            if (baseOff == 0) return;
            WriteU32(baseOff + SaveOffsets.CHAR_ARTE_LEARNED_BITMAP, bitmap);
            WriteU32(baseOff + SaveOffsets.CHAR_ARTE_LEARNED_BITMAP_COPY, bitmap);
        }

        public string LocationName
        {
            get
            {
                int size = SaveOffsets.HEAD_LOCATION_NAME_SIZE;
                // PS2 存档地名始终为 Shift-JIS，不依赖 TBL 码表
                if (_platform == Platform.Ps2)
                    return ReadShiftJisString(SaveOffsets.HEAD_LOCATION_NAME, size);
                // 优先用汉化码表解码（Decode 内部处理 0x00 截断），码表未加载时回退 Shift-JIS
                if (TblCodec.IsLoaded)
                    return TblCodec.Decode(ReadBytes(SaveOffsets.HEAD_LOCATION_NAME, size));
                return ReadShiftJisString(SaveOffsets.HEAD_LOCATION_NAME, size);
            }
        }

        /// <summary>头部当前地图ID（0x34，Build sub_37C948 每次
        /// 存档由 runtime+988 重写；读档/存档界面按它显示地图缩略信息）</summary>
        public uint HeadMapId
        {
            get { return ReadU32(SaveOffsets.HEAD_MAP_ID); }
            set { WriteU32(SaveOffsets.HEAD_MAP_ID, value); }
        }

        /// <summary>
        /// 写入头部地名（0x4C，32 字节，0x00 补齐，TBL 编码——与游戏 Build sub_37C948 的
        /// maptable 显示名 strcpy 行为一致）。编码失败或超长返回 false。
        /// PS2 存档用 Shift-JIS(cp932) 编码，不依赖码表。
        /// </summary>
        public bool WriteLocationName(string name, out string error)
        {
            error = null;
            if (_buffer == null || _saveType != SaveType.ToaXxx)
            {
                error = "仅支持 TOA_XXX 存档。";
                return false;
            }
            int fieldSize = SaveOffsets.HEAD_LOCATION_NAME_SIZE;   // 64B（0x4C..0x8C）
            int maxBytes = fieldSize - 1;                            // 63B，保留 0x00 终止
            if (_platform == Platform.Ps2)
            {
                byte[] ps2Encoded = Encoding.GetEncoding(932).GetBytes(name);
                if (ps2Encoded.Length > maxBytes)
                {
                    error = string.Format("地名编码后为 {0} 字节，超过 {1} 字节上限。", ps2Encoded.Length, maxBytes);
                    return false;
                }
                byte[] ps2Buf = new byte[fieldSize];
                System.Buffer.BlockCopy(ps2Encoded, 0, ps2Buf, 0, ps2Encoded.Length);
                WriteBytes(SaveOffsets.HEAD_LOCATION_NAME, ps2Buf);
                return true;
            }
            if (!TblCodec.IsLoaded)
            {
                error = "码表未加载（new_patched.tbl），无法编码地名。";
                return false;
            }
            byte[] encoded = TblCodec.Encode(name, out List<string> invalidChars);
            if (invalidChars.Count > 0)
            {
                error = "以下字符无法用码表编码：" + string.Join("、", invalidChars);
                return false;
            }
            if (encoded.Length > maxBytes)
            {
                error = string.Format("地名编码后为 {0} 字节，超过 {1} 字节上限。", encoded.Length, maxBytes);
                return false;
            }
            byte[] buf = new byte[fieldSize];
            System.Buffer.BlockCopy(encoded, 0, buf, 0, encoded.Length);
            WriteBytes(SaveOffsets.HEAD_LOCATION_NAME, buf);
            return true;
        }

        /// <summary>读取角色名（charIndex 1-7，CHAR_NAME=0x04，16 字节，0x00 截断），优先码表解码；
        /// PS2 存档强制 Shift-JIS（即使码表已加载）</summary>
        public string ReadCharName(int charIndex)
        {
            int baseOff = GetCharBaseOffset(charIndex);
            if (baseOff == 0) return string.Empty;
            if (_platform == Platform.Ps2)
                return ReadShiftJisString(baseOff + SaveOffsets.CHAR_NAME, 16);
            if (TblCodec.IsLoaded)
                return TblCodec.Decode(ReadBytes(baseOff + SaveOffsets.CHAR_NAME, 16));
            return ReadShiftJisString(baseOff + SaveOffsets.CHAR_NAME, 16);
        }

        /// <summary>
        /// 写入角色名（16 字节字段，0x00 补齐；有效数据最多 15 字节）。
        /// 失败时 error 说明原因（中文），返回 false；成功 error=null 返回 true。
        /// </summary>
        public bool WriteCharName(int charIndex, string name, out string error)
        {
            error = null;
            if (_buffer == null || _saveType != SaveType.ToaXxx)
            {
                error = "仅支持 TOA_XXX 存档。";
                return false;
            }
            if (string.IsNullOrEmpty(name))
            {
                error = "名称不能为空。";
                return false;
            }
            int baseOff = GetCharBaseOffset(charIndex);
            if (baseOff == 0)
            {
                error = "无效的角色索引。";
                return false;
            }
            if (_platform == Platform.Ps2)
            {
                // PS2：Shift-JIS(cp932) 编码，不依赖 TBL 码表
                byte[] ps2Encoded = Encoding.GetEncoding(932).GetBytes(name);
                if (ps2Encoded.Length > 15)
                {
                    error = string.Format("名称编码后为 {0} 字节，超过 15 字节上限。", ps2Encoded.Length);
                    return false;
                }
                byte[] ps2Buf = new byte[16];
                System.Buffer.BlockCopy(ps2Encoded, 0, ps2Buf, 0, ps2Encoded.Length);
                WriteBytes(baseOff + SaveOffsets.CHAR_NAME, ps2Buf);
                return true;
            }
            if (!TblCodec.IsLoaded)
            {
                error = "码表未加载（new_patched.tbl），无法编码角色名。";
                return false;
            }

            byte[] encoded = TblCodec.Encode(name, out List<string> invalidChars);
            if (invalidChars.Count > 0)
            {
                error = "以下字符无法用码表编码：" + string.Join("、", invalidChars);
                return false;
            }
            if (encoded.Length > 15)
            {
                error = string.Format("名称编码后为 {0} 字节，超过 15 字节上限。", encoded.Length);
                return false;
            }

            byte[] buf = new byte[16];
            System.Buffer.BlockCopy(encoded, 0, buf, 0, encoded.Length);
            WriteBytes(baseOff + SaveOffsets.CHAR_NAME, buf);
            return true;
        }

        public byte[] ReadPartyOrder()
        {
            byte[] order = new byte[SaveOffsets.BODY_PARTY_ORDER_COUNT];
            for (int i = 0; i < SaveOffsets.BODY_PARTY_ORDER_COUNT; i++)
                order[i] = ReadU8(SaveOffsets.BODY_PARTY_ORDER + i);
            return order;
        }

        public void WritePartyOrder(byte[] order)
        {
            if (order == null || order.Length != SaveOffsets.BODY_PARTY_ORDER_COUNT) return;
            int count = 0;
            for (int i = 0; i < SaveOffsets.BODY_PARTY_ORDER_COUNT; i++)
            {
                WriteU8(SaveOffsets.BODY_PARTY_ORDER + i, order[i]);
                if (order[i] != 0) count++;
            }
            if (_saveType == SaveType.ToaXxx)
            {
                // 同步头部摘要（0x40 当前人数 / 0x44..0x49 队首顺序），避免存档槽预览滞后
                WriteU32(SaveOffsets.HEAD_PARTY_CURRENT_COUNT, (uint)count);
                for (int i = 0; i < SaveOffsets.BODY_PARTY_ORDER_COUNT; i++)
                    WriteU8(SaveOffsets.HEAD_PARTY_ORDER + i, order[i]);
            }
        }

        // ===== 剧情/支线跳跃附加副作用（XX0_EVENT 调试分支 Inst 指令）=====

        /// <summary>道具累加：按游戏 SetItemQtyWithClamp（sub_2F366C）上限夹取：
        /// flags&amp;0x100 → 99；否则上限 = 文件 0x541 的 cap 字节（3DS=20 / PS2=16）；flags&amp;0x80（唯一）→ 1。</summary>
        public void AddItemQuantity(int itemId, int qty)
        {
            if (itemId < 0 || itemId >= SaveOffsets.BODY_ITEM_COUNT || qty <= 0) return;
            int cur = ReadItemQty(itemId);
            int nv = ItemEquipMeta.ClampBagQty(itemId, cur + qty, GetItemBagCap());
            if (nv != cur) WriteU8(SaveOffsets.BODY_ITEM_ARRAY + itemId, (byte)nv);
        }

        /// <summary>Gald 增减（夹 0..99,999,999），同步头部副本。</summary>
        public void AddGald(long delta)
        {
            long cur = ReadU32(SaveOffsets.BODY_GALD);
            long nv = cur + delta;
            if (nv < 0) nv = 0;
            if (nv > 99999999) nv = 99999999;
            Gald = (uint)nv;
        }

        /// <summary>角色称号位（CHAR_TITLE_FLAGS bit）增/删（对应 0x447 ADD_TITLE / 0x44A REMOVE_TITLE）。</summary>
        public void SetCharTitleObtained(int charIndex, int titleIdx, bool obtained)
        {
            if (charIndex < 1 || charIndex >= SaveOffsets.CHAR_BASE_OFFSETS.Length) return;
            if (titleIdx < 0 || titleIdx > 31) return;
            int baseOff = GetCharBaseOffset(charIndex);
            if (baseOff == 0) return;
            uint flags = ReadU32(baseOff + SaveOffsets.CHAR_TITLE_FLAGS);
            uint bit = 1u << titleIdx;
            uint nf = obtained ? (flags | bit) : (flags & ~bit);
            if (nf != flags) WriteU32(baseOff + SaveOffsets.CHAR_TITLE_FLAGS, nf);
        }

        /// <summary>设置当前称号（仅当已获得该称号位时生效，与游戏 0x449 SET_CURRENT_TITLE 一致）。</summary>
        public void SetCharCurrentTitle(int charIndex, int titleIdx)
        {
            if (charIndex < 1 || charIndex >= SaveOffsets.CHAR_BASE_OFFSETS.Length) return;
            if (titleIdx < 0 || titleIdx > 31) return;
            int baseOff = GetCharBaseOffset(charIndex);
            if (baseOff == 0) return;
            uint flags = ReadU32(baseOff + SaveOffsets.CHAR_TITLE_FLAGS);
            if ((flags & (1u << titleIdx)) == 0) return;
            WriteU8(baseOff + SaveOffsets.CHAR_TITLE_INDEX, (byte)titleIdx);
        }

        /// <summary>日记条目解锁值（BOOK_SUB 0xBAD0+idx，对应 0x4D2 / sub_19E054）。</summary>
        public void SetDiaryEntry(int index, int value)
        {
            if (index < 0 || index >= SaveOffsets.BOOK_SUB_FLAGS_SIZE) return;
            WriteU8(SaveOffsets.BOOK_SUB_FLAGS_OFFSET + index, (byte)value);
        }

        /// <summary>料理取得位图 bit 置位/清零（对应 0x4B3 COOK_SET / 0x4B4 COOK_CLR）。</summary>
        public void SetCookBit(int bit, bool on)
        {
            if (bit < 0 || bit > 31) return;
            uint flags = ReadCookingFlags();
            uint nf = on ? (flags | (1u << bit)) : (flags & ~(1u << bit));
            if (nf != flags) WriteCookingFlags(nf);
        }

        /// <summary>料理熟练度（0..3 → 20*level，与 0x4B5 sub_1A6554 一致）。</summary>
        public void SetCookingMasteryLevel(int charIndex, int recipeIndex, int level)
        {
            if (level < 0) level = 0;
            if (level > 3) level = 3;
            WriteCookingMastery(charIndex, recipeIndex, (byte)(20 * level));
        }

        /// <summary>队伍：加入角色（charId 1..7，补到第一个空位，与 OP_415 sub_1A1A28 一致）。</summary>
        public void AddPartyMember(int charId)
        {
            if (charId <= 0 || charId > 7) return;
            int slots = 6;
            for (int i = 0; i < slots; i++)
                if (ReadU8(SaveOffsets.BODY_PARTY_ORDER + i) == charId) return;
            for (int i = 0; i < slots; i++)
            {
                if (ReadU8(SaveOffsets.BODY_PARTY_ORDER + i) == 0)
                {
                    WriteU8(SaveOffsets.BODY_PARTY_ORDER + i, (byte)charId);
                    return;
                }
            }
        }

        /// <summary>队伍：移除角色（前移补位，与 OP_416 sub_20DFA4 一致）。</summary>
        public void RemovePartyMember(int charId)
        {
            if (charId <= 0) return;
            int slots = 6;
            int idx = -1;
            for (int i = 0; i < slots; i++)
                if (ReadU8(SaveOffsets.BODY_PARTY_ORDER + i) == charId) { idx = i; break; }
            if (idx < 0) return;
            for (int i = idx; i < slots - 1; i++)
                WriteU8(SaveOffsets.BODY_PARTY_ORDER + i, ReadU8(SaveOffsets.BODY_PARTY_ORDER + i + 1));
            WriteU8(SaveOffsets.BODY_PARTY_ORDER + slots - 1, 0);
        }

        /// <summary>队伍补满 1..6（对应 ICB 349 / 调试入口 ICB 419）。</summary>
        public void FillParty()
        {
            for (int c = 1; c <= 6; c++) AddPartyMember(c);
        }

        public SaveData()
        {
            _buffer = null;
            _filePath = null;
            _saveType = SaveType.Unknown;
        }

        /// <summary>载入后是否有未保存的编辑（写入方法置位；Load/Save 后清零）。</summary>
        public bool Dirty { get; private set; }

        public bool Load(string filePath)
        {
            byte[] fileData = File.ReadAllBytes(filePath);
            int size = fileData.Length;

            if (size == SaveOffsets.TOA_XXX_SIZE)
            {
                _saveType = SaveType.ToaXxx;
                _platform = Platform.N3ds;
            }
            else if (size == SaveOffsets.PS2_TOA_XXX_SIZE)
            {
                _saveType = SaveType.ToaXxx;
                _platform = Platform.Ps2;
            }
            else if (size == SaveOffsets.TOASYS_SIZE)
            {
                _saveType = SaveType.Toasys;
                _platform = Platform.N3ds;
            }
            else if (size == SaveOffsets.PS2_TOASYS_SIZE)
            {
                _saveType = SaveType.Toasys;
                _platform = Platform.Ps2;
            }
            else
            {
                return false;
            }

            _buffer = fileData;
            _filePath = filePath;
            Dirty = false;
            return true;
        }

        /// <summary>保存时是否自动生成 .bak 备份（首次覆盖前创建一次，之后不更新）。
        /// 默认开启，由主窗口「工具」菜单切换。</summary>
        public static bool CreateBackupOnSave { get; set; } = true;

        public void Save(string filePath = null)
        {
            if (_buffer == null) return;

            string target = filePath ?? _filePath;

            // 如果加载的是 .bak 文件，保存时生成去掉 .bak 后缀的文件
            if (target.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
            {
                target = target.Substring(0, target.Length - 4);
            }

            // .bak 备份文件永不更新：仅在不存在时创建一次；可在「工具」菜单关闭
            if (CreateBackupOnSave)
            {
                string backupPath = target + ".bak";
                try
                {
                    if (!File.Exists(backupPath) && File.Exists(target))
                    {
                        File.Copy(target, backupPath, false);
                    }
                }
                catch { }
            }

            if (_saveType == SaveType.ToaXxx)
            {
                // 保存前按游戏逻辑(sub_37C948)从 body 角色块重建 HEAD 摘要区(0x94)，
                // 保证存档槽预览与编辑后的数据同步
                RebuildHeadSummary();
                if (_platform == Platform.Ps2)
                    ChecksumHelper.FixPs2ToaChecksum(_buffer);
                else
                    ChecksumHelper.FixToaChecksum(_buffer);
            }
            else if (_saveType == SaveType.Toasys)
            {
                if (_platform == Platform.Ps2)
                    ChecksumHelper.FixPs2ToasysChecksum(_buffer);
                else
                    ChecksumHelper.FixToasysChecksum(_buffer);
            }

            File.WriteAllBytes(target, _buffer);
            _filePath = target;
            Dirty = false;
        }

        public bool VerifyChecksum()
        {
            if (_buffer == null) return false;

            if (_saveType == SaveType.ToaXxx)
                return _platform == Platform.Ps2
                    ? ChecksumHelper.VerifyPs2ToaChecksum(_buffer)
                    : ChecksumHelper.VerifyToaChecksum(_buffer);
            if (_saveType == SaveType.Toasys)
                return _platform == Platform.Ps2
                    ? ChecksumHelper.VerifyPs2ToasysChecksum(_buffer)
                    : ChecksumHelper.VerifyToasysChecksum(_buffer);

            return false;
        }

        /// <summary>
        /// 就地重算当前存档的校验和（不落盘，供 UI 编辑后继续修改）。
        /// 按平台分发：PS2 主档/系统档与 3DS 的校验区域长度不同，混用会导致越界读或校验和错误。
        /// </summary>
        public void FixChecksum()
        {
            if (_buffer == null) return;

            if (_saveType == SaveType.ToaXxx)
            {
                if (_platform == Platform.Ps2)
                    ChecksumHelper.FixPs2ToaChecksum(_buffer);
                else
                    ChecksumHelper.FixToaChecksum(_buffer);
            }
            else if (_saveType == SaveType.Toasys)
            {
                if (_platform == Platform.Ps2)
                    ChecksumHelper.FixPs2ToasysChecksum(_buffer);
                else
                    ChecksumHelper.FixToasysChecksum(_buffer);
            }
        }

        /// <summary>
        /// 偏移翻译：把公开 API 接受的 3DS 语义偏移翻译为当前平台文件的实际字节偏移。
        /// N3ds 原样返回；PS2 主档按区间平移（同位区 / +4 / -24），3DS 专属常量区
        /// (0xABCC-0xABF0) 无对应字节则抛异常；PS2 系统档 [0,1552) 同位、其后 -28。
        /// 翻译只发生在本类私有原语内部，公开 API 绝不双重翻译。
        /// ⚠ 例外：字段/摄像机参考区 0xB50C..0xB800 内 0xB538..0xB5D0 窗口的 Δ 为 +32
        ///   （见 SaveOffsets.FIELD_REF_SEGMENTS；另 0xB530..0xB538 为 3DS 专属插入、无 PS2 对应）。
        ///   本函数用统一 +24 平移在该窗口会差 8 字节；该区为运行时参考数据、编辑器不读写，
        ///   故未特判。若要在此区定位 PS2 字节请用 SaveOffsets.FIELD_REF_SEGMENTS 逐段换算。
        /// </summary>
        private int MapOffset(int offset)
        {
            if (_platform != Platform.Ps2) return offset;
            if (_saveType == SaveType.Toasys)
            {
                // 3DS 系统档 [0x610,0x634) 为 36B 动作键位掩码，PS2 无对应（PS2 键位在 0x610 但只有 8B）
                if (offset >= 0x610 && offset < 0x634)
                    throw new InvalidOperationException("3DS 专属系统键位区(0x610-0x634)在 PS2 系统存档中无对应字节");
                return offset < SaveOffsets.SYS_MAP_IDENTITY_END ? offset : offset - 28;
            }
            if (offset < SaveOffsets.PS2_MAP_IDENTITY_END) return offset;
            if (offset < SaveOffsets.PS2_MAP_PLUS4_END) return offset + 4;
            if (offset < SaveOffsets.DS_ONLY_REGION_END)
                throw new InvalidOperationException("3DS 专属区域(0xABCC-0xABF0)在 PS2 存档中无对应字节");
            return offset - 24;
        }

        /// <summary>
        /// 统一边界校验：把语义偏移翻译为实际偏移，并校验 null 缓冲 / 负偏移 / 越界。
        /// 以前无校验，越界会被 UI 的空 catch 吞掉变成"改了没生效"；现在抛带诊断信息的异常。
        /// </summary>
        private int CheckedOffset(int offset, int length)
        {
            if (_buffer == null) throw new InvalidOperationException("存档缓冲区尚未加载。");
            if (length < 0) throw new ArgumentOutOfRangeException("length", length, "读取/写入长度为负。");
            if (offset < 0) throw new ArgumentOutOfRangeException("offset", offset, "语义偏移为负。");
            int off = MapOffset(offset);
            if (off < 0 || off > _buffer.Length - length)
                throw new ArgumentOutOfRangeException("offset", offset,
                    string.Format("偏移越界：语义 0x{0:X} → 实际 0x{1:X}，长度 {2}，缓冲区 {3}（平台 {4}，类型 {5}）",
                        offset, off, length, _buffer.Length, _platform, _saveType));
            return off;
        }

        public uint ReadU32(int offset)
        {
            int off = CheckedOffset(offset, 4);
            return BitConverter.ToUInt32(_buffer, off);
        }

        public void WriteU32(int offset, uint value)
        {
            int off = CheckedOffset(offset, 4);
            byte[] bytes = BitConverter.GetBytes(value);
            System.Buffer.BlockCopy(bytes, 0, _buffer, off, 4);
            Dirty = true;
        }

        public ushort ReadU16(int offset)
        {
            int off = CheckedOffset(offset, 2);
            return BitConverter.ToUInt16(_buffer, off);
        }

        public void WriteU16(int offset, ushort value)
        {
            int off = CheckedOffset(offset, 2);
            byte[] bytes = BitConverter.GetBytes(value);
            System.Buffer.BlockCopy(bytes, 0, _buffer, off, 2);
            Dirty = true;
        }

        public byte ReadU8(int offset)
        {
            return _buffer[CheckedOffset(offset, 1)];
        }

        public void WriteU8(int offset, byte value)
        {
            _buffer[CheckedOffset(offset, 1)] = value;
            Dirty = true;
        }

        public void WriteByte(int offset, byte value)
        {
            _buffer[CheckedOffset(offset, 1)] = value;
            Dirty = true;
        }

        public float ReadFloat(int offset)
        {
            int off = CheckedOffset(offset, 4);
            return BitConverter.ToSingle(_buffer, off);
        }

        public void WriteFloat(int offset, float value)
        {
            int off = CheckedOffset(offset, 4);
            byte[] bytes = BitConverter.GetBytes(value);
            System.Buffer.BlockCopy(bytes, 0, _buffer, off, 4);
            Dirty = true;
        }

        public byte[] ReadBytes(int offset, int count)
        {
            int off = CheckedOffset(offset, count);
            byte[] result = new byte[count];
            System.Buffer.BlockCopy(_buffer, off, result, 0, count);
            return result;
        }

        public void WriteBytes(int offset, byte[] data)
        {
            if (data == null) throw new ArgumentNullException("data");
            int off = CheckedOffset(offset, data.Length);
            System.Buffer.BlockCopy(data, 0, _buffer, off, data.Length);
            Dirty = true;
        }

        public string ReadShiftJisString(int offset, int maxLength)
        {
            int off = CheckedOffset(offset, Math.Max(0, maxLength));
            Encoding shiftJis = Encoding.GetEncoding(932);
            int nullIndex = -1;
            for (int i = off; i < off + maxLength; i++)
            {
                if (_buffer[i] == 0)
                {
                    nullIndex = i - off;
                    break;
                }
            }
            int count = nullIndex >= 0 ? nullIndex : maxLength;
            if (count == 0) return string.Empty;
            return shiftJis.GetString(_buffer, off, count);
        }

        public int GetCharBaseOffset(int charIndex)
        {
            if (charIndex < 1 || charIndex > 7) return 0;
            return SaveOffsets.CHAR_BASE_OFFSETS[charIndex];
        }

        /// <summary>背包数量：0x542+id，存的是"未装备"的份数（穿在身上的不在此表）。</summary>
        public byte ReadItemQty(int itemId)
        {
            if (itemId < 0 || itemId >= SaveOffsets.BODY_ITEM_COUNT) return 0;
            return ReadU8(SaveOffsets.BODY_ITEM_ARRAY + itemId);
        }

        /// <summary>写入背包数量并按游戏 SetItemQtyWithClamp 规则（99 / cap 字节 / 唯一1件）钳制。</summary>
        public int WriteItemQtyClamped(int itemId, int qty)
        {
            if (itemId < 0 || itemId >= SaveOffsets.BODY_ITEM_COUNT) return 0;
            int nv = ItemEquipMeta.ClampBagQty(itemId, qty, GetItemBagCap());
            WriteU8(SaveOffsets.BODY_ITEM_ARRAY + itemId, (byte)nv);
            return nv;
        }

        /// <summary>道具数量上限字节（文件 0x541；3DS=20 / PS2=16，经 MapOffset 自动翻译）。</summary>
        public int GetItemBagCap()
        {
            return ReadU8(SaveOffsets.BODY_ITEM_CAP_BYTE);
        }

        /// <summary>读装备槽位（0..3）道具 ID。</summary>
        public ushort ReadEquipSlot(int charIndex, int slot)
        {
            if (slot < 0 || slot >= SaveOffsets.CHAR_EQUIP_SLOT_COUNT) return 0;
            int baseOff = GetCharBaseOffset(charIndex);
            if (baseOff == 0) return 0;
            return ReadU16(baseOff + SaveOffsets.CHAR_EQUIP_ARRAY + slot * SaveOffsets.CHAR_EQUIP_SLOT_SIZE);
        }

        /// <summary>写装备槽位（0..3）道具 ID（只写槽位；背包/属性重算走 EquipService.ChangeEquipment）。</summary>
        public void WriteEquipSlot(int charIndex, int slot, ushort id)
        {
            if (slot < 0 || slot >= SaveOffsets.CHAR_EQUIP_SLOT_COUNT) return;
            int baseOff = GetCharBaseOffset(charIndex);
            if (baseOff == 0) return;
            WriteU16(baseOff + SaveOffsets.CHAR_EQUIP_ARRAY + slot * SaveOffsets.CHAR_EQUIP_SLOT_SIZE, id);
        }

        /// <summary>读響律符 ID（游戏 char+0x90 是 u32，编辑器偏移 0x94）。</summary>
        public uint ReadCcoreId(int charIndex)
        {
            int baseOff = GetCharBaseOffset(charIndex);
            if (baseOff == 0) return 0;
            return ReadU32(baseOff + SaveOffsets.CHAR_KYOURITSUFU);
        }

        /// <summary>写響律符 ID（整 32 位，高 16 位清零——游戏 sub_36902C 即 dword 写）。</summary>
        public void WriteCcoreId(int charIndex, uint id)
        {
            int baseOff = GetCharBaseOffset(charIndex);
            if (baseOff == 0) return;
            WriteU32(baseOff + SaveOffsets.CHAR_KYOURITSUFU, id);
        }

        public ushort ReadKyouritsufu(int charIndex)
        {
            uint id = ReadCcoreId(charIndex);
            return id > ushort.MaxValue ? (ushort)0 : (ushort)id;
        }

        public void WriteKyouritsufu(int charIndex, ushort id)
        {
            WriteCcoreId(charIndex, id);
        }

        public ushort ReadFSChamberProgress(int charIndex, int arteSlot, int colorIndex)
        {
            int baseOff = GetCharBaseOffset(charIndex);
            if (baseOff == 0) return 0;
            if (arteSlot < 0 || arteSlot >= SaveOffsets.CHAR_ARTE_USAGE_COUNT) return 0;
            if (colorIndex < 0 || colorIndex >= SaveOffsets.CHAR_FS_CHAMBER_STONE_COUNT) return 0;
            int recordOffset = baseOff + SaveOffsets.CHAR_FS_CHAMBER_STONES + arteSlot * SaveOffsets.CHAR_FS_CHAMBER_RECORD_SIZE;
            return ReadU16(recordOffset + SaveOffsets.CHAR_FS_CHAMBER_COLOR_OFFSET + colorIndex * 2);
        }

        public void WriteFSChamberProgress(int charIndex, int arteSlot, int colorIndex, ushort value)
        {
            int baseOff = GetCharBaseOffset(charIndex);
            if (baseOff == 0) return;
            if (arteSlot < 0 || arteSlot >= SaveOffsets.CHAR_ARTE_USAGE_COUNT) return;
            if (colorIndex < 0 || colorIndex >= SaveOffsets.CHAR_FS_CHAMBER_STONE_COUNT) return;
            if (value > 100) value = 100;
            int recordOffset = baseOff + SaveOffsets.CHAR_FS_CHAMBER_STONES + arteSlot * SaveOffsets.CHAR_FS_CHAMBER_RECORD_SIZE;
            WriteU16(recordOffset + SaveOffsets.CHAR_FS_CHAMBER_COLOR_OFFSET + colorIndex * 2, value);
        }

        public byte ReadFSChamberEquippedType(int charIndex, int arteSlot)
        {
            int baseOff = GetCharBaseOffset(charIndex);
            if (baseOff == 0) return 0;
            if (arteSlot < 0 || arteSlot >= SaveOffsets.CHAR_ARTE_USAGE_COUNT) return 0;
            int recordOffset = baseOff + SaveOffsets.CHAR_FS_CHAMBER_EQUIPPED_TYPE + arteSlot * SaveOffsets.CHAR_FS_CHAMBER_RECORD_SIZE;
            return ReadU8(recordOffset);
        }

        public void WriteFSChamberEquippedType(int charIndex, int arteSlot, byte stoneType)
        {
            int baseOff = GetCharBaseOffset(charIndex);
            if (baseOff == 0) return;
            if (arteSlot < 0 || arteSlot >= SaveOffsets.CHAR_ARTE_USAGE_COUNT) return;
            if (stoneType > 4) return;
            int recordOffset = baseOff + SaveOffsets.CHAR_FS_CHAMBER_EQUIPPED_TYPE + arteSlot * SaveOffsets.CHAR_FS_CHAMBER_RECORD_SIZE;
            WriteU8(recordOffset, stoneType);
        }

        public int GetFSChamberLevel(int charIndex, int arteSlot, int colorIndex)
        {
            ushort progress = ReadFSChamberProgress(charIndex, arteSlot, colorIndex);
            if (progress >= 100) return 6;
            if (progress >= 80) return 5;
            if (progress >= 60) return 4;
            if (progress >= 40) return 3;
            if (progress >= 20) return 2;
            return 1;
        }

        public void SetFSChamberLevel(int charIndex, int arteSlot, int colorIndex, int level)
        {
            if (level < 1 || level > 6) return;
            ushort progress = (ushort)(20 * (level - 1));
            WriteFSChamberProgress(charIndex, arteSlot, colorIndex, progress);
        }

        /// <summary>
        /// 读/写 FS 谱石容量上限 = 该色谱石的道具持有数（0x542 + 122+colorIndex），
        /// **全局值，不分角色**（旧签名带 charIndex 但内部恒用 1，属废弃参数，已移除）。
        /// </summary>
        public byte ReadFSStoneMax(int colorIndex)
        {
            if (colorIndex < 0 || colorIndex >= SaveOffsets.FS_CHAMBER_MAX_COUNT) return 0;
            return ReadU8(SaveOffsets.BODY_ITEM_ARRAY + SaveOffsets.FS_STONE_ITEM_BASE + colorIndex);
        }

        public void WriteFSStoneMax(int colorIndex, byte value)
        {
            if (colorIndex < 0 || colorIndex >= SaveOffsets.FS_CHAMBER_MAX_COUNT) return;
            if (value > 99) value = 99;   // 与背包可叠道具上限一致
            WriteU8(SaveOffsets.BODY_ITEM_ARRAY + SaveOffsets.FS_STONE_ITEM_BASE + colorIndex, value);
        }

        public byte ReadCookingMastery(int charIndex, int recipeIndex)
        {
            if (charIndex < 1 || charIndex >= SaveOffsets.CHAR_BASE_OFFSETS.Length) return 0;
            if (recipeIndex < 0 || recipeIndex >= 20) return 0;
            return ReadU8(SaveOffsets.CHAR_BASE_OFFSETS[charIndex] + SaveOffsets.CHAR_COOKING_PROFICIENCY + recipeIndex);
        }

        public void WriteCookingMastery(int charIndex, int recipeIndex, byte value)
        {
            if (charIndex < 1 || charIndex >= SaveOffsets.CHAR_BASE_OFFSETS.Length) return;
            if (recipeIndex < 0 || recipeIndex >= 20) return;
            if (value > 60) value = 60;   // 3 星 = 60（0/20/40/60）
            WriteU8(SaveOffsets.CHAR_BASE_OFFSETS[charIndex] + SaveOffsets.CHAR_COOKING_PROFICIENCY + recipeIndex, value);
        }

        public int GetCookingMasteryStar(byte masteryValue)
        {
            int star = masteryValue / 20;
            return star > 3 ? 3 : star;
        }

        public uint ReadCookingFlags()
        {
            return ReadU32(SaveOffsets.COOKING_DATA_OFFSET);
        }

        public void WriteCookingFlags(uint flags)
        {
            WriteU32(SaveOffsets.COOKING_DATA_OFFSET, flags);
        }

        public byte[] GetItemQuantities()
        {
            return ReadBytes(SaveOffsets.BODY_ITEM_ARRAY, SaveOffsets.BODY_ITEM_COUNT);
        }

        public void SetItemQuantity(int itemId, byte quantity)
        {
            if (itemId < 0 || itemId >= SaveOffsets.BODY_ITEM_COUNT) return;
            if (quantity > 99) quantity = 99;
            WriteU8(SaveOffsets.BODY_ITEM_ARRAY + itemId, quantity);
        }

        public uint ReadLuckBase(int charIndex)
        {
            int baseOff = GetCharBaseOffset(charIndex);
            if (baseOff == 0) return 0;
            return ReadU32(baseOff + SaveOffsets.CHAR_LUCK);
        }

        public void WriteLuckBase(int charIndex, uint value)
        {
            if (value > 120) value = 120;
            int baseOff = GetCharBaseOffset(charIndex);
            if (baseOff == 0) return;
            WriteU32(baseOff + SaveOffsets.CHAR_LUCK, value);
            uint total = value + ReadLuckEquipBonus(charIndex);
            if (total > 120) total = 120;
            WriteU32(baseOff + SaveOffsets.CHAR_LUCK_TOTAL, total);
        }

        public uint ReadLuckEquipBonus(int charIndex)
        {
            int baseOff = GetCharBaseOffset(charIndex);
            if (baseOff == 0) return 0;
            return ReadU32(baseOff + SaveOffsets.CHAR_EQUIP_LUK);
        }

        public void WriteLuckEquipBonus(int charIndex, uint value)
        {
            int baseOff = GetCharBaseOffset(charIndex);
            if (baseOff == 0) return;
            WriteU32(baseOff + SaveOffsets.CHAR_EQUIP_LUK, value);
            uint total = value + ReadLuckBase(charIndex);
            if (total > 120) total = 120;
            WriteU32(baseOff + SaveOffsets.CHAR_LUCK_TOTAL, total);
        }

        public ushort ReadOvlGauge(int charIndex)
        {
            int baseOff = GetCharBaseOffset(charIndex);
            if (baseOff == 0) return 0;
            return ReadU16(baseOff + SaveOffsets.CHAR_OVL_GAUGE);
        }

        public void WriteOvlGauge(int charIndex, ushort value)
        {
            if (value > 1000) value = 1000;
            int baseOff = GetCharBaseOffset(charIndex);
            if (baseOff == 0) return;
            WriteU16(baseOff + SaveOffsets.CHAR_OVL_GAUGE, value);
            int headerEntry = FindOvlHeaderEntry(charIndex);
            if (headerEntry >= 0)
                WriteU32(headerEntry + SaveOffsets.CHAR_OVL_HEADER_GAUGE_OFFSET, value);
        }

        private int FindOvlHeaderEntry(int charIndex)
        {
            for (int i = 0; i < 6; i++)
            {
                int entryBase = SaveOffsets.CHAR_OVL_GAUGE_HEADER_BASE + i * SaveOffsets.CHAR_OVL_HEADER_ENTRY_SIZE;
                uint slotIdx = ReadU32(entryBase);
                if (slotIdx == charIndex)
                    return entryBase;
            }
            return -1;
        }

        // 旧 ReadCCoreBonus/WriteCCoreBonus 已删除：它们把 0x50..0x60（实为装备合计）误当 C·コア加成。
        // 響律符成长加成实际在 0x98..0xA2（u16），由升级/AD 技能维护；需要时请直接用 ReadU16/WriteU16。

        /// <summary>
        /// 依据游戏保存逻辑（sub_37C948 头摘要循环）从 body 角色块重建 HEAD 摘要区（0x94 起，每条目 48 字节）。
        /// 条目布局（相对 0x94+48n）：+0 角色ID、+4..+19 名字16B、+20 等级u8、+24 HP总值、
        /// +28 MP总值、+32 当前HP、+36 当前TP、+40 OVL(u16 来源 0x324)。
        /// </summary>
        public int RebuildHeadSummary()
        {
            if (_buffer == null || _saveType != SaveType.ToaXxx) return 0;

            // 先清零 6 条摘要槽（避免队伍减员后残留旧条目/旧 padding），再按 body 队伍顺序重建
            int headerBase = SaveOffsets.CHAR_OVL_GAUGE_HEADER_BASE;
            int headerBytes = 6 * SaveOffsets.CHAR_OVL_HEADER_ENTRY_SIZE;
            byte[] zero = new byte[headerBytes];
            WriteBytes(headerBase, zero);

            int partyCount = 0;
            for (int i = 0; i < SaveOffsets.BODY_PARTY_ORDER_COUNT; i++)
                if (ReadU8(SaveOffsets.BODY_PARTY_ORDER + i) != 0) partyCount++;
            WriteU32(SaveOffsets.HEAD_PARTY_CURRENT_COUNT, (uint)partyCount);
            for (int i = 0; i < SaveOffsets.BODY_PARTY_ORDER_COUNT; i++)
                WriteU8(SaveOffsets.HEAD_PARTY_ORDER + i, ReadU8(SaveOffsets.BODY_PARTY_ORDER + i));
            WriteU8(SaveOffsets.HEAD_PARTY_ORDER + SaveOffsets.BODY_PARTY_ORDER_COUNT, 0);
            WriteU8(SaveOffsets.HEAD_PARTY_ORDER + SaveOffsets.BODY_PARTY_ORDER_COUNT + 1, 0);

            // 以 body 队伍顺序(0x7C4, 1-based 角色 ID)为准重建
            int rebuilt = 0;
            for (int i = 0; i < 6 && i < SaveOffsets.BODY_PARTY_ORDER_COUNT; i++)
            {
                int roleId = ReadU8(SaveOffsets.BODY_PARTY_ORDER + i);
                if (roleId < 1 || roleId > 7) continue;
                int baseOff = GetCharBaseOffset(roleId);
                if (baseOff == 0) continue;

                int entry = SaveOffsets.CHAR_OVL_GAUGE_HEADER_BASE + rebuilt * SaveOffsets.CHAR_OVL_HEADER_ENTRY_SIZE;
                WriteU32(entry + 0, (uint)roleId);
                byte[] name = ReadBytes(baseOff + SaveOffsets.CHAR_NAME, 16);
                WriteBytes(entry + 4, name);
                WriteU8(entry + 20, (byte)(ReadU32(baseOff + SaveOffsets.CHAR_LEVEL) & 0xFF));
                WriteU32(entry + 24, ReadU32(baseOff + SaveOffsets.CHAR_MAXHP_COPY));  // HP 总值
                WriteU32(entry + 28, ReadU32(baseOff + SaveOffsets.CHAR_MAXTP_COPY));  // MP 总值
                WriteU32(entry + 32, ReadU32(baseOff + SaveOffsets.CHAR_HP));
                WriteU32(entry + 36, ReadU32(baseOff + SaveOffsets.CHAR_TP));
                WriteU32(entry + 40, ReadOvlGauge(roleId));
                rebuilt++;
            }
            return rebuilt;
        }
    }
}
