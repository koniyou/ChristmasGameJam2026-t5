using System;
using UnityEngine;
using UnityEngine.Events;

namespace MasterRelay
{
    // Update で横移動を渡し、M_TrackRunner.Update 後、M_VoiceWordShooter.LateUpdate 前に照準を更新。
    [DefaultExecutionOrder(-200)]
    [DisallowMultipleComponent]
    public sealed class M_LocalRelayManager : MonoBehaviour
    {
        [Serializable] public sealed class WordEvent : UnityEvent<string, int, Camera> { }
        [Header("Race")]
        public M_TrackRunner runner;
        public Camera runnerCamera, supportCamera;
        public Canvas raceCanvas;
        public M_VoiceWordShooter voice;
        public M_PlayerController driver;
        public M_StaminaController stamina;
        public Texture2D[] breathArt;
        public Sprite reticle;
        [Header("野次と深呼吸")]
        [Min(0)] public float costPerLetter = 1.5f;
        [Min(0)] public float loudVoiceCost = 10;
        [Min(.5f)] public float breathCycle = 1.65f;
        [Range(1, 99)] public float readyAbove = 90;
        public bool invertDriveY;
        [Header("Support")]
        [Range(10f, 180f)] public float aimSpeed = 64;
        [Range(0, 3)] public float targetHeight = .35f;
        public bool invertAimY;
        [Header("照準アシスト")]
        [Tooltip("スティックの微小な揺れを無視する範囲")]
        [Range(0, .45f)] public float aimDeadZone = .12f;
        [Tooltip("視点移動を止めてから吸着が始まるまでの秒数")]
        [Range(0, .4f)] public float aimAssistDelay = .07f;
        [Tooltip("自動で走者に向く速さ（度 / 秒）")]
        [Range(30, 720)] public float aimAssistSpeed = 240f;
        [Header("Display / Controls")]
        public bool forceSplitScreen;
#if UNITY_EDITOR
        [Tooltip("Gameビューを2つ開き、Display 1 と 2 を選びます。再生中は F2 で切替。")]
        public bool previewTwoDisplays;
#endif
        [Tooltip("動作確認用。T でリザルトへスキップ")]
        public bool allowTestSkip = true;
        public string Countdown { get; set; } = "";
        public Font HudFont => hudFont;
        public float SupportEnergy { get; private set; } = 100;
        private M_SupportView presentation;
        public bool Breathing { get; private set; }
        public bool InMinigame => Breathing && (!presentation || presentation.Playing);
        public bool GoingInfield => presentation && presentation.Walking;
        public float GaugeOpacity => presentation ? presentation.GaugeOpacity : 1;
        public float Marker => Mathf.PingPong((Time.time - breathStart) * 4f / Mathf.Max(.5f,breathCycle),2f)-1f;
        public int BreathGrade => Time.time < gradeUntil ? grade : -1;
        public string Feedback => Time.time < noticeUntil ? notice : "";
        public M_RaceManager Race { get; private set; }
        private readonly M_AimAssist assist = new M_AimAssist();
        public bool Receiving => Race && Race.Receiving;
        public Vector3 ReceiverHand => presentation ? presentation.ReceiverHand : runner.transform.position;
        public Vector3 ReceiverMouth => presentation ? presentation.ReceiverMouth : supportCamera.transform.position;
        public void FollowNewRunner() { if (presentation) presentation.FollowNewRunner(); }
        public int TargetIndex => Receiving ? 0 : assist.Index;
        public M_TrackRunner LockedRunner => Receiving ? runner : assist.Locked && !Breathing ? Race.Players[TargetIndex] : null;
        private int grade;
        private float breathStart, gradeUntil, noticeUntil;
        private string notice;
        private M_BallShooter shooter;
        public M_BallShooter Shooter => shooter;
        [Serializable] public class NumberEvent : UnityEvent<int> {}
        [Header("演出用イベント")]
        public NumberEvent onCheckpoint = new NumberEvent();
        public NumberEvent onBreath = new NumberEvent();
        public UnityEvent onHit = new UnityEvent(), onFinish = new UnityEvent();
        [Header("Word / Power / Support Camera")]
        public WordEvent onWordFired = new WordEvent();
        public UnityEvent onBatonPassed = new UnityEvent();

