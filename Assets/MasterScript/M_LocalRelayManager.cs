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
        [Tooltip("入力を離してから自動追尾に戻るまで。0 なら × でのみ戻す")]
        [Min(0)] public float followDelay = 1.2f;
        [Header("Display / Controls")]
        public bool forceSplitScreen;
        [Tooltip("動作確認用。T でリザルトへスキップ")]
        public bool allowTestSkip = true;
        public string Countdown { get; set; } = "";
        public Font HudFont => hudFont;
        public float SupportEnergy { get; private set; } = 100;
        public bool Breathing { get; private set; }
        public float Marker => Mathf.PingPong((Time.time - breathStart) * 4f / Mathf.Max(.5f,breathCycle),2f)-1f;
        public int BreathGrade => Time.time < gradeUntil ? grade : -1;
        public string Feedback => Time.time < noticeUntil ? notice : "";
        public M_RaceManager Race { get; private set; }
        public int TargetIndex { get; private set; } = 1;
        private int grade;
        private float breathStart, gradeUntil, noticeUntil;
        private string notice;
        private M_BallShooter shooter;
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
        private MicrophoneTester mic;
        private int runnerIndex, lastPass = -1;
        private float lastLook, warningUntil, oldScale;
        private bool dual, swapped, paused, initialized, wasHeld, wasReload, focused = true;
        private bool blocked, oldBackground;
#if !UNITY_EDITOR
        private bool activating;
