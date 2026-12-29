using System;

// レースとは独立した、走り終わったプレイヤーのカメラと入力の進行。
public sealed class M_Sideline
{
    public enum Phase { FirstPerson, Walk, Breath, Return }
    public Phase State { get; private set; }
    public float Elapsed { get; private set; }
    public bool FromTrack { get; private set; }
    public bool Active => State!=Phase.FirstPerson;
    public bool Playing => State==Phase.Breath;
    public float WalkSeconds { get; private set; }
    public float FrameSeconds { get; private set; }
    public float ReturnSeconds { get; private set; }
    public static float Ease(float value)
    {
        float x=Math.Max(0,Math.Min(1,value));
        return x*x*(3-2*x);
    }
    public void Start(bool afterPass,float walk,float frame,float rise)
    {
        FromTrack=afterPass;
        State=afterPass ? Phase.Walk : Phase.Breath;
        Elapsed=0;
        WalkSeconds=Math.Max(.1f,walk);
        FrameSeconds=Math.Max(.05f,frame);
        ReturnSeconds=Math.Max(.05f,rise);
    }
    public void EndForExchange()
    {
        State=Phase.FirstPerson;
        Elapsed=0;
    }
    public void Recover()
    {
        if(!Playing) return;
        State=Phase.Return;
        Elapsed=0;
    }
    public void Advance(float dt)
    {
        if(!Active || dt<=0) return;
        Elapsed+=dt;
        if(State==Phase.Walk && Elapsed>=WalkSeconds)
        {
            Elapsed-=WalkSeconds;
            State=Phase.Breath;
        }
        if(State==Phase.Return && Elapsed>=ReturnSeconds)
        {
            State=Phase.FirstPerson;
            Elapsed=0;
        }
    }
}
