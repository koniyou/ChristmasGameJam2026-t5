using System;

// 時刻はゲーム内秒。押し続け、前の周の入力、ポーズ前の入力は使わない。
public sealed class M_Exchange
{
    private float giver=-1000f, receiver=-1000f;
    public bool Gave => giver>=0;
    public bool Received => receiver>=0;
    public bool Matched { get; private set; }
    public bool Missed { get; private set; }
    public void Reset()
    {
        giver=receiver=-1000f;
        Matched=Missed=false;
    }
    public void Tick(float now,bool inWindow,bool inLane,bool give,bool receive,float tolerance)
    {
        if(!inWindow || !inLane) { Reset(); return; }
        if(Matched) return;
        tolerance=Math.Max(.05f,tolerance);
        if((Gave && now-giver>tolerance) || (Received && now-receiver>tolerance))
        {
            Reset();
            Missed=true;
        }
        if(give) giver=now;
        if(receive) receiver=now;
        if(give || receive) Missed=false;
        Matched=Gave && Received && Math.Abs(giver-receiver)<=tolerance;
    }
    public static int LaneStep(float axis,bool clockwise)
    {
        int direction=axis>.55f?1:axis<-.55f?-1:0;
        return clockwise ? -direction : direction;
    }
}
