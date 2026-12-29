using MasterRelay;
using UnityEngine;
using UnityEngine.UI;

// 2つの Canvas に同じレイアウトと選択状態を描く。入力はメイン画面でのみ受け付ける。
internal sealed class M_MenuHud
{
    private readonly M_SceneChanger flow;
    private readonly Canvas canvas;
    private readonly Font font;
    private readonly bool interactive;
    private readonly RectTransform root;
    private RectTransform normal,settings,bar,logo,headline;
    private int lastFocus=-1;
    private bool lastOptions;
    private readonly ButtonArt[] menu=new ButtonArt[2], extra=new ButtonArt[3];
    private readonly RectTransform[] calls=new RectTransform[2];
    private readonly CanvasGroup[] fades=new CanvasGroup[2];
    private static readonly Color Ink=C(0x103456), Teal=C(0x006883), Gold=C(0xFFE746);
    private static Color C(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
    private sealed class ButtonArt
    {
        public RectTransform rect,arrow;
        public Text label;
        public M_HudPlate plate;
        public void Focus(bool on)
        {
            if(arrow) arrow.gameObject.SetActive(on);
            float k=on ? 1.045f : 1;
            rect.localScale=Vector3.one*k;
            if(plate)
            {
                plate.color=on?Teal:Ink;
                plate.SetRim(on ? Gold : Color.white);
            }
        }
    }
    public M_MenuHud(M_SceneChanger owner,Canvas c,Font f,bool clickable)
    {
        flow=owner; canvas=c; font=f; interactive=clickable;
        c.renderMode=RenderMode.ScreenSpaceOverlay;
        var scale=c.GetComponent<CanvasScaler>();
        scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scale.referenceResolution=new Vector2(1600,900);
        scale.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
        root=Node(c.transform,"Festival",0,0,1600,900);
        if(flow.IsTitle) Title(); else Result();
        Draw(0);
    }
    public void Show(bool active) => canvas.gameObject.SetActive(active);
    private static RectTransform Node(Transform p,string name,float x,float y,float w,float h,float roll=0)
    {
        var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
        r.SetParent(p,false);
        r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);
        r.sizeDelta=new Vector2(w,h);
        r.anchoredPosition=new Vector2(x,y);
        r.localRotation=Quaternion.Euler(0,0,roll);
        return r;
    }
    private static M_HudPlate Plate(RectTransform r,Color color,float round,Color edge,float border)
    {
        var plate=r.gameObject.AddComponent<M_HudPlate>();
        plate.Setup(color,edge,round,border);
        return plate;
    }
    private static Image Picture(RectTransform r,Sprite sprite)
    {
        var im=r.gameObject.AddComponent<Image>();
        im.sprite=sprite; im.preserveAspect=true; im.raycastTarget=false;
        return im;
    }
    private Text Label(Transform p,string str,float x,float y,float w,float h,int size,Color color,
        float border=0,Color edge=default,float roll=0)
    {
        var t=Node(p,str,x,y,w,h,roll).gameObject.AddComponent<Text>();
        t.font=font; t.fontSize=size; t.fontStyle=FontStyle.Bold;
        t.text=str; t.color=color; t.alignment=TextAnchor.MiddleCenter;
        t.resizeTextForBestFit=true; t.resizeTextMinSize=14; t.resizeTextMaxSize=size;
        t.horizontalOverflow=HorizontalWrapMode.Wrap; t.verticalOverflow=VerticalWrapMode.Truncate;
        t.raycastTarget=false;
        if(border>0)
        {
            var stroke=t.gameObject.AddComponent<Outline>();
            stroke.effectColor=edge;stroke.effectDistance=new Vector2(border,-border);
        }
        return t;
    }
    private ButtonArt Action(Transform area,int index,string name,Sprite sprite,float x,float y,float w,float h)
    {
        var b=new ButtonArt {rect=Node(area,name,x,y,w,h)};
        Graphic target;
        if(sprite) target=Picture(b.rect,sprite);
        else
        {
            var shade=Node(b.rect,"Shadow",0,-6,w,h);
            Plate(shade,C(0x082944),h*.32f,Ink,0);
            var face=Node(b.rect,"Face",0,0,w,h);
            target=b.plate=Plate(face,Teal,h*.32f,Color.white,3);
            b.label=Label(b.rect,name,0,flow.IsTitle?0:7,w-26,h-13,flow.IsTitle?32:24,Color.white);
        }
        if(interactive)
        {
            target.raycastTarget=true;
            var pointer=target.gameObject.AddComponent<M_MenuPointer>();
            pointer.flow=flow;pointer.index=index;
        }
        if(flow.IsTitle)
        {
            b.arrow=Node(b.rect,"Pointer",-w*.5f-36,0,38,44);
            Plate(Node(b.arrow,"Upper",0,8,32,11,-42),Gold,5,Ink,1.5f);
            Plate(Node(b.arrow,"Lower",0,-8,32,11,42),Gold,5,Ink,1.5f);
        }
        return b;
    }
    private void Title()
    {
        normal=Node(root,"Main",0,0,1600,900);
        logo=Node(normal,"Title Logo",352,240,772,322);
        if(flow.titleLogo)
        {
            var art=Picture(logo,flow.titleLogo);
            var rim=art.gameObject.AddComponent<Outline>();
            rim.effectColor=new Color(1,1,1,.94f);
            rim.effectDistance=new Vector2(3,-3);
        }
        else
        {
            Plate(Node(logo,"Shadow",0,-10,678,196),Ink,94,Ink,0);
            Plate(Node(logo,"Panel",0,0,678,196),Teal,94,Color.white,6);
            Label(logo,flow.titleText,3,-6,636,150,84,Ink,3,Ink);
            Label(logo,flow.titleText,0,2,636,150,84,Gold,2,Ink);
            for(int i=0;i<3;i++)
                Plate(Node(logo,"Dash",215+i*29,89,17,48,-24),i==2?Gold:C(0xff564d),5,Ink,1);
        }
        menu[0]=Action(normal,0,"ゲームスタート",flow.startButton,431,1,613,86);
        menu[1]=Action(normal,1,"セッティング",flow.settingsButton,536,-109,364,65);
        for(int i=0;i<2;i++)
        {
            var r=calls[i]=Node(normal,"Voice",0,0,620,111,i==0?-10:9);
            fades[i]=r.gameObject.AddComponent<CanvasGroup>();
            fades[i].blocksRaycasts=false;
            Label(r,i==0?"がんばれー！":"給料泥棒！",0,0,510,104,i==0?61:62,Ink,3.7f,Color.white);
            for(int k=-1;k<=1;k++)Plate(Node(r,"Speed",i==0?215:193,k*14,54-19*Mathf.Abs(k),6,5*k),Ink,3,Ink,0);
        }
        settings=Node(root,"Options",0,0,1600,900);
        Plate(Node(settings,"Shade",0,0,4800,4800),new Color(0,.06f,.16f,.63f),0,Ink,0);
        Plate(Node(settings,"Window",0,0,694,532),C(0xF9FCFF),39,Ink,6);
        Label(settings,"セッティング",0,170,600,86,48,Ink);
        extra[0]=Action(settings,0,"画面表示",null,0,54,528,80);
        extra[1]=Action(settings,1,"配置",null,0,-52,528,80);
        extra[2]=Action(settings,2,"もどる",null,0,-165,305,70);
    }
    private void Result()
    {
        var h=headline=Node(root,"Results",-54,283,1100,240);
        string message=flow.MyPlace+"着おめでとう！！";
        Label(h,flow.teamName,0,56,940,97,73,Gold,4,Ink);
        Label(h,message,0,-46,1070,117,92,Gold,5,Ink);
        Label(root,"＼ 全速だー！！ ／",-555,87,444,88,42,Ink,3,Color.white,13);
        Label(root,"＼ おめでとー！ ／",510,89,466,88,42,Ink,3,Color.white,-12);
        var back=Action(root,0,"× / Enter 長押し\nタイトルに戻る",flow.returnButton,635,-353,266,128);
        Plate(Node(back.rect,"Track",0,-44,205,10),Ink,5,Color.white,1);
        bar=Node(back.rect,"Hold",-102,-44,204,8);
        bar.pivot=new Vector2(0,.5f);
        Plate(bar,Gold,4,Gold,0);
    }
    public void Draw(float t)
    {
        if(!flow.IsTitle)
        {
            bar.localScale=new Vector3(Mathf.Max(.001f,flow.Hold),1,1);
            float u=Mathf.Clamp01(t/.52f);
            headline.localScale=Vector3.one*(1f-Mathf.Pow(1-u,3)*.4f+.09f*Mathf.Sin(u*Mathf.PI));
            return;
        }
        bool opt=flow.Options;
        if(normal.gameObject.activeSelf==opt) normal.gameObject.SetActive(!opt);
        if(settings.gameObject.activeSelf!=opt) settings.gameObject.SetActive(opt);
        if(opt)
        {
            extra[0].label.text=flow.Dual?"表示　２画面":"表示　左右分割";
            extra[1].label.text=M_Flow.Swapped?"配置　２Ｐ → １Ｐ":"配置　１Ｐ → ２Ｐ";
        }
        if(lastOptions!=opt || lastFocus!=flow.Selection)
        {
            var active=opt?extra:menu;
            for(int i=0;i<active.Length;i++) active[i].Focus(i==flow.Selection);
            lastOptions=opt;lastFocus=flow.Selection;
        }
        logo.anchoredPosition=new Vector2(352,240+Mathf.Sin(2.4f*t)*4);
        for(int i=0;i<2;i++)
        {
            float u=Mathf.Repeat(t*.29f+.52f*i+.31f,1f);
            float a=1-Mathf.Pow(1-u,3);
            calls[i].anchoredPosition=new Vector2(Mathf.Lerp(511,i==0?-66:81,a),
                Mathf.Lerp(-292,i==0?-210:-349,a)+Mathf.Sin(u*Mathf.PI)*27);
            float k=Mathf.Lerp(.13f,1f,Mathf.Clamp01(u*3.7f));
            calls[i].localScale=Vector3.one*k;
            fades[i].alpha=Mathf.Min(Mathf.Clamp01(u*9f),Mathf.Clamp01((1-u)*6));
        }
    }
}
