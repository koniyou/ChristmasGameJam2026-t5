using System;

// どちらも線までの残り距離で管理する。順位に使うのはバトン所持者の距離のみ。
public sealed class M_RunUp
{
    public const float ShoulderGap = .85f;
    public float Left { get; private set; }
    public float Speed { get; private set; }
    public float Pace { get; private set; }
    public float Stride { get; private set; }
    public bool Moving { get; private set; }
    public bool Active { get; private set; }
    public float Gap(float remaining) => ShoulderGap + Math.Max(0,remaining-Left);
    public bool Reachable(float remaining,float reach) => Gap(remaining) <= Math.Max(ShoulderGap,reach);
    public void Reset()
    {
        Active=Moving=false;
        Left=Speed=Pace=Stride=0;
    }
    public void Step(float remaining,float straight,float input,float dt,float initialPace)
    {
        if (!Active)
        {
            Active=true;
            // 直線の入口から約8m先に立ち、追いついてくる相方と合流する。
            Left=straight*.81f;
            Pace=Math.Max(4f,Math.Min(14f,initialPace));
        }
        Moving |= remaining <= straight;
        if (!Moving) return;
        Left=Math.Min(remaining,Left);
        if (dt<=0 || Left<=0) { if (Left<=0) Speed=0; return; }
        if (Math.Abs(input)>.2f) Pace=Math.Max(4f,Math.Min(14f,Pace+input*dt*9f));
        Speed=Math.Max(Speed-dt*14f,Math.Min(Speed+dt*13f,Pace));
        float step=Math.Min(Left,Speed*dt);
        Left=Math.Max(0,Left-step);
        Stride+=step*.235f;
        if (Left<=0) Speed=0;
    }
}