        public int RunnerPlayer => runnerIndex + 1;
        public int SupportPlayer => 2 - runnerIndex;
        public bool IsPlaying => initialized && !paused && inputs.Seats.Ready;
        public Ray AimRay => supportCamera.ViewportPointToRay(new Vector3(.5f, .5f, 0));

        private readonly M_RelayInput inputs = new M_RelayInput();
        private readonly M_RelayHud[] hud = new M_RelayHud[2];
        internal M_RelayAudio Sound { get; private set; }
        private MicrophoneTester mic;
        private int runnerIndex, lastPass = -1;
        private float warningUntil, oldScale;
        private bool dual, swapped, paused, initialized, focused = true;
        private KeyCode voiceKey;
        private bool homeStraight, usingTriggers;
        private bool blocked, oldBackground;
#if !UNITY_EDITOR
        private bool activating;
#endif
        private Vector2 aim;
        private bool cycleAim;
        private Font hudFont;

        private void Start()
        {
            if (!runner || !runnerCamera || !supportCamera || runnerCamera == supportCamera ||
                !voice || !voice.TryGetComponent(out mic))
            {
                Debug.LogError("[Local Relay] 走者、カメラ2台、M_VoiceWordShooter とマイクの参照を確認してください。", this);
                enabled = false;
                return;
            }
            Race = GetComponent<M_RaceManager>();
            shooter = GetComponent<M_BallShooter>();
            presentation = GetComponent<M_SupportView>();
            swapped = M_Flow.Swapped;
            forceSplitScreen |= M_Flow.ForceSplit;
#if UNITY_EDITOR
            previewTwoDisplays=M_Flow.PreviewTwo ?? previewTwoDisplays;
#endif
            if (M_Flow.Keyboard) inputs.Seats.FillKeyboard();
            M_Flow.Keyboard = false;
            oldBackground = Application.runInBackground;
            Application.runInBackground = true;
            hudFont = M_RelayHud.MakeFont();
            for (int i = 0; i < 2; i++) hud[i] = new M_RelayHud(transform, i, hudFont);
            Sound = M_RelayAudio.Begin(gameObject,this);
            if (inputs.Seats.Ready) Sound?.Ready();
            initialized = true;
            voice.OnFired.AddListener(Fired);
            Display.onDisplaysUpdated += RefreshDisplays;
            RefreshDisplays();
            Wait(!inputs.Seats.Ready || !focused);
        }

        private void OnEnable()
        {
            if (!initialized) return;
            Application.runInBackground = true;
            voice.OnFired.AddListener(Fired);
            Display.onDisplaysUpdated += RefreshDisplays;
            RefreshDisplays();
            foreach (var h in hud) h.Show(true);
            Wait(!inputs.Seats.Ready || !focused);
        }
        private void OnDisable()
        {
            if (!initialized) return;
            Display.onDisplaysUpdated -= RefreshDisplays;
            if (voice) voice.OnFired.RemoveListener(Fired);
            CancelInput();
            if (paused) { Time.timeScale = oldScale; paused = false; }
            Application.runInBackground = oldBackground;
            foreach (var h in hud) h.Show(false);
        }
        private void OnDestroy()
        {
            foreach (var h in hud) h?.Dispose();
            if (hudFont && hudFont.dynamic && hudFont.hideFlags == HideFlags.DontSave) Destroy(hudFont);
        }
        private void OnApplicationFocus(bool focus)
        {
            focused = focus;
            if (initialized && isActiveAndEnabled && !focus) Wait(true);
        }

        private void Wait(bool wait)
        {
            if (wait == paused) return;
            if (wait) { if(Race) Race.CancelExchange(); CancelInput(); oldScale = Time.timeScale; Time.timeScale = 0; }
            else { Time.timeScale = oldScale; blocked = true; }
            paused = wait;
        }
        private void CancelInput()
        {
            if (voice) { voice.CancelVoice(); voice.ReloadUp(); }
            if (driver) driver.Drive = Vector2.zero;
            blocked = true;
            voiceKey = KeyCode.None;
            usingTriggers = false;
            aim = Vector2.zero;
            cycleAim = false;
            assist.Reset();
        }

