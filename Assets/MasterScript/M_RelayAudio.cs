using UnityEngine;
using MasterRelay;

// シーンごとに1組。2人分のカメラやHUDからは再生しない。
public sealed class M_RelayAudio : MonoBehaviour
{
    private M_SoundBank bank;
    private M_LocalRelayManager game;
    private AudioSource music, previous, crowd, ground, effects, countdown;
    private bool running, paused;
    private float fade = 1f;

    private static AudioSource Source(GameObject parent,bool loop)
    {
        var source=parent.AddComponent<AudioSource>();
        source.playOnAwake=false;
        source.spatialBlend=0;
        source.loop=loop;
        return source;
    }

    public static M_RelayAudio Begin(GameObject owner, M_LocalRelayManager relay, bool title=false)
    {
        var data=Resources.Load<M_SoundBank>("M_SoundBank");
        if(!data) { Debug.LogWarning("[Master] M_SoundBank が見つかりません。"); return null; }
        var sound=owner.AddComponent<M_RelayAudio>();
        sound.bank=data;
        sound.game=relay;
        sound.music=Source(owner,true);
        sound.previous=Source(owner,true);
        sound.effects=Source(owner,false);
        sound.crowd=Source(owner,true);
        Loop(sound.crowd,data.crowd,data.crowdVolume);
        if(relay)
        {
            sound.countdown=Source(owner,false);
            sound.ground=Source(owner,true);
        }
        else Loop(sound.music,title?data.titleBGM:data.resultBGM,data.musicVolume);
        return sound;
    }
    private static void Loop(AudioSource source,AudioClip clip,float volume)
    {
        if(!clip) return;
        source.clip=clip;
        source.volume=volume;
        source.Play();
    }
    private void Cue(AudioClip clip,float scale=1f)
    {
        if(clip) effects.PlayOneShot(clip,bank.effectsVolume*scale);
    }

    // シーン切替直前の決定音とゴール音だけは最後まで再生する。
    private void Tail(AudioClip clip)
    {
        if(!clip) return;
        var tail=new GameObject("Master SE / "+clip.name);
        DontDestroyOnLoad(tail);
        var source=Source(tail,false);
        source.clip=clip;
        source.volume=bank.effectsVolume;
        source.Play();
        Destroy(tail,clip.length+.1f);
    }

    public void Confirm(bool changeScene)
    {
        if(changeScene) Tail(bank.pressKey); else Cue(bank.pressKey);
    }
    public void Select() => Cue(bank.selectUI);
    public void Registered() => Cue(bank.buttonClick);
    public void Ready() => Cue(bank.ok);
    public void ChangeMode() => Cue(bank.modeChange);
    public void Throw(bool cpu) => Cue(bank.yajiThrow,cpu?.55f:.86f);
    public void Hit() => Cue(bank.hit);
    public void Dodge() => Cue(bank.yokeru);
    public void Finish(int place) => Tail(bank.Goal(place));
    public void OnMarks()
    {
        countdown.clip=bank.yoiDon;
        countdown.volume=bank.effectsVolume*.7f;
        if(countdown.clip) countdown.Play();
    }
    public void Go()
    {
        if(running) return;
        running=true;
        countdown.Stop();
        Cue(bank.startGun,.82f);
        Loop(music,bank.Stage(1),bank.musicVolume);
        Loop(ground,bank.ground,bank.groundVolume);
    }
    private static void Pause(AudioSource s,bool value)
    {
        if(value) s.Pause(); else s.UnPause();
    }
    private void LateUpdate()
    {
        if(!game) return;
        bool waiting=!game.IsPlaying || Time.timeScale<=0;
        if(paused!=waiting)
        {
            paused=waiting;
            Pause(countdown,paused);
            Pause(music,paused); Pause(previous,paused); Pause(ground,paused);
        }
        if(!running || paused || !game.Race.Running) return;
        var next=bank.Stage(game.Race.Lap);
        // 曲が同じなら再生位置を維持。第3曲が空欄の時も第5周で巻き戻さない。
        if(next && next!=music.clip)
        {
            var swap=previous;
            previous=music;
            music=swap;
            music.Stop();
            Loop(music,next,0);
            fade=0;
        }
        if(fade<1)
        {
            fade=Mathf.Min(1,fade+Time.deltaTime/Mathf.Max(.05f,bank.crossfadeSeconds));
            previous.volume=(1-fade)*bank.musicVolume;
            music.volume=fade*bank.musicVolume;
            if(fade>=1) previous.Stop();
        }
    }
}