#endif
        private Vector2 aim;
        private Quaternion freeView;
        private bool manualView;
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
            swapped = M_Flow.Swapped;
            forceSplitScreen |= M_Flow.ForceSplit;
            if (M_Flow.Keyboard) inputs.Seats.FillKeyboard();
            M_Flow.Keyboard = false;
            oldBackground = Application.runInBackground;
            Application.runInBackground = true;
            hudFont = M_RelayHud.MakeFont();
            for (int i = 0; i < 2; i++) hud[i] = new M_RelayHud(transform, i, hudFont);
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
            if (wait) { CancelInput(); oldScale = Time.timeScale; Time.timeScale = 0; }
            else { Time.timeScale = oldScale; blocked = true; }
            paused = wait;
        }
        private void CancelInput()
        {
            if (voice) { voice.CancelVoice(); voice.ReloadUp(); }
            if (driver) driver.Drive = Vector2.zero;
            blocked = true;
            wasHeld = wasReload = false;
            aim = Vector2.zero;
        }

        private void RefreshDisplays()
        {
#if !UNITY_EDITOR
            if (activating) return;
#endif
            dual = false;
#if !UNITY_EDITOR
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
            if (inputs.SplitPressed) { M_Flow.ForceSplit = forceSplitScreen = !forceSplitScreen; RefreshDisplays(); }
            if (inputs.MicPressed) { CancelInput(); mic.StartMic(); }
            if (inputs.ResetPressed) { inputs.Seats.Reset(); warningUntil = 0; Wait(true); return; }
            if (!focused) return;
            bool readyBefore = inputs.Seats.Ready;
            inputs.Poll();
            if (inputs.DeviceLost) CancelInput();
            if (inputs.Seats.Simultaneous) warningUntil = Time.unscaledTime + 1.5f;
            Wait(!inputs.Seats.Ready);
            if (!IsPlaying || Time.timeScale <= 0 || !Race.Running) return;
            M_Rules.Section phase = Race.Section;
            bool cheer = phase == M_Rules.Section.Cheer;
            if (voice.Cheer != cheer)
            {
                CancelInput();
                manualView = false;
            }
            voice.Mode(cheer, phase != M_Rules.Section.Heckle);
            if (Breathing && SupportEnergy > readyAbove && grade != 6 && gradeUntil > 0 && Time.time >= gradeUntil)
            {
                Breathing = false; blocked = true; manualView = false;
            }

            M_RelayInput.Frame run = inputs.Read(runnerIndex);
            M_RelayInput.Frame aid = inputs.Read(1 - runnerIndex);
            driver.Drive = new Vector2(run.stick.x, invertDriveY ? -run.stick.y : run.stick.y);
            // 参加・交代・切断時の押しっぱなしを、次の役割に持ち越さない。
            if (blocked)
            {
                blocked = aid.held || aid.reload;
                if (blocked || !readyBefore) return;
            }
            if (Breathing)
            {
                if (aid.press && Time.time >= gradeUntil)
                {
                    int gain = M_Rules.Score(Marker);
                    grade = gain == 25 ? 3 : gain == 20 ? 4 : gain == 15 ? 5 : 6;
                    gradeUntil = Time.time + .38f;
                    SupportEnergy = Mathf.Min(100, SupportEnergy + gain);
                    onBreath.Invoke(gain);
                }
                return;
            }
            aim = Vector2.ClampMagnitude(aid.stick, 1);
            if (aid.center)
            {
                if (!voice.Cheer) TargetIndex = TargetIndex % (Race.Players.Length - 1) + 1;
                manualView = false; aim = Vector2.zero;
            }
            if (aid.press) voice.VoiceDown();
            if (aid.release || (wasHeld && !aid.held)) voice.VoiceUp();
            wasHeld = aid.held;
            if (aid.reload && voice.State == M_VoiceWordShooter.Phase.Empty) voice.ReloadDown();
            else if (wasReload) voice.ReloadUp();
            wasReload = aid.reload;
        }

        private void LateUpdate()
        {
            AimCamera();
            for (int i = 0; i < 2; ++i)
                hud[i].Draw(inputs, i != runnerIndex, voice, mic, focused,
                    Time.unscaledTime < warningUntil, this);
        }

        private void AimCamera()
        {
            Transform t = supportCamera.transform;
            var look = voice.Cheer ? runner : Race.Players[TargetIndex];
            Vector3 line = look.transform.position + Vector3.up * targetHeight - t.position;
            if (Breathing)
            {
                t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.Euler(72,t.eulerAngles.y,0),260 * Time.deltaTime);
                return;
            }
            if (line.sqrMagnitude < .001f) return;
            Quaternion follow = Quaternion.LookRotation(line);
            if (aim.sqrMagnitude > .001f && IsPlaying)
            {
                Vector3 e = manualView ? freeView.eulerAngles : follow.eulerAngles;
                float d = aimSpeed * Time.deltaTime;
                float pitch = Mathf.DeltaAngle(0, e.x) + aim.y * d * (invertAimY ? 1 : -1);
                freeView = Quaternion.Euler(Mathf.Clamp(pitch, -80, 80), e.y + aim.x * d, 0);
                manualView = true;
                lastLook = Time.time;
            }
            else if (manualView && followDelay > 0 && Time.time - lastLook > followDelay &&
                voice.State != M_VoiceWordShooter.Phase.Listening && voice.State != M_VoiceWordShooter.Phase.Armed)
            {
                freeView = Quaternion.RotateTowards(freeView, follow, 120f * Time.deltaTime);
                if (Quaternion.Angle(freeView, follow) < .1f) manualView = false;
            }
            t.rotation = manualView ? freeView : follow;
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
            manualView = false;
            StartBreath();
            Route();
            onBatonPassed.Invoke();
        }
        private void StartBreath()
        {
            CancelInput();
            Breathing = true;
            breathStart = Time.time;
            gradeUntil = 0;
            manualView = false;
        }
        private void Fired(string word, int power)
        {
            if (!IsPlaying || !Race.Running || Breathing) return;
            shooter.Shoot(word, power, supportCamera);
            onWordFired.Invoke(word, power, supportCamera);
            SupportEnergy = Mathf.Max(0, SupportEnergy - M_Rules.VoiceCost(word.Length, power, costPerLetter, loudVoiceCost));
            if (SupportEnergy <= 0) StartBreath();
        }
        public void Hit(M_TrackRunner who, bool cheer)
        {
            notice = cheer ? "応援成功   加速！" : who.name + " に命中   減速！";
            noticeUntil = Time.time + 1;
            onHit.Invoke();
        }
        public void Finish()
        {
            CancelInput(); shooter.Clear(); onFinish.Invoke();
        }
    }
}