        private void RefreshDisplays()
        {
#if !UNITY_EDITOR
            if (activating) return;
#endif
#if UNITY_EDITOR
            dual = previewTwoDisplays && !forceSplitScreen;
            M_Flow.PreviewTwo=dual;
#else
            dual = false;
            if (!forceSplitScreen && Display.displays.Length > 1)
            {
                try
                {
                    activating = true;
                    Display second = Display.displays[1];
                    if (!second.active) second.Activate();
                    dual = second.active;
                }
                catch (Exception e) { Debug.LogWarning("[Local Relay] 左右分割に切り替えます。 " + e.Message); }
                finally { activating = false; }
            }
#endif
            Route();
        }
        private void Route()
        {
            for (int role = 0; role < 2; ++role)
            {
                int player = runnerIndex ^ role;
                int output = M_RelaySeats.Output(runnerIndex, role == 1, swapped);
                var cam = role == 0 ? runnerCamera : supportCamera;
                cam.targetDisplay = dual ? output : 0;
                cam.rect = dual ? new Rect(0, 0, 1, 1) : new Rect(.5f * output, 0, .5f, 1);
                cam.ResetAspect();
                hud[player].Route(output, dual, role == 1);
            }
            if (raceCanvas)
            {
                raceCanvas.worldCamera = runnerCamera;
                raceCanvas.targetDisplay = runnerCamera.targetDisplay;
            }
        }

        private void Update()
        {
            driver.Drive = Vector2.zero;
            if (allowTestSkip && Input.GetKeyDown(KeyCode.T))
            {
                SaveConfirmKeys();
                M_Flow.ByPlace=null;
                M_Flow.ResultRank = 0; M_Flow.Go(Race.ResultScene); return;
            }
            if (inputs.QuitPressed)
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
                return;
            }
            if (inputs.FlipPressed) { M_Flow.Swapped = swapped = !swapped; Route(); }
            if (inputs.SplitPressed)
            {
#if UNITY_EDITOR
                previewTwoDisplays=!dual;
                forceSplitScreen=false;
#else
                M_Flow.ForceSplit = forceSplitScreen = !forceSplitScreen;
#endif
                RefreshDisplays();
            }
            if (inputs.MicPressed) { CancelInput(); mic.StartMic(); }
            bool remap = Input.GetKeyDown(KeyCode.F3);
            if (inputs.ResetPressed || remap)
            {
                CancelInput();
                inputs.ResetSeats(remap);
                warningUntil = 0;
                Wait(true);
                return;
            }
            if (!focused) return;
            bool readyBefore = inputs.Seats.Ready;
            int aBefore=inputs.Seats[0].Progress, bBefore=inputs.Seats[1].Progress;
            inputs.Poll();
            if(!readyBefore && !inputs.DeviceLost)
            {
                if(inputs.Seats[0].Progress>aBefore || inputs.Seats[1].Progress>bBefore) Sound?.Registered();
                if(inputs.Seats.Ready) Sound?.Ready();
            }
            if (inputs.DeviceLost) CancelInput();
            if (inputs.Seats.Simultaneous) warningUntil = Time.unscaledTime + 1.5f;
            Wait(!inputs.Seats.Ready);
            if (!IsPlaying || Time.timeScale <= 0 || !Race.Running) return;
            Race.PrepareLanes();
            M_RelayInput.Frame run = inputs.Read(runnerIndex);
            M_RelayInput.Frame aid = inputs.Read(1 - runnerIndex, true);
            UpdateExchange(aid.pace,Time.deltaTime);
            if (Breathing && presentation)
            {
                bool previouslyPlaying=presentation.Playing;
                presentation.Step(Time.deltaTime);
                if(!previouslyPlaying && presentation.Playing)
                {
                    breathStart=Time.time;
                    blocked=true;
                }
                if(!presentation.Active)
                {
                    Breathing=false;
                    blocked=true;
                    assist.Reset();
                }
            }
            if (InMinigame && SupportEnergy > readyAbove && grade != 6 && gradeUntil > 0 && Time.time >= gradeUntil)
            {
                if(presentation) presentation.Recover();
                else Breathing=false;
                blocked=true;
                assist.Reset();
            }

