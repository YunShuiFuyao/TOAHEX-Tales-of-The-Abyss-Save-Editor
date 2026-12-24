using System;
using System.Collections.Generic;
using System.Linq;

namespace TOAHEX
{
    /// <summary>
    /// 装备/背包联动服务：候选过滤（按道具掩码+槽位类型）、换装时的背包增减与钳制、
    /// 以及属性重算（复刻游戏 sub_2B17D8 及其子函数）。
    /// 游戏规则证据见《装备快捷修改与背包联动分析报告.md》。
    /// </summary>
    public static class EquipService
    {
        public enum EquipChangeStatus
        {
            Ok = 0,
            InvalidChar,
            InvalidSlot,
            InvalidItem,
            NotInBag,
            CoreInUse,
        }

        public const int SlotWeapon = 0;
        public const int SlotArmor = 1;
        public const int SlotAccessory1 = 2;
        public const int SlotAccessory2 = 3;
        public const int SlotCore = 4;
        public const int CoreIdMin = 92;
        public const int CoreIdMax = 121;

        /// <summary>中文角色名（显示时经 Lang.T 翻译）。</summary>
        public static readonly string[] CharNamesCn = { "", "卢克", "缇娅", "杰德", "阿妮丝", "凯", "娜塔莉亚", "阿修" };

        public static string CharName(int charIndex)
        {
            if (charIndex < 1 || charIndex >= CharNamesCn.Length) return charIndex.ToString();
            return Lang.T(CharNamesCn[charIndex]);
        }

        /// <summary>该槽位对应的道具类型（slot 0..3；slot 4 为響律符见 IsValidForSlot）。</summary>
        private static bool MatchSlotType(int slot, byte type)
        {
            switch (slot)
            {
                case SlotWeapon: return type == 5;
                case SlotArmor: return type == 6;
                case SlotAccessory1: return type == 7;
                case SlotAccessory2: return type >= 8 && type <= 12;
                default: return false;
            }
        }

        /// <summary>校验该角色该槽位能否使用该道具 ID（0 = 空，恒合法）。</summary>
        public static bool IsValidForSlot(int charIndex, int slot, int id)
        {
            if (id == 0) return charIndex >= 1 && charIndex <= 7 && slot >= 0 && slot <= 4;
            if (charIndex < 1 || charIndex > 7 || slot < 0 || slot > 4) return false;
            if (slot == SlotCore) return id >= CoreIdMin && id <= CoreIdMax;
            if (id < 0 || id >= ItemEquipMeta.Count) return false;
            var m = ItemEquipMeta.Get(id);
            if (!MatchSlotType(slot, m.Type)) return false;
            return (m.CharMask & (1 << (charIndex - 1))) != 0;
        }

        /// <summary>某角色某槽位的合法候选道具 ID（不含 0）。slot 4 返回響律符 92..121。</summary>
        public static List<int> GetCandidateIds(int charIndex, int slot)
        {
            var list = new List<int>();
            if (charIndex < 1 || charIndex > 7 || slot < 0 || slot > 4) return list;
            if (slot == SlotCore)
            {
                for (int id = CoreIdMin; id <= CoreIdMax; id++) list.Add(id);
                return list;
            }
            int bit = 1 << (charIndex - 1);
            for (int id = 1; id < ItemEquipMeta.Count; id++)
            {
                var m = ItemEquipMeta.Get(id);
                if ((m.CharMask & bit) == 0) continue;
                if (!MatchSlotType(slot, m.Type)) continue;
                list.Add(id);
            }
            return list;
        }

        /// <summary>读取角色槽位道具 ID（slot 0..3；slot 4 = 響律符 ID）。</summary>
        public static int GetSlotId(SaveData save, int charIndex, int slot)
        {
            if (save == null || charIndex < 1 || charIndex > 7) return 0;
            int baseOff = save.GetCharBaseOffset(charIndex);
            if (baseOff == 0) return 0;
            if (slot == SlotCore) return (int)save.ReadU32(baseOff + SaveOffsets.CHAR_KYOURITSUFU);
            if (slot < 0 || slot > 3) return 0;
            return save.ReadU16(baseOff + SaveOffsets.CHAR_EQUIP_ARRAY + slot * SaveOffsets.CHAR_EQUIP_SLOT_SIZE);
        }

