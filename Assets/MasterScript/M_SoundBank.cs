using UnityEngine;

// Assets/MasterScript/Resources/M_SoundBank.asset を全シーンで共用する。
public sealed class M_SoundBank : ScriptableObject
{
    [Header("BGM　自チームの周回で切り替え")]
    public AudioClip titleBGM;
    [Tooltip("1・2周目")] public AudioClip mainStage1;
    [Tooltip("3・4周目")] public AudioClip mainStage2;
    [Tooltip("5・6周目。空欄なら2曲目を継続")] public AudioClip mainStage3;
    public AudioClip resultBGM;
    [Header("タイトル・リザルト　未設定の音は鳴らさない")]
    public AudioClip pressKey, selectUI;
    [Header("環境音")]
    public AudioClip crowd, ground;
    [Header("参加・スタート")]
    public AudioClip buttonClick, ok, yoiDon, startGun;
    [Header("野次・応援")]
    public AudioClip modeChange, yajiThrow, hit, yokeru;
    [Header("自チームがゴールした順位")]
    public AudioClip first, second, third, fourth;
    [Header("音量")]
    [Range(0,1)] public float musicVolume=.24f, crowdVolume=.10f, groundVolume=.22f, effectsVolume=.75f;
    [Range(.05f,3f)] public float crossfadeSeconds=.8f;

    public AudioClip Stage(int lap)
    {
        if(lap>=5 && mainStage3) return mainStage3;
        if(lap>=3 && mainStage2) return mainStage2;
        return mainStage1;
    }
    public AudioClip Goal(int place) => place==1?first:place==2?second:place==3?third:place==4?fourth:null;

    public bool Complete => titleBGM && mainStage1 && mainStage2 && mainStage3 && resultBGM && crowd && ground &&
        buttonClick && ok && yoiDon && startGun && modeChange && yajiThrow && hit && yokeru &&
        first && second && third && fourth;
}
