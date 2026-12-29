using System;
using UnityEngine;

// 走者と別に、各COMチームの野次役をインフィールドへ1人ずつ置く。
public sealed class M_ComCallers : IDisposable
{
    private readonly M_FieldActor[] people;
    private readonly float[] lastCall;
    private static readonly Color[] Colors={
        new Color(.18f,.51f,1),new Color(.21f,.87f,.5f),new Color(1,.72f,.05f)
    };
    public int Count => people.Length;
    public M_ComCallers(GameObject source,M_TrackRunner[] teams,Vector3[] marks,float height)
    {
        int count=source?Mathf.Max(0,teams.Length-1):0;
        people=new M_FieldActor[count];
        lastCall=new float[count];
        for(int i=0;i<count;i++)
        {
            Vector3 local=marks!=null && i<marks.Length ? marks[i] : DefaultPosition(i);
            var track=teams[0].Track.transform;
            var body=new M_FieldActor(source,null,height,teams[i+1].name+" / 野次役",Colors[i%Colors.Length]);
            people[i]=body;
            lastCall[i]=-100;
            body.Place(track.TransformPoint(local),track.rotation);
            body.Pose(0,0,0,0);
        }
    }
    public static Vector3 DefaultPosition(int i)
    {
        switch(i%3)
        {
            case 0: return new Vector3(12,0,-55);
            case 1: return new Vector3(-26,0,0);
            default:return new Vector3(12,0,55);
        }
    }
    public void Face(Vector3 target,float now)
    {
        for(int i=0;i<people.Length;i++)
        {
            var body=people[i];
            Vector3 look=Vector3.ProjectOnPlane(target-body.Root.position,Vector3.up);
            if(look.sqrMagnitude>.01f) body.Root.rotation=Quaternion.LookRotation(look);
            float age=now-lastCall[i];
            float shout=M_Sideline.Ease(age/.22f)*(1-M_Sideline.Ease((age-.75f)/.32f));
            body.Pose(now+.57f*i,0,0,0,shout);
        }
    }
    public int Prepare(Vector3 runner,Vector3 direction,Vector3 destination,float now,int targetTeam)
    {
        int best=-1;
        float bestScore=float.NegativeInfinity;
        for(int i=0;i<people.Length;i++)
        {
            if (i+1==targetTeam) continue; // 自分の組には投げない
            var point=people[i].Root.position;
            float front=Vector3.Dot((point-runner).normalized,direction);
            float score=front*24-Vector3.Distance(point,destination);
            if(score>bestScore){ best=i; bestScore=score; }
        }
        if(best>=0) lastCall[best]=now;
        return best;
    }
    public Vector3 Mouth(int i) => people[i].Mouth;
    public void Dispose() { foreach(var person in people) person.Dispose(); }
}