        /// <summary>该道具当前被哪些角色穿戴（普通装备扫描 4 槽，響律符看 +0x94）。</summary>
        public static List<int> GetWearerChars(SaveData save, int itemId, int slot)
        {
            var chars = new List<int>();
            if (save == null || itemId <= 0) return chars;
            for (int c = 1; c <= 7; c++)
            {
                if (slot == SlotCore)
                {
                    if (GetSlotId(save, c, SlotCore) == itemId) chars.Add(c);
                    continue;
                }
                for (int s = 0; s < 4; s++)
                {
                    if (GetSlotId(save, c, s) == itemId) { chars.Add(c); break; }
                }
            }
            return chars;
        }

        /// <summary>背包数量 + 穿戴者描述（供选择器显示）。</summary>
        public static string DescribeOwnership(SaveData save, int itemId, int slot, int charIndex, string noneText)
        {
            if (itemId == 0) return string.Empty;
            int bag = save != null ? save.ReadItemQty(itemId) : 0;
            var wearers = GetWearerChars(save, itemId, slot);
            var otherWearers = wearers.Where(c => c != charIndex).Select(CharName).ToList();
            string bagText = Lang.T("背包") + "×" + bag;
            if (otherWearers.Count > 0)
                return bagText + " · " + string.Format(Lang.T("穿戴:{0}"), string.Join(",", otherWearers.ToArray()));
            return bagText;
        }

        private static int PctAdd(SaveData save, int itemId, uint flag)
        {
            if (itemId <= 0) return 0;
            var m = ItemEquipMeta.Get(itemId);
            return (m.BonusFlags & flag) != 0 ? m.BonusValue : 0;
        }

        private static int FlatAtk(int id)   // sub_27EF28：type 5/12 → StatA (+0x100 补 BonusValue)
        {
            if (id <= 0) return 0;
            var m = ItemEquipMeta.Get(id);
            int v = (m.Type == 5 || m.Type == 12) ? m.StatA : 0;
            if ((m.BonusFlags & 0x100u) != 0) v += m.BonusValue;
            return v;
        }

        private static int FlatSpAtk(int id) // sub_27E174：type 5/12 → StatB
        {
            if (id <= 0) return 0;
            var m = ItemEquipMeta.Get(id);
            return (m.Type == 5 || m.Type == 12) ? m.StatB : 0;
        }

        private static int FlatDef(int id)   // sub_27EED0：type 6..11 → StatA (+0x200)
        {
            if (id <= 0) return 0;
            var m = ItemEquipMeta.Get(id);
            int v = (m.Type >= 6 && m.Type <= 11) ? m.StatA : 0;
            if ((m.BonusFlags & 0x200u) != 0) v += m.BonusValue;
            return v;
        }

        private static int FlatSpDef(int id) // sub_27E12C：type 6..11 → StatB
        {
            if (id <= 0) return 0;
            var m = ItemEquipMeta.Get(id);
            return (m.Type >= 6 && m.Type <= 11) ? m.StatB : 0;
        }

        private static int FlatAgi(int id)   // sub_27E0F0：0x1000 补 BonusValue；type 10 → Flags30
        {
            if (id <= 0) return 0;
            var m = ItemEquipMeta.Get(id);
            int v = (m.BonusFlags & 0x1000u) != 0 ? m.BonusValue : 0;
            if (m.Type == 10) v = m.Flags30;
            return v;
        }

        private static int FlatLuck(int id)  // sub_27E0C0：0x2000 补 BonusValue
        {
            if (id <= 0) return 0;
            var m = ItemEquipMeta.Get(id);
            return (m.BonusFlags & 0x2000u) != 0 ? m.BonusValue : 0;
        }

        private static long Clamp(long v, long lo, long hi)
        {
            if (v < lo) return lo;
            if (v > hi) return hi;
            return v;
        }

