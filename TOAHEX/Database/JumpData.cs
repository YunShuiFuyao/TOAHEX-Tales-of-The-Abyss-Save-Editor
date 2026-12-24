using System.Collections.Generic;

namespace TOAHEX
{
    /// <summary>
    /// 跳跃/支线分支的附加副作用（由 XX0_EVENT.SB7 调试分支 Inst 指令提取，
    /// 与调试菜单实际执行的状态变更一一对应）：
    /// ADD_ITEM / ADD_GALD / 全局脚本变量写入 / 队伍增删(CALL 349=补满) /
    /// 称号增删设 / 料理 / 日记 / 仅展示的其他命令。
    /// </summary>
    public class JumpEffects
    {
        public List<JumpItem> items = new List<JumpItem>();
        public int gald;
        public List<JumpVar> vars = new List<JumpVar>();
        public List<int> party_add = new List<int>();
        public List<int> party_remove = new List<int>();
        public bool fill_party;
        public List<JumpTitleOp> titles = new List<JumpTitleOp>();
        public List<JumpCookOp> cook = new List<JumpCookOp>();
        public List<JumpDiaryOp> diary = new List<JumpDiaryOp>();
        public List<string> extra_ops = new List<string>();

        public bool IsEmpty
        {
            get
            {
                return items.Count == 0 && gald == 0 && vars.Count == 0
                    && party_add.Count == 0 && party_remove.Count == 0 && !fill_party
                    && titles.Count == 0 && cook.Count == 0 && diary.Count == 0;
            }
        }

        public bool HasAny
        {
            get { return !IsEmpty || extra_ops.Count > 0; }
        }
    }

    public class JumpItem
    {
        public int id;
        public int qty;
    }

    public class JumpVar
    {
        public int index;
        public uint value;
    }

    public class JumpTitleOp
    {
        public string op;      // add / set / remove
        public int charId;
        public int titleIdx;
    }

    public class JumpCookOp
    {
        public string op;      // set / clr (a=bit) ; mastery (a=charId, b=recipe, c=level 0..3)
        public int a;
        public int b;
        public int c;
    }

    public class JumpDiaryOp
    {
        public int index;
        public int value;
    }
}
