namespace MasterRelay
{
    // 参加順は端末の接続順とは独立。キーボードで埋めた席も役割交代の対象にする。
    public sealed class M_RelaySeats
    {
        public sealed class Seat
        {
            public int Id { get; private set; } = -1;
            public int Join { get; private set; } = -1;
            public int Action { get; private set; } = -1;
            public int Heckle { get; private set; } = -1;
            public int Target { get; private set; } = -1;
            public bool Vacant => Id < 0;
            public bool Keyboard => Id == 0;
            public bool Ready => Keyboard || Target >= 0;

            internal void Clear() { Id = Join = Action = Heckle = Target = -1; }
            internal void UseKeyboard() { Clear(); Id = 0; }
            internal void Bind(int id, int key, bool standard)
            {
                Id = id;
                Join = key;
                if (standard) { Action = 1; Heckle = 3; Target = 2; }
            }
            internal void MapButton(int button)
            {
                if (button < 0 || button == Join || button == Action || button == Heckle) return;
                if (Action < 0) Action = button;
                else if (Heckle < 0) Heckle = button;
                else if (Target < 0) Target = button;
            }
        }

        private readonly Seat[] slots = { new Seat(), new Seat() };
        public Seat this[int index] => slots[index];
        public int Next => slots[0].Vacant ? 0 : slots[1].Vacant ? 1 : -1;
        public bool Ready => slots[0].Ready && slots[1].Ready;
        public bool Simultaneous { get; private set; }
        private int proposed, button;
        private bool standardLayout;
        public void Reset() { slots[0].Clear(); slots[1].Clear(); Begin(); }
        public void Drop(int slot) { slots[slot].Clear(); }
        public void FillKeyboard()
        {
            foreach (Seat s in slots) if (s.Vacant) s.UseKeyboard();
        }

        public void Begin() { proposed = -1; Simultaneous = false; }
        public void Press(int deviceId, int key, bool standard)
        {
            if (deviceId <= 0 || key < 0) return;
            foreach (Seat s in slots)
            {
                if (deviceId != s.Id) continue;
                s.MapButton(key);
                return;
            }
            if (Next < 0 || (standard && key != 0)) return;
            if (proposed >= 0 && proposed != deviceId) { Simultaneous = true; return; }
            proposed = deviceId;
            button = key;
            standardLayout = standard;
        }
        public void Finish()
        {
            if (!Simultaneous && proposed > 0 && Next >= 0)
                slots[Next].Bind(proposed, button, standardLayout);
            proposed = -1;
        }

        // 画面はプレイヤーに固定する。役割交代と出力先の交換は独立。
        public static int Output(int runnerSlot, bool support, bool swapOutputs)
        {
            return runnerSlot ^ (support ? 1 : 0) ^ (swapOutputs ? 1 : 0);
        }
    }
}