        /// <summary>
        /// 重算角色装备相关派生字段，等价于游戏 sub_2B17D8（装备变动后/升级后调用）。
        /// 写入：8 个装备合计（编辑器 0x48..0x64）+ 8 个总值（0x68..0x84）+ 当前 HP/TP 钳制。
        /// 不触碰 0x98..0xA2 的成長/加成累加值（那是升级/AD 技能维护的）。
        /// </summary>
        public static void RecomputeCharStats(SaveData save, int charIndex)
        {
            if (save == null || charIndex < 1 || charIndex > 7) return;
            int b = save.GetCharBaseOffset(charIndex);
            if (b == 0) return;

            int[] eq = new int[4];
            for (int s = 0; s < 4; s++) eq[s] = GetSlotId(save, charIndex, s);

            // ---- 装备合计（游戏 3C3880..2B1820 写入的中间值）----
            long sumHp = 0, sumTp = 0, sumAtk = 0, sumSpAtk = 0, sumDef = 0, sumSpDef = 0, sumAgi = 0, sumLuck = 0;
            int pctHp = 0, pctTp = 0, pctSpAtk = 0, pctSpDef = 0;
            for (int i = 0; i < 4; i++)
            {
                int id = eq[i];
                if (id <= 0) continue;
                sumHp += PctAdd(save, id, 0x10000u); pctHp += PctAdd(save, id, 0x40000u);
                sumTp += PctAdd(save, id, 0x20000u); pctTp += PctAdd(save, id, 0x80000u);
                sumAtk += FlatAtk(id);
                sumSpAtk += FlatSpAtk(id); pctSpAtk += PctAdd(save, id, 0x400u);
                sumDef += FlatDef(id);
                sumSpDef += FlatSpDef(id); pctSpDef += PctAdd(save, id, 0x800u);
                sumAgi += FlatAgi(id);
                sumLuck += FlatLuck(id);
            }

            // ---- 基值 ----
            long baseHp = save.ReadU32(b + SaveOffsets.CHAR_MAXHP);   // 0x28
            long baseTp = save.ReadU32(b + SaveOffsets.CHAR_MAXTP);   // 0x2C
            long baseAtk10 = save.ReadU32(b + SaveOffsets.CHAR_PATK); // 0x30 ×10
            long baseSpAtk10 = save.ReadU32(b + SaveOffsets.CHAR_PDEF); // 0x34 实为谱攻基值 ×10
            long baseDef10 = save.ReadU32(b + SaveOffsets.CHAR_FATK); // 0x38 实为物防基值 ×10
            long baseSpDef10 = save.ReadU32(b + SaveOffsets.CHAR_FDEF); // 0x3C ×10
            long baseAgi10 = save.ReadU32(b + SaveOffsets.CHAR_AGI); // 0x40 敏捷基值 ×10（总值在 CHAR_BASE_AGI 0x80）
            long baseLuck = save.ReadU32(b + SaveOffsets.CHAR_LUCK);  // 0x44

            // ---- 加成累加（u16，由升级/AD 技能维护，原样读入）----
            long bonusAtk = save.ReadU16(b + SaveOffsets.CHAR_STAT_BONUS_PATK);   // 0x98
            long bonusSpAtk = save.ReadU16(b + SaveOffsets.CHAR_STAT_BONUS_FATK); // 0x9A
            long bonusDef = save.ReadU16(b + SaveOffsets.CHAR_STAT_BONUS_PDEF);   // 0x9C
            long bonusSpDef = save.ReadU16(b + SaveOffsets.CHAR_STAT_BONUS_FDEF); // 0x9E
            long bonusAgi = save.ReadU16(b + SaveOffsets.CHAR_STAT_BONUS_AGI);    // 0xA2

            // ---- 总值（与游戏同样的浮点百分比截断）----
            long hpGross = baseHp + sumHp;
            long totalHp = hpGross + (long)(float)(hpGross * (pctHp * 0.01f));
            totalHp = Clamp(totalHp, 0, 9999);

            long tpGross = baseTp + sumTp;
            long totalTp = tpGross + (long)(float)(tpGross * (pctTp * 0.01f));
            totalTp = Clamp(totalTp, 0, 999);

            long totalAtk = baseAtk10 / 10 + sumAtk + bonusAtk;
            totalAtk = Clamp(totalAtk, 0, 9999);

            long spAtkGross = baseSpAtk10 / 10 + sumSpAtk + bonusSpAtk;
            long totalSpAtk = spAtkGross + (long)(float)(spAtkGross * (pctSpAtk * 0.01f));
            totalSpAtk = Clamp(totalSpAtk, 0, 9999);

            long totalDef = baseDef10 / 10 + sumDef + bonusDef;
            totalDef = Clamp(totalDef, 0, 9999);

            long spDefGross = baseSpDef10 / 10 + sumSpDef + bonusSpDef;
            long totalSpDef = spDefGross + (long)(float)(spDefGross * (pctSpDef * 0.01f));
            totalSpDef = Clamp(totalSpDef, 0, 9999);

            long totalAgi = baseAgi10 / 10 + sumAgi + bonusAgi;
            totalAgi = Clamp(totalAgi, 0, 9999);

            long totalLuck = baseLuck + sumLuck;
            totalLuck = Clamp(totalLuck, 0, 120);

            // ---- 写回装备合计 ----
            save.WriteU32(b + 0x48, (uint)sumHp);      // 游戏 +0x44 HP 合计（编辑器 CHAR_BASE_* 之前的空档）
            save.WriteU32(b + 0x4C, (uint)sumTp);      // 游戏 +0x48 TP 合计
            save.WriteU32(b + SaveOffsets.CHAR_CCORE_PATK, (uint)sumAtk);   // 0x50 物攻合计
            save.WriteU32(b + SaveOffsets.CHAR_CCORE_PDEF, (uint)sumSpAtk); // 0x54 谱攻合计
            save.WriteU32(b + SaveOffsets.CHAR_CCORE_FATK, (uint)sumDef);   // 0x58 物防合计
            save.WriteU32(b + SaveOffsets.CHAR_CCORE_FDEF, (uint)sumSpDef); // 0x5C 谱防合计
            save.WriteU32(b + SaveOffsets.CHAR_CCORE_AGI, (uint)sumAgi);    // 0x60 敏捷合计
            save.WriteU32(b + SaveOffsets.CHAR_EQUIP_LUK, (uint)sumLuck);   // 0x64 幸运合计

            // ---- 写回总值 ----
            save.WriteU32(b + SaveOffsets.CHAR_MAXHP_COPY, (uint)totalHp); // 0x68
            save.WriteU32(b + SaveOffsets.CHAR_MAXTP_COPY, (uint)totalTp); // 0x6C
            save.WriteU32(b + SaveOffsets.CHAR_BASE_PATK, (uint)totalAtk); // 0x70 物攻总
            save.WriteU32(b + SaveOffsets.CHAR_BASE_FATK, (uint)totalSpAtk); // 0x74 谱攻总
            save.WriteU32(b + SaveOffsets.CHAR_BASE_PDEF, (uint)totalDef); // 0x78 物防总
            save.WriteU32(b + SaveOffsets.CHAR_BASE_FDEF, (uint)totalSpDef); // 0x7C 谱防总
            save.WriteU32(b + SaveOffsets.CHAR_BASE_AGI, (uint)totalAgi);  // 0x80 敏捷总
            save.WriteU32(b + SaveOffsets.CHAR_LUCK_TOTAL, (uint)totalLuck); // 0x84 幸运总

            // ---- 当前 HP/TP 不得超过新上限 ----
            if (save.ReadU32(b + SaveOffsets.CHAR_HP) > (uint)totalHp)
                save.WriteU32(b + SaveOffsets.CHAR_HP, (uint)totalHp);
            if (save.ReadU32(b + SaveOffsets.CHAR_TP) > (uint)totalTp)
                save.WriteU32(b + SaveOffsets.CHAR_TP, (uint)totalTp);
        }