            if (readyBefore) Race.BatonInput(run.baton,aid.baton);
            driver.Drive = new Vector2(run.stick.x, invertDriveY ? -run.stick.y : run.stick.y);
            // 移動中も新しい走者のスティックと双方のバトン入力は有効。
            if(Breathing && !InMinigame) return;
            // 参加・交代・切断時の押しっぱなしを、次の役割に持ち越さない。
            if (blocked)
            {
                blocked = aid.anyHeld;
                if (blocked || !readyBefore) return;
            }
            if (Breathing)
            {
                if (aid.breath && Time.time >= gradeUntil)
                {
                    int gain = M_Rules.Score(Marker);
                    grade = gain == 25 ? 3 : gain == 20 ? 4 : gain == 15 ? 5 : 6;
                    gradeUntil = Time.time + .38f;
                    SupportEnergy = Mathf.Min(100, SupportEnergy + gain);
                    onBreath.Invoke(gain);
                }
                return;
            }
            // ○・□ で選択した種類は区間が切り替わっても保持。発声・装填の途中は変更しない。
            M_Rules.Section phase = Race.Section;
            bool home = phase == M_Rules.Section.Cheer;
            bool idle = !usingTriggers && voiceKey == KeyCode.None;
            bool allowMic = SupportEnergy>0 && (!Receiving || aid.pad || !aid.selectHeckle);
            bool pressed = idle && allowMic && shooter.Ready && (aid.triggerDown || aid.pressed != KeyCode.None);
            bool cheer = Receiving || voice.Cheer;
            if (idle && !Receiving)
            {
                if (aid.selectHeckle || aid.selectCheer) cheer = aid.selectCheer;
                else if (!aid.pad && !pressed && home != homeStraight) cheer = home;
            }
            if (pressed)
            {
                usingTriggers = aid.triggerDown;
                voiceKey = usingTriggers ? KeyCode.None : aid.pressed;
            }
            homeStraight = home;
            if(voice.Cheer!=cheer) Sound?.ChangeMode();
            voice.Mode(cheer, Receiving || phase == M_Rules.Section.Fever || (home && cheer));

            cycleAim = !Receiving && aid.center;
            aim = Receiving ? Vector2.zero : Vector2.ClampMagnitude(aid.stick, 1);
            if (!usingTriggers && voiceKey == KeyCode.None) return;
            if (pressed)
            {
                if (voice.State == M_VoiceWordShooter.Phase.Empty) voice.ReloadDown();
                else voice.VoiceDown();
            }
            // 別ボタンの解放や同時押しで発射しない。装填が終わっても押し直すまで収音しない。
            if (usingTriggers ? !aid.triggerHeld : M_RelayInput.Released(voiceKey))
            {
                voice.VoiceUp();
                voice.ReloadUp();
                usingTriggers = false;
                voiceKey = KeyCode.None;
            }
        }

        private void UpdateExchange(float pace, float dt)
        {
            bool wasMoving = Race.Relocating, wasReceiving = Receiving;
            Race.AdvanceReceiver(pace,dt);
            if (!wasMoving && Race.Relocating && Breathing)
            {
                // 深呼吸中でも相方を待たせない。残った体力をそのまま引き継ぐ。
                CancelInput();
                Breathing=false;
                if (presentation) presentation.EndBreath();
            }
            if (wasReceiving || !Receiving) return;
            // 直線に入ったとき、発声中の応援だけは引き継ぐ。野次を応援に変換しない。
            if (Breathing || (!voice.Cheer && (usingTriggers || voiceKey != KeyCode.None))) CancelInput();
            Breathing=false;
            assist.Reset();
            cycleAim=false;
            aim=Vector2.zero;
            if (presentation) presentation.BeginReceive();
            if(!voice.Cheer) Sound?.ChangeMode();
            voice.Mode(true,true);
        }

