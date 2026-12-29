namespace MasterRelay
{
    // 参加順は端末の接続順とは独立。キーボードで埋めた席も役割交代の対象にする。
    public sealed class M_RelaySeats
    {
        public sealed class Seat
        {
            public int Id { get; private set; } = -1;
            public int Cross { get; private set; } = -1;
            public int Circle { get; private set; } = -1;
            public int Triangle { get; private set; } = -1;
            public int Square { get; private set; } = -1;
            internal readonly M_PadLayout Pad = new M_PadLayout();
            // 成功した入力だけを数える。重複ボタンや押しっぱなしは進まない。
            public int Progress => Vacant ? 0 : Keyboard ? 10 :
                Square>=0 ? 4+Pad.Learned : Triangle>=0 ? 3 : Circle>=0 ? 2 : 1;
            public bool Vacant => Id < 0;
            public bool Keyboard => Id == 0;
            public bool Ready => Keyboard || (Square >= 0 && Pad.Ready);
            internal bool IsFace(int b) => b == Cross || b == Circle || b == Triangle || b == Square;
            internal void Clear()
            {
                Id = Cross = Circle = Triangle = Square = -1;
                Pad.Reset();
            }
            internal void UseKeyboard() { Clear(); Id = 0; }
            internal void Bind(int id, int key) { Id = id; Cross = key; }
            internal void MapButton(int b)
            {
                if (b < 0 || IsFace(b)) return;
                if (Circle < 0) Circle = b;
                else if (Triangle < 0) Triangle = b;
                else if (Square < 0) Square = b;
            }
        }

        private readonly Seat[] slots = { new Seat(), new Seat() };
        public Seat this[int index] => slots[index];
        public int Next => slots[0].Vacant ? 0 : slots[1].Vacant ? 1 : -1;
        public bool Ready => slots[0].Ready && slots[1].Ready;
        public bool Simultaneous { get; private set; }
        private int proposed, button;
        public void Reset() { slots[0].Clear(); slots[1].Clear(); Begin(); }
        public void Drop(int slot) { slots[slot].Clear(); }
        public void FillKeyboard()
        {
            foreach (Seat s in slots) if (s.Vacant) s.UseKeyboard();
        }

        public void Begin() { proposed = -1; Simultaneous = false; }
        public void Press(int deviceId, int key)
        {
            if (deviceId <= 0 || key < 0) return;
            foreach (Seat s in slots)
            {
                if (deviceId != s.Id) continue;
                s.MapButton(key);
                return;
            }
            if (Next < 0) return;
            if (proposed >= 0 && proposed != deviceId) { Simultaneous = true; return; }
            proposed = deviceId;
            button = key;
        }
        public void Finish()
        {
            if (!Simultaneous && proposed > 0 && Next >= 0)
                slots[Next].Bind(proposed, button);
            proposed = -1;
        }

        // 画面はプレイヤーに固定する。役割交代と出力先の交換は独立。
        public static int Output(int runnerSlot, bool support, bool swapOutputs)
        {
            return runnerSlot ^ (support ? 1 : 0) ^ (swapOutputs ? 1 : 0);
        }
    }
}