        /// <summary>六项能力在界面/雷达中的序号（与雷达 0..4 轴一致；5=幸运，雷达第 6 轴是"成长"另算）。</summary>
        public const int StatAtk = 0;
        public const int StatDef = 1;
        public const int StatSpAtk = 2;
        public const int StatSpDef = 3;
        public const int StatAgi = 4;
        public const int StatLuck = 5;

        /// <summary>汇总当前 4 件装备提供的各项合计与百分比（与 RecomputeCharStats 同一套规则）。</summary>
        private static void ComputeEquipment(SaveData save, int charIndex, out int[] slots,
            out long[] sums, out int[] pcts)
        {
            // sums: [0]HP [1]TP [2]物攻 [3]谱攻 [4]物防 [5]谱防 [6]敏捷 [7]幸运
            // pcts: [0]HP% [1]TP% [2]谱攻% [3]谱防%
            slots = new int[4];
            sums = new long[8];
            pcts = new int[4];
            if (save == null || charIndex < 1 || charIndex > 7) return;
            for (int s = 0; s < 4; s++)
            {
                int id = GetSlotId(save, charIndex, s);
                slots[s] = id;
                if (id <= 0) continue;
                sums[0] += PctAdd(save, id, 0x10000u); pcts[0] += PctAdd(save, id, 0x40000u);
                sums[1] += PctAdd(save, id, 0x20000u); pcts[1] += PctAdd(save, id, 0x80000u);
                sums[2] += FlatAtk(id);
                sums[3] += FlatSpAtk(id); pcts[2] += PctAdd(save, id, 0x400u);
                sums[4] += FlatDef(id);
                sums[5] += FlatSpDef(id); pcts[3] += PctAdd(save, id, 0x800u);
                sums[6] += FlatAgi(id);
                sums[7] += FlatLuck(id);
            }
        }

