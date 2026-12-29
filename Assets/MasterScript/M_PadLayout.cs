using System;
using UnityEngine;

namespace MasterRelay
{
    // 追加の入力はパッド・接続方法によってボタンまたは軸として届く。
    // 参加時に一つずつ押して離した信号を記録し、別ポートでも同じ配列を利用する。
    internal sealed class M_PadLayout
    {
        private static readonly string[] Prompts = { "L2", "R2", "十字キー ←", "十字キー →", "十字キー ↑", "十字キー ↓" };
        private const int AxisCode = 100;
        private readonly int[] bindings = new int[6];
        private readonly bool[] held = new bool[6];
        private readonly float[] rest = new float[M_RelayInput.AxisCount];
        private readonly float[] sample = new float[M_RelayInput.AxisCount];
        private int count, candidate, pairedAxis;
        private string pref;
        private bool neutral;
        internal int Learned => count;
        internal bool Ready => count == bindings.Length;
        internal string Prompt => Ready ? "" : Prompts[count] +
            (candidate != 0 ? " を離してください" : count < 2 ? " を奥まで押してください" : " を押してください");
        internal bool MicHeld => held[0] || held[1];
        internal bool MicDown { get; private set; }
        internal Vector2 Dpad => new Vector2((held[3]?1:0)-(held[2]?1:0), (held[4]?1:0)-(held[5]?1:0));

        internal void Reset(bool forget = false)
        {
            if (forget && pref != null) PlayerPrefs.DeleteKey(pref);
            pref = null;
            count = candidate = pairedAxis = 0;
            neutral = MicDown = false;
            Array.Clear(held,0,held.Length);
        }

        internal void Poll(M_RelaySeats.Seat seat, string name, string[] axes)
        {
            MicDown = false;
            if (pref == null)
            {
                pref = $"MasterRelay.PS.v6.{Application.platform}.{name}.{seat.Cross}.{seat.Circle}.{seat.Triangle}.{seat.Square}";
                string[] saved = PlayerPrefs.GetString(pref, "").Split(',');
                if (saved.Length == bindings.Length)
                {
                    for (int i = 0; i < saved.Length; i++)
                    {
                        if (!int.TryParse(saved[i],out int code) || !Valid(code, seat) || Used(code))
                        { count = 0; break; }
                        bindings[count++] = code;
                    }
                }
            }
            // 正負のある軸と 0〜1 の軸を両方扱う。L スティックの 0,1 は収集しない。
            for (int axis=2; axis<sample.Length; axis++)
                sample[axis] = Input.GetAxisRaw(axes[axis]);
            if (!neutral)
            {
                Array.Copy(sample, rest, sample.Length);
                neutral = true;
                if (!Ready) return;
            }
            if (!Ready)
            {
                Learn(seat);
                return;
            }
            bool wasHeld = MicHeld;
            for (int i=0; i<held.Length; i++)
                held[i] = Value(bindings[i],seat.Id) >= (held[i] ? .23f : .53f);
            // L2 と R2 は一つのマイク。同時押しでは最後の一方を離した瞬間に発射。
            MicDown = MicHeld && !wasHeld;
        }

        private bool Used(int code) => Array.IndexOf(bindings, code, 0, count) >= 0;

        private static bool Valid(int code, M_RelaySeats.Seat seat)
        {
            if (code >= 1 && code <= 20) return !seat.IsFace(code - 1);
            if (code < -AxisCode - M_RelayInput.AxisCount || code > AxisCode + M_RelayInput.AxisCount) return false;
            int index = Math.Abs(code) - AxisCode;
            return index >= 2 && index < M_RelayInput.AxisCount;
        }

        // 1..20 はボタン番号+1。軸は符号で向きを区別する。
        private float Value(int code, int port)
        {
            if (code > 0 && code <= 20)
                return Input.GetKey(M_RelayInput.Button(port, code-1)) ? 1f : 0f;
            int axis = Math.Abs(code)-AxisCode;
            return (sample[axis]-rest[axis]) * Math.Sign(code);
        }

        private void Learn(M_RelaySeats.Seat seat)
        {
            int button = 0;
            for (int b=0; b<20; b++)
            {
                if (!Input.GetKey(M_RelayInput.Button(seat.Id,b))) continue;
                if (seat.IsFace(b) || Used(b+1)) return;
                button = b+1;
                break;
            }
            // 軸とボタンの両方で届くトリガーは、ボタンが先に戻ることがある。
            // 軸も戻るまで次の登録を開始しない。
            if (candidate == 0 || (count < 2 && pairedAxis == 0))
            {
                float best = .55f;
                for (int a=2; a<sample.Length; a++)
                {
                    float diff = sample[a] - rest[a];
                    int code = (AxisCode+a)*Math.Sign(diff);
                    if (Math.Abs(diff) <= best || Used(code)) continue;
                    best = Math.Abs(diff);
                    pairedAxis = code;
                }
            }
            if (candidate == 0)
            {
                candidate = button != 0 ? button : pairedAxis;
                return;
            }
            if (count < 2 && button != 0) candidate = button;
            if (Value(candidate,seat.Id) > .2f || (pairedAxis != 0 && Value(pairedAxis,seat.Id) > .2f)) return;
            bindings[count++] = candidate;
            candidate = pairedAxis = 0;
            if (Ready)
            {
                PlayerPrefs.SetString(pref,string.Join(",",bindings));
                PlayerPrefs.Save();
            }
        }
    }
}
