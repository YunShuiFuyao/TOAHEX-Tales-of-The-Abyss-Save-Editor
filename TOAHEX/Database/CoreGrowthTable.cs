using System;

namespace TOAHEX
{
    /// <summary>
    /// 響律符(C·コア)成长加成表，来自游戏 _cc_.dat（解包后记录表偏移 0x10 起，30 条 × 6 字节）。
    /// 每条 6 字节顺序与游戏响律符界面雷达六轴一致：[0]物攻 [1]物防 [2]谱攻 [3]谱防 [4]敏捷 [5]成长。
    /// 游戏等级提升 sub_3C4004 用道具记录 +0x1A(s26) 作为索引：把本表 6 字节分别累加进角色
    /// +0x94..+0x9E 的 u16 加成字段（sub_27C9FC；顺序为 物攻=row0, 谱攻=row2, 物防=row1, 谱防=row3, 成長=row5, 敏捷=row4）。
    /// 响律符界面雷达 sub_3D0F98 直接把本表换成 (value+1)*0.2 的半径并显示 "名称\n+value"。
    /// </summary>
    public static class CoreGrowthTable
    {
        public const int CoreIdMin = 92;
        public const int CoreIdMax = 121;
        public const int RowCount = 30;
        public const int AxisCount = 6;

        public const int AxisAtk = 0;   // 物攻
        public const int AxisDef = 1;   // 物防
        public const int AxisSpAtk = 2; // 谱攻
        public const int AxisSpDef = 3; // 谱防
        public const int AxisAgi = 4;   // 敏捷
        public const int AxisGrowth = 5;// 成长

        // 顺序与雷达六轴一致：物攻, 物防, 谱攻, 谱防, 敏捷, 成长
        private static readonly byte[,] Table = new byte[RowCount, AxisCount]
        {
            { 2, 1, 0, 0, 0, 0 }, { 0, 1, 1, 1, 0, 0 }, { 1, 0, 0, 0, 2, 0 }, { 0, 1, 2, 0, 0, 0 },
            { 0, 2, 0, 1, 0, 0 }, { 0, 0, 0, 2, 0, 1 }, { 2, 0, 0, 0, 0, 1 }, { 0, 0, 2, 1, 0, 0 },
            { 3, 0, 1, 0, 0, 0 }, { 0, 0, 2, 1, 1, 0 }, { 0, 2, 0, 2, 0, 0 }, { 0, 0, 0, 0, 2, 2 },
            { 1, 0, 1, 0, 1, 1 }, { 2, 0, 0, 0, 3, 0 }, { 3, 2, 0, 0, 0, 0 }, { 0, 1, 3, 1, 0, 0 },
            { 0, 3, 0, 1, 1, 0 }, { 2, 0, 0, 0, 1, 2 }, { 1, 1, 1, 1, 1, 1 }, { 0, 1, 0, 3, 0, 2 },
            { 4, 1, 0, 1, 0, 0 }, { 0, 0, 4, 2, 0, 0 }, { 2, 0, 2, 0, 2, 1 }, { 2, 3, 1, 1, 0, 0 },
            { 0, 1, 0, 1, 3, 2 }, { 0, 0, 0, 0, 4, 4 }, { 2, 2, 2, 2, 1, 1 }, { 3, 1, 2, 4, 1, 2 },
            { 3, 3, 3, 3, 2, 2 }, { 4, 4, 4, 4, 4, 4 },
        };

        /// <summary>核心道具的成长表行号（道具记录 +0x1A = ItemEquipMeta.StatA），非法则 -1。</summary>
        public static int GetRowIndex(int coreId)
        {
            if (coreId < CoreIdMin || coreId > CoreIdMax) return -1;
            int idx = ItemEquipMeta.Get(coreId).StatA;
            return (idx >= 0 && idx < RowCount) ? idx : -1;
        }

        /// <summary>按雷达轴顺序返回 [物攻,物防,谱攻,谱防,敏捷,成长] 的每级成长值；无核心返回全 0。</summary>
        public static int[] GetVector(int coreId)
        {
            var v = new int[AxisCount];
            int row = GetRowIndex(coreId);
            if (row < 0) return v;
            for (int i = 0; i < AxisCount; i++) v[i] = Table[row, i];
            return v;
        }

        public static int GetValue(int coreId, int axis)
        {
            if (axis < 0 || axis >= AxisCount) return 0;
            int row = GetRowIndex(coreId);
            return row < 0 ? 0 : Table[row, axis];
        }
    }
}