        /// <summary>读取六项能力合计值（物攻/物防/谱攻/谱防/敏捷/幸运＝存档总值字段）。</summary>
        public static long GetStatTotal(SaveData save, int charIndex, int stat)
        {
            if (save == null || charIndex < 1 || charIndex > 7) return 0;
            int b = save.GetCharBaseOffset(charIndex);
            if (b == 0) return 0;
            switch (stat)
            {
                case StatAtk: return save.ReadU32(b + SaveOffsets.CHAR_BASE_PATK);   // 0x70
                case StatDef: return save.ReadU32(b + SaveOffsets.CHAR_BASE_PDEF);   // 0x78
                case StatSpAtk: return save.ReadU32(b + SaveOffsets.CHAR_BASE_FATK); // 0x74
                case StatSpDef: return save.ReadU32(b + SaveOffsets.CHAR_BASE_FDEF); // 0x7C
                case StatAgi: return save.ReadU32(b + SaveOffsets.CHAR_BASE_AGI);    // 0x80
                case StatLuck: return save.ReadU32(b + SaveOffsets.CHAR_LUCK_TOTAL); // 0x84
                default: return 0;
            }
        }

        // 与游戏公式同口径：谱攻/谱防含装备百分比；敏捷/物攻/物防不含；幸运上限 120。
        private static long EvalStatTotal(int stat, long baseStat, long equipSum, long bonus, int pct)
        {
            if (stat == StatLuck) return Clamp(baseStat + equipSum, 0, 120);
            long gross = baseStat + equipSum + bonus;
            if (stat == StatSpAtk || stat == StatSpDef)
                return Clamp(gross + (long)(float)(gross * (pct * 0.01f)), 0, 9999);
            return Clamp(gross, 0, 9999);
        }

        private static long SolveBaseValue(long target, long hi, Func<long, long> eval, out long actual)
        {
            long lo = 0, r = hi;
            while (lo < r)
            {
                long mid = (lo + r) / 2;
                if (eval(mid) >= target) r = mid; else lo = mid + 1;
            }
            long best = lo, bestErr = long.MaxValue;
            for (long s = Math.Max(0, lo - 3); s <= Math.Min(hi, lo + 3); s++)
            {
                long err = Math.Abs(eval(s) - target);
                if (err < bestErr) { bestErr = err; best = s; }
            }
            actual = eval(best);
            return best;
        }

