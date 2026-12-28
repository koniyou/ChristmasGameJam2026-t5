using System;

public static class M_Impact
{
    // 各フレームの相対移動区間に対する最短距離。弾が走者を通り抜けても判定する。
    public static float MissSquared(float x,float y,float z,float bx,float by,float bz)
    {
        float dx=bx-x,dy=by-y,dz=bz-z;
        float length=dx*dx+dy*dy+dz*dz;
        float u=length<1e-9f ? 0 : Math.Max(0,Math.Min(1,-(x*dx+y*dy+z*dz)/length));
        x+=dx*u; y+=dy*u; z+=dz*u;
        return x*x+y*y+z*z;
    }
}
