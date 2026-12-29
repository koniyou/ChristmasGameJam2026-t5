using UnityEngine;
using Key = UnityEngine.KeyCode;


namespace MasterRelay
{
    public sealed class M_RelayInput
    {
        public const int MaxPorts = 4;
        public static string Axis(int port, bool y) => "MasterRelay_P" + port + (y ? "_Y" : "_X");
        public struct Frame
        {
            public Vector2 stick;
            public bool center, baton, breath, anyHeld;
            public KeyCode pressed;
            public bool cheerPressed;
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
        private static KeyCode Button(int port, int b)
        {
            int stride = (int)KeyCode.Joystick2Button0 - (int)KeyCode.Joystick1Button0;
            return (KeyCode)((int)KeyCode.Joystick1Button0 + (port - 1) * stride + b);
        }

        private readonly string[] axisX = new string[MaxPorts + 1], axisY = new string[MaxPorts + 1];
        private string[] names = new string[0];
        private float refresh = -1;

        public M_RelayInput()
        {
            for (int i = 1; i <= MaxPorts; ++i)
            {
                axisX[i] = Axis(i, false);
                axisY[i] = Axis(i, true);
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
                        Seats.Press(p, b, false);
                        break;
                    }
                }

            Seats.Finish();
            if (ReadyPressed) Seats.FillKeyboard();
        }

        private void Lose(int index) { DeviceLost = true; Seats.Drop(index); }

        public Frame Read(int slot, bool support=false)
        {
            var s = Seats[slot];
            if (!s.Ready) return default;
            bool one = slot == 0;
            Key baton = s.Keyboard ? (one ? Key.F : Key.Return) : Button(s.Id, s.Action);
            Vector2 movement = s.Keyboard ? new Vector2(
                Sign(one ? Key.D : Key.RightArrow, one ? Key.A : Key.LeftArrow),
                Sign(one ? Key.W : Key.UpArrow, one ? Key.S : Key.DownArrow)) :
                new Vector2(Input.GetAxisRaw(axisX[s.Id]), -Input.GetAxisRaw(axisY[s.Id]));
            var f = new Frame { stick=movement, baton=Down(baton) || (!one && s.Keyboard && Down(Key.KeypadEnter)) };
            if (!support) return f;
            Key heckle = s.Keyboard ? (one ? Key.E : Key.Space) : Button(s.Id, s.Heckle);
            Key cheer = s.Keyboard ? (one ? Key.Q : Key.R) : Button(s.Id, s.Join);
            Key center = s.Keyboard ? (one ? Key.C : Key.Slash) : Button(s.Id, s.Target);
            // どちらも毎フレーム読む。同時押しは野次を優先し、深呼吸は従来通り。
            f.pressed = Down(heckle) ? heckle : Down(cheer) ? cheer :
                Down(Key.Mouse0) ? Key.Mouse0 : Key.None;
            f.cheerPressed = f.pressed == cheer;
            f.breath = Down(heckle) || Down(Key.Mouse0);
            f.anyHeld = Held(heckle) || Held(cheer) || Held(Key.Mouse0);
            f.center=Down(center) || Input.GetMouseButtonDown(1);
            f.stick += new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y"));
            return f;
        }
        private static float Sign(Key pos, Key neg) => (Held(pos) ? 1 : 0) - (Held(neg) ? 1 : 0);
    }
}