        /// <summary>
        /// 以"界面显示的合计值"为目标反解基础值并写回（游戏公式：总值 = 基础/10 + 装备合计 + 响律符成长加成，谱攻/谱防再乘装备百分比）。
        /// 例如把物攻合计设为 2000 时，会把基础值调到 (2000 - 装备合计 - 成长加成) 并同步重算所有派生字段，
        /// 而不是直接改总值字段（那样下次换装/升级就会被游戏重算覆盖）。
        /// </summary>
        public static void SetStatTotalTarget(SaveData save, int charIndex, int stat, long target)
        {
            if (save == null || charIndex < 1 || charIndex > 7 || stat < 0 || stat > StatLuck) return;
            int b = save.GetCharBaseOffset(charIndex);
            if (b == 0) return;
            if (stat == StatLuck)
            {
                long[] sums0; int[] pcts0; int[] slots0;
                ComputeEquipment(save, charIndex, out slots0, out sums0, out pcts0);
                long baseLuck = Clamp(Clamp(target, 0, 120) - sums0[7], 0, 120);
                save.WriteU32(b + SaveOffsets.CHAR_LUCK, (uint)baseLuck);
                RecomputeCharStats(save, charIndex);
                return;
            }

            int[] slots; long[] sums; int[] pcts;
            ComputeEquipment(save, charIndex, out slots, out sums, out pcts);
            int sumIdx;
            int baseField;
            int bonusField;
            int pct = 0;
            switch (stat)
            {
                case StatAtk: sumIdx = 2; baseField = SaveOffsets.CHAR_PATK; bonusField = SaveOffsets.CHAR_STAT_BONUS_PATK; break;
                case StatDef: sumIdx = 4; baseField = SaveOffsets.CHAR_FATK; bonusField = SaveOffsets.CHAR_STAT_BONUS_PDEF; break;
                case StatSpAtk: sumIdx = 3; baseField = SaveOffsets.CHAR_PDEF; bonusField = SaveOffsets.CHAR_STAT_BONUS_FATK; pct = pcts[2]; break;
                case StatSpDef: sumIdx = 5; baseField = SaveOffsets.CHAR_FDEF; bonusField = SaveOffsets.CHAR_STAT_BONUS_FDEF; pct = pcts[3]; break;
                default: sumIdx = 6; baseField = SaveOffsets.CHAR_AGI; bonusField = SaveOffsets.CHAR_STAT_BONUS_AGI; break; // AGI
            }
            long eq = sums[sumIdx];
            long bonus = save.ReadU16(b + bonusField);
            long tgt = Clamp(target, 0, 9999);
            long actual;
            long baseStat = SolveBaseValue(tgt, 99999, s => EvalStatTotal(stat, s, eq, bonus, pct), out actual);
            save.WriteU32(b + baseField, (uint)(baseStat * 10));
            RecomputeCharStats(save, charIndex);
        }

        /// <summary>以"最大 HP（合计）"为目标反解基础 HP 并重算（公式：(基础 + 装备HP合计) × (1+HP%)，0..9999）。</summary>
        public static void SetMaxHpTarget(SaveData save, int charIndex, long target)
        {
            if (save == null || charIndex < 1 || charIndex > 7) return;
            int b = save.GetCharBaseOffset(charIndex);
            if (b == 0) return;
            int[] slots; long[] sums; int[] pcts;
            ComputeEquipment(save, charIndex, out slots, out sums, out pcts);
            long sumHp = sums[0]; int pctHp = pcts[0];
            long tgt = Clamp(target, 1, 9999);
            long actual;
            long baseHp = SolveBaseValue(tgt, 30000, s =>
            {
                long gross = s + sumHp;
                return Clamp(gross + (long)(float)(gross * (pctHp * 0.01f)), 0, 9999);
            }, out actual);
            save.WriteU32(b + SaveOffsets.CHAR_MAXHP, (uint)baseHp);
            RecomputeCharStats(save, charIndex);
        }

