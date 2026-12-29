using UnityEngine;
using Key = UnityEngine.KeyCode;


namespace MasterRelay
{
    public sealed class M_RelayInput
    {
        public const int MaxPorts = 4;
        public const int AxisCount = 10;
        public static string Axis(int port, int axis) => "MasterRelay_P" + port +
            (axis == 0 ? "_X" : axis == 1 ? "_Y" : "_Axis" + (axis + 1));
        public struct Frame
        {
            public Vector2 stick;
            public float pace;
            public bool center, baton, breath, anyHeld;
            public KeyCode pressed;
            public bool pad, selectHeckle, selectCheer, triggerDown, triggerHeld;
        }

        public readonly M_RelaySeats Seats = new M_RelaySeats();
        public int Devices { get; private set; }
        public bool DeviceLost { get; private set; }
        public bool ReadyPressed => Down(Key.Return) || Down(Key.KeypadEnter);

        public bool ResetPressed => Down(Key.Backspace);
        public bool FlipPressed => Down(Key.Tab);
        public bool SplitPressed => Down(Key.F2);
        public bool QuitPressed => Down(Key.Escape);
        public bool MicPressed => Down(Key.M);

        private static bool Down(Key k) => Input.GetKeyDown(k);
        private static bool Held(Key k) => Input.GetKey(k);
        public static bool Released(Key key) => Input.GetKeyUp(key) || !Held(key);
        internal static KeyCode Button(int port, int b)
        {
            int stride = (int)KeyCode.Joystick2Button0 - (int)KeyCode.Joystick1Button0;
            return (KeyCode)((int)KeyCode.Joystick1Button0 + (port - 1) * stride + b);
        }

        private readonly string[][] axes = new string[MaxPorts+1][];
        private string[] names = new string[0];
        private float refresh = -1;

        public M_RelayInput()
        {
            for (int i = 1; i <= MaxPorts; ++i)
            {
                axes[i] = new string[AxisCount];
                for (int a = 0; a < AxisCount; a++) axes[i][a] = Axis(i, a);
            }
        }
        private static string Name(string[] list, int port) =>
            port > 0 && port <= list.Length ? list[port - 1] : null;


        public void Poll()
        {
            Seats.Begin();
            DeviceLost = false;
            if (Time.unscaledTime >= refresh)
            {
                refresh = Time.unscaledTime + .20f;
                string[] list = Input.GetJoystickNames();
                Devices = 0;
                for (int p = 1; p <= MaxPorts; ++p)
                    if (!string.IsNullOrEmpty(Name(list, p))) Devices++;
                for (int i = 0; i < 2; ++i)
                {
                    int id = Seats[i].Id;
                    if (id > 0 && (string.IsNullOrEmpty(Name(list, id)) || Name(names, id) != Name(list, id)))
                        Lose(i);
                }
                names = list;
            }
            // 旧 Input Manager では同じ機種でもボタン番号の並びが異なることがある。
            // 参加時の × → ○ → △ → □ の押下から各ポートの実際の番号を記録する。
            if (!Seats.Ready)
                for (int p = 1; p <= MaxPorts; ++p)
                {
                    if (string.IsNullOrEmpty(Name(names, p))) continue;
                    for (int b = 0; b < 20; ++b)
                    {
                        if (!Input.GetKeyDown(Button(p, b))) continue;
                        Seats.Press(p, b);
                        break;
                    }
                }

            Seats.Finish();
            if (ReadyPressed) Seats.FillKeyboard();
            for (int i = 0; i < 2; i++)
            {
                var seat = Seats[i];
                if (seat.Square >= 0)
                    seat.Pad.Poll(seat, Name(names, seat.Id), axes[seat.Id]);
            }
        }

        public void ResetSeats(bool forget)
        {
            if (forget)
            {
                for (int i=0; i<2; i++) Seats[i].Pad.Reset(true);
                PlayerPrefs.Save();
            }
            Seats.Reset();
        }

        private void Lose(int index) { DeviceLost = true; Seats.Drop(index); }

        public Frame Read(int slot, bool support=false)
        {
            var s = Seats[slot];
            if (!s.Ready) return default;
            bool one = slot == 0;
            Key baton = s.Keyboard ? (one ? Key.F : Key.Return) : Button(s.Id, s.Cross);
            Vector2 movement = s.Keyboard ? new Vector2(
                Sign(one ? Key.D : Key.RightArrow, one ? Key.A : Key.LeftArrow),
                Sign(one ? Key.W : Key.UpArrow, one ? Key.S : Key.DownArrow)) :
                new Vector2(Input.GetAxisRaw(axes[s.Id][0]), -Input.GetAxisRaw(axes[s.Id][1]));
            var f = new Frame { stick=movement, baton=Down(baton) || (!one && s.Keyboard && Down(Key.KeypadEnter)) };
            if (!support) return f;
            Key heckle = s.Keyboard ? (one ? Key.E : Key.Space) : Button(s.Id, s.Square);
            Key cheer = s.Keyboard ? (one ? Key.Q : Key.R) : Button(s.Id, s.Circle);
            Key center = s.Keyboard ? (one ? Key.C : Key.Slash) : Button(s.Id, s.Triangle);
            f.pad = !s.Keyboard;
            f.selectHeckle = Down(heckle);
            f.selectCheer = Down(cheer) && !f.selectHeckle;
            // パッドは種類の選択と発声を分離。キーボードは従来の押したキーで発声。
            if (f.pad)
            {
                f.triggerDown = s.Pad.MicDown;
                f.triggerHeld = s.Pad.MicHeld;
                if (s.Pad.Dpad.sqrMagnitude > 0) f.stick = s.Pad.Dpad;
            }
            f.pace = f.stick.y;
            f.pressed = !f.pad && f.selectHeckle ? heckle : !f.pad && f.selectCheer ? cheer :
                Down(Key.Mouse0) ? Key.Mouse0 : Key.None;
            f.breath = Down(f.pad ? center : heckle) || Down(Key.Mouse0);
            f.anyHeld = Held(heckle) || Held(cheer) || Held(Key.Mouse0) || f.triggerHeld || (f.pad && Held(center));
            f.center=Down(center) || Input.GetMouseButtonDown(1);
            f.stick += new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y"));
            return f;
        }
        private static float Sign(Key pos, Key neg) => (Held(pos) ? 1 : 0) - (Held(neg) ? 1 : 0);
    }
}
