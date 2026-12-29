using UnityEngine;

namespace MasterRelay
{
    // 手動操作中は回転を補正しない。停止直後に全走者から選び、次の操作まで同じ人を追う。
    internal sealed class M_AimAssist
    {
        public int Index { get; private set; }
        public bool Locked { get; private set; }
        private bool acquired;
        private float wait;

        public void Reset()
        {
            acquired = Locked = false;
            wait = 0f;
        }

        public static int Nearest(M_TrackRunner[] runners, Vector3 eye, Vector3 forward, float height)
        {
            // 透視投影では中央からのピクセル距離は視線との角度の tan に比例する。
            // 画面外しかいないときも角度の小さい方向へ戻す。距離・チーム・発射種別は不問。
            float best = float.NegativeInfinity;
            int index = 0;
            for (int i = 0; i < runners.Length; i++)
            {
                Vector3 line = runners[i].transform.position + Vector3.up * height - eye;
                if (line.sqrMagnitude < .000001f) continue;
                float score = Vector3.Dot(forward, line.normalized);
                if (score > best) { best = score; index = i; }
            }
            return index;
        }

        public Quaternion Step(M_TrackRunner[] runners, Vector3 eye, float height, Quaternion facing,
            Vector2 input, float deadZone, float speed, bool invertY, bool cycle,
            float delay, float turnSpeed, float dt)
        {
            Locked = false;
            if (input.sqrMagnitude > deadZone * deadZone)
            {
                Vector3 e = facing.eulerAngles;
                float pitch = Mathf.DeltaAngle(0, e.x) + input.y * speed * dt * (invertY ? 1f : -1f);
                facing = Quaternion.Euler(Mathf.Clamp(pitch, -80f, 80f), e.y + input.x * speed * dt, 0);
                Index = Nearest(runners, eye, facing * Vector3.forward, height);
                acquired = false;
                wait = delay;
                return facing;
            }
            if (cycle)
            {
                Index = (Index + 1) % runners.Length;
                acquired = true;
                wait = 0f;
            }
            if (!acquired)
            {
                Index = Nearest(runners, eye, facing * Vector3.forward, height);
                wait -= dt;
                if (wait > 0f) return facing;
                acquired = true;
            }
            Vector3 line = runners[Index].transform.position + Vector3.up * height - eye;
            if (line.sqrMagnitude < .000001f) return facing;
            Quaternion goal = Quaternion.LookRotation(line);
            var next = Quaternion.RotateTowards(facing, goal, Mathf.Max(1f, turnSpeed) * dt);
            Locked = Quaternion.Angle(next, goal) < .25f;
            return next;
        }
    }
}
