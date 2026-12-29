using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

// 空、地面、応援席を板ごとにまとめる。人物、校舎、表彰台、メガホンは通常の3Dモデル。
internal sealed class M_MenuScenery : System.IDisposable
{
    private readonly List<Vector3> points=new List<Vector3>();
    private readonly List<Color32> colors=new List<Color32>();
    private readonly List<int> indices=new List<int>();
    private readonly List<Mesh> meshes=new List<Mesh>();
    private readonly Material paint;
    private readonly Camera cam;
    private readonly System.Random rand=new System.Random(612);
    private float depth;
    private float Range(float a,float b) => Mathf.Lerp(a,b,(float)rand.NextDouble());
    private void Commit(string name,float z)
    {
        var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
        var mesh=new Mesh {name=name};
        mesh.SetVertices(points); mesh.SetColors(colors);mesh.SetTriangles(indices,0);mesh.RecalculateBounds();
        go.GetComponent<MeshFilter>().sharedMesh=mesh;
        var r=go.GetComponent<MeshRenderer>();
        r.sharedMaterial=paint;
        r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        go.transform.SetPositionAndRotation(cam.transform.forward*z,cam.transform.rotation);
        meshes.Add(mesh);
        points.Clear();colors.Clear();indices.Clear();depth=0;
    }
    private void Point(float x,float y,int rgb)
    {
        points.Add(new Vector3(x,y,depth));
        colors.Add(new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255));
    }
    private void Tri(int a,int b,int c) {indices.Add(a);indices.Add(b);indices.Add(c);}
    private void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,int color,int end=-1)
    {
        int n=points.Count;depth-=.00005f;
        int e=end<0?color:end;
        Point(a.x,a.y,color); Point(b.x,b.y,color); Point(c.x,c.y,e); Point(d.x,d.y,e);
        Tri(n,n+1,n+2); Tri(n,n+2,n+3);
    }
    private void Rect(float x,float y,float w,float h,int col,int top=-1)
    {
        Quad(new Vector2(x,y),new Vector2(x+w,y),new Vector2(x+w,y+h),new Vector2(x,y+h),col,top);
    }
    private void Oval(float x,float y,float w,float h,int rgb,int steps=24)
    {
        int n=points.Count; depth-=.00005f; Point(x,y,rgb);
        for(int i=0;i<steps;i++)
        {
            float a=2*Mathf.PI*i/steps;
            Point(x+Mathf.Cos(a)*w,y+Mathf.Sin(a)*h,rgb);
            Tri(n,n+i+1,n+(i+1)%steps+1);
        }
    }
    private void Cloud(float x,float y,float size,int rgb)
    {
        Oval(x,y,1.5f*size,.14f*size,rgb);
        Oval(x-.49f*size,y+.115f*size,.52f*size,.21f*size,rgb);
        Oval(x+.05f*size,y+.19f*size,.47f*size,.35f*size,rgb);
        Oval(x+.59f*size,y+.09f*size,.49f*size,.21f*size,rgb);
    }
    private void Stands(float y)
    {
        int[] shirts={0xFAE2A6,0x63AFA8,0xDA7A6F,0xFBFBF2,0x7AA8CA,0xF2AA68};
        for(int i=-34;i<=34;i++)
        {
            float x=i*.31f, h=Range(.25f,.38f);
            int c=shirts[rand.Next(shirts.Length)];
            Rect(x-.087f,y,.17f,h,c);
            Oval(x,y+h,.10f,.11f,0x534454,10);
            Oval(x,y+h-.034f,.086f,.084f,0xFFDAAB,10);
            if(i%3==0)
            {
                var v=new Vector2(x+.19f,y+h+.076f);
                Quad(new Vector2(x+.043f,y+.1f),new Vector2(x+.09f,y+.1f),v+Vector2.right*.04f,v,c);
            }
        }
        Rect(-20,y+.055f,40,.044f,0xFFFBDE);
        Rect(-20,y-.04f,40,.12f,0x93B3A2);
        for(int i=-14;i<=14;i++) Rect(i*.78f,y,.037f,.31f,0xFFFBDE);
        Rect(-20,y+.28f,40,.032f,0xFFFBDE);
    }
    private void Pennants()
    {
        int[] flags={0xED4F4E,0xFFF7D5,0xFEC82F,0x26A8BF,0xFFF7D5};
        for(int i=0;i<19;i++)
        {
            float x=-8.42f+i*.5f;
            float y=4.06f+.045f*(x+4.72f)*(x+4.72f);
            float y1=4.06f+.045f*(x+5.22f)*(x+5.22f);
            Quad(new Vector2(x,y),new Vector2(x+.5f,y1),new Vector2(x+.5f,y1+.02f),new Vector2(x,y+.02f),0x355777);
            int n=points.Count; depth-=.0001f;
            Point(x+.04f,y,flags[i%5]);Point(x+.46f,y1,flags[i%5]);Point(x+.24f,(y+y1)*.5f-.38f,flags[i%5]);
            Tri(n,n+1,n+2);
        }
    }
    // タイトルの右カーブ。向正面とホームの直線も同じレーン境界を使う。
    private static Vector2 Track(float t,float lane)
    {
        const float x=-3.25f, y=-1.69f;
        float a=Mathf.Clamp01(t)*Mathf.PI;
        float line=t<0?t:t>1?1-t:0;
        return new Vector2(x+Mathf.Sin(a)*(2.18f+lane*2.35f)+line*11f,
            y+Mathf.Cos(a)*(.78f+lane*1.68f)-line*1.44f);
    }
    private void Lane(float a,float b,int col)
    {
        for(int i=-1;i<=48;i++)
        {
            float u=i<0?-2:i/48f, v=i==48?3:(i+1)/48f;
            Quad(Track(u,a),Track(u,b),Track(v,b),Track(v,a),col);
        }
    }
    public M_MenuScenery(Camera camera,Shader shader,bool title)
    {
        cam=camera;
        paint=new Material(shader);
        float horizon=title?.72f:-1.25f;
        Rect(-40,-30,80,60,0xB6EBFC);
        Rect(-40,horizon,80,7,title?0xFFF9D7:0xB8ECFF,title?0x6DD3F7:0x208CF9);
        Rect(-40,horizon+7,80,24,title?0x6DD3F7:0x208CF9);
        Cloud(-6.6f,2.59f,1.36f,0xF5FCFF);
        Cloud(-2.1f,1.99f,.8f,0xFFFAE8);
        Cloud(5.4f,2.44f,1.4f,0xF5FCFF);
        Cloud(1.7f,1.17f,.8f,0xE9F6FF);
        for(int j=-18;j<=18;j++) Oval(j*.72f,horizon+.16f,1.06f,Range(.5f,1.06f),0x99CEB4,16);
        for(int j=-24;j<=24;j++) Oval(j*.53f,horizon+.052f,.58f,Range(.28f,.76f),0x69AF87,12);
        Rect(-40,-25,80,25+horizon,0xF5B66A,0xFAD595);
        if(title)
        {
            Pennants();
            Rect(-40,-25,80,25+horizon,0xFFDF92,0xFFEFB8);
            Lane(0,1,0xDF5942);Lane(0,.333f,0xF07C51);Lane(.667f,1,0xE96A46);
            for(int j=0;j<=3;j++)Lane(j/3f-.012f,j/3f+.012f,0xFFF6DF);
            for(int j=0;j<=3;j++)Quad(Track(1.27f+j*.028f,.67f),Track(1.284f+j*.028f,.67f),
                Track(1.284f+j*.028f,.99f),Track(1.27f+j*.028f,.99f),0xFFF2CE);
        }
        else
        {
            for(int i=0;i<330;i++)Rect(Range(-10,10),Range(-5,horizon),Range(.03f,.13f),.012f,i%3==0?0xFFE0A2:0xF8C983);
            for(int i=0;i<4;i++) Rect(-36,horizon-.4f-i*.37f,72,.029f,0xFFF2D6);
        }
        Commit("Sky and running track",32);
        if(!title) {Stands(horizon);Commit("Supporters",7);}
    }
    public void Shadows(bool title)
    {
        if(title)
        {
            Oval(-4.72f,-3.71f,1.15f,.124f,0xBD4939);
            Oval(-1.67f,-.84f,.88f,.078f,0xB94B3B);
        }
        else
        {
            Oval(-.81f,-3.77f,3.99f,.197f,0xD7995E);
            Oval(3.64f,-3.68f,.58f,.109f,0xDAA063);
            Oval(4.72f,-3.68f,.58f,.109f,0xDAA063);
        }
        Commit("Ground shadows",3);
    }
    public void Dispose()
    {
        foreach(var m in meshes) Object.Destroy(m);
        Object.Destroy(paint);
    }
}