        private void LateUpdate()
        {
            // 走者の Update で境界を越えたフレームにもカメラを切り替える。距離は二重に進めない。
            if (IsPlaying && Race.Running && !Receiving && Time.deltaTime>0) UpdateExchange(0,0);
            AimCamera();
            DrawHud();
        }

        private void DrawHud()
        {
            for (int i = 0; i < 2; ++i)
                hud[i].Draw(inputs, i != runnerIndex, voice, mic, focused,
                    Time.unscaledTime < warningUntil, this);
        }

        private void AimCamera()
        {
            if (Receiving && presentation)
            {
                presentation.DrawReceive();
                return;
            }
            Transform t = supportCamera.transform;
            Vector3 eye = presentation ? presentation.Eye : t.position;
            if (Breathing && presentation)
            {
                // 深呼吸のカメラワーク中はアシストを停止。復帰アニメーションの終点だけを追従させる。
                Vector3 line = Race.Players[TargetIndex].transform.position + Vector3.up * targetHeight - eye;
                presentation.Draw(line.sqrMagnitude > .001f ? Quaternion.LookRotation(line) : t.rotation);
                return;
            }
            if (!IsPlaying || Time.deltaTime <= 0) return;
            int before=assist.Index;
            var desired = assist.Step(Race.Players, eye, targetHeight, t.rotation, aim, aimDeadZone,
                aimSpeed, invertAimY, cycleAim, aimAssistDelay, aimAssistSpeed, Time.deltaTime);
            if(cycleAim && before!=assist.Index && aim.sqrMagnitude<=aimDeadZone*aimDeadZone)
                Sound?.ChangeMode();
            cycleAim = false;
            if (presentation) presentation.Draw(desired);
            else t.rotation = desired;
        }

        public void PassBaton()
        {
            if (!IsPlaying || lastPass == Time.frameCount) return;
            lastPass = Time.frameCount;
            CancelInput();
            float remaining = stamina.RemainingPercent;
            stamina.RestorePercent(SupportEnergy);
            SupportEnergy = remaining;
            runner.SetEffect(1, 0);
            runnerIndex ^= 1;
            shooter.Clear();
            voice.NewLeg();
            homeStraight = false;
            StartBreath(true);
            Route();
            DrawHud();
            onBatonPassed.Invoke();
        }
        private void StartBreath(bool afterPass=false)
        {
            CancelInput();
            Breathing = true;
            if(presentation) presentation.Begin(afterPass);
            breathStart = Time.time;
            gradeUntil = 0;
        }
        private void Fired(string word, int power)
        {
            if (!IsPlaying || !Race.Running || Breathing) return;
            if(!shooter.Shoot(word, power, supportCamera)) return;
            onWordFired.Invoke(word, power, supportCamera);
            SupportEnergy = Mathf.Max(0, SupportEnergy - M_Rules.VoiceCost(word.Length, power, costPerLetter, loudVoiceCost));
            if (SupportEnergy <= 0 && !Receiving && !Race.Relocating) StartBreath();
        }
        public void Hit(M_TrackRunner who, bool cheer, bool fromCom = false)
        {
            bool friend = who == runner;
            notice = (fromCom ? "COMの野次！  " : friend == cheer ? "" : "誤射！  ") + (friend ? "味方" : who.name) +
                (cheer ? " が加速！" : " が減速！");
            noticeUntil = Time.time + 1;
            onHit.Invoke();
        }
        private void SaveConfirmKeys()
        {
            // 参加時に学習した実機の × をリザルトにも引き継ぐ。
            for(int i=0;i<2;i++)
            {
                var seat=inputs.Seats[i];
                M_Flow.Confirm[i]=seat.Id>0 && seat.Cross>=0 ?
                    M_RelayInput.Button(seat.Id,seat.Cross) : KeyCode.None;
            }
        }
        public void Finish()
        {
            SaveConfirmKeys();
            Sound?.Finish(Race.Rank);
            CancelInput(); shooter.Clear(); onFinish.Invoke();
        }
    }
}