        /// <summary>以"最大 TP（合计）"为目标反解基础 TP 并重算（上限 999）。</summary>
        public static void SetMaxTpTarget(SaveData save, int charIndex, long target)
        {
            if (save == null || charIndex < 1 || charIndex > 7) return;
            int b = save.GetCharBaseOffset(charIndex);
            if (b == 0) return;
            int[] slots; long[] sums; int[] pcts;
            ComputeEquipment(save, charIndex, out slots, out sums, out pcts);
            long sumTp = sums[1]; int pctTp = pcts[1];
            long tgt = Clamp(target, 1, 999);
            long actual;
            long baseTp = SolveBaseValue(tgt, 5000, s =>
            {
                long gross = s + sumTp;
                return Clamp(gross + (long)(float)(gross * (pctTp * 0.01f)), 0, 999);
            }, out actual);
            save.WriteU32(b + SaveOffsets.CHAR_MAXTP, (uint)baseTp);
            RecomputeCharStats(save, charIndex);
        }

        /// <summary>
        /// 更换装备（统一入口）：校验 → 背包增减（舊 +1 / 新 −1，按上限钳制；響律符不扣包只查背包≥1与跨角色唯一）
        /// → 写槽位 → 重算属性。requireOwned=true 时新装备必须背包已有（严格模式）。
        /// </summary>
        public static EquipChangeStatus ChangeEquipment(SaveData save, int charIndex, int slot, int newId, bool requireOwned)
        {
            if (save == null || charIndex < 1 || charIndex > 7) return EquipChangeStatus.InvalidChar;
            if (slot < 0 || slot > 4) return EquipChangeStatus.InvalidSlot;
            if (!IsValidForSlot(charIndex, slot, newId)) return EquipChangeStatus.InvalidItem;

            int oldId = GetSlotId(save, charIndex, slot);
            if (oldId == newId) return EquipChangeStatus.Ok;
            if (oldId < 0 || oldId >= SaveOffsets.BODY_ITEM_COUNT) oldId = 0;   // 坏档/外部工具写入的越界旧装备视为空槽

            int baseOff = save.GetCharBaseOffset(charIndex);
            if (baseOff == 0) return EquipChangeStatus.InvalidChar;
            int cap = save.GetItemBagCap();

            if (slot == SlotCore)
            {
                if (newId != 0)
                {
                    for (int c = 1; c <= 7; c++)
                    {
                        if (c != charIndex && GetSlotId(save, c, SlotCore) == newId)
                            return EquipChangeStatus.CoreInUse;
                    }
                    // 響律符候选要求背包 qty≥1；装备本身不消耗（游戏 sub_36902C 不调 sub_30AECC）
                    if (save.ReadItemQty(newId) == 0)
                        save.WriteU8(SaveOffsets.BODY_ITEM_ARRAY + newId, (byte)ItemEquipMeta.ClampBagQty(newId, 1, cap));
                }
                save.WriteU32(baseOff + SaveOffsets.CHAR_KYOURITSUFU, (uint)newId);
            }
            else
            {
                if (newId != 0)
                {
                    int newQty = save.ReadItemQty(newId);
                    if (newQty <= 0 && requireOwned) return EquipChangeStatus.NotInBag;
                }
                // 旧装备回到背包（+1，钳制上限）
                if (oldId != 0)
                {
                    int q = ItemEquipMeta.ClampBagQty(oldId, save.ReadItemQty(oldId) + 1, cap);
                    save.WriteU8(SaveOffsets.BODY_ITEM_ARRAY + oldId, (byte)q);
                }
                // 新装备从背包取出（−1；背包为 0 的宽松模式写入时保持 0，等于凭空生成一件）
                if (newId != 0)
                {
                    int q = save.ReadItemQty(newId);
                    if (q > 0) save.WriteU8(SaveOffsets.BODY_ITEM_ARRAY + newId, (byte)(q - 1));
                }
                save.WriteU16(baseOff + SaveOffsets.CHAR_EQUIP_ARRAY + slot * SaveOffsets.CHAR_EQUIP_SLOT_SIZE, (ushort)newId);
            }

            RecomputeCharStats(save, charIndex);
            return EquipChangeStatus.Ok;
        }
    }
}
