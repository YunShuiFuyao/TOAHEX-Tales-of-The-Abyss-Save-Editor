using System;
using System.Collections.Generic;

namespace TOAHEX
{
    /// <summary>
    /// 装备候选索引：按游戏权威规则过滤——道具记录 +0x14 的 7-bit 角色掩码（bit0=卢克..bit6=阿修）
    /// 与 +0x19 的槽位类型（0=武器 type5 / 1=防具 type6 / 2=饰品A type7 / 3=饰品B type8..12 / 4=響律符 92..121）。
    /// 旧的"按中文子类名过滤"会放行不可装装备、漏掉贵重品武器，且阿修防具表写错，已废弃。
    /// </summary>
    public static class EquipIndexDatabase
    {
        public static List<int> GetEquipItemIdsForSlot(int charIndex, int slotIndex)
        {
            return EquipService.GetCandidateIds(charIndex, slotIndex);
        }

        public static List<ItemData> GetEquipItemsForSlot(int charIndex, int slotIndex)
        {
            var result = new List<ItemData>();
            foreach (int id in EquipService.GetCandidateIds(charIndex, slotIndex))
            {
                var item = ItemDatabase.GetById(id);
                if (item != null && !string.IsNullOrEmpty(item.Name)) result.Add(item);
            }
            return result;
        }

        /// <summary>候选 ID 是否属于该角色该槽位（含 0=空）。</summary>
        public static bool IsValidForSlot(int charIndex, int slotIndex, int itemId)
        {
            return EquipService.IsValidForSlot(charIndex, slotIndex, itemId);
        }

        public static string GetItemNameByItemId(int itemId)
        {
            var item = ItemDatabase.GetById(itemId);
            return item != null ? item.Name : "";
        }
    }
}
