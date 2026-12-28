using UnityEngine;
using UnityEngine.UI;

namespace MasterRelay
{
    // 各プレイヤー専用の Overlay。分割時はその人の画面内だけに表示。
    internal sealed class M_RelayHud
    {
        private static readonly Color Ink = new Color32(10, 25, 44, 228);
        private static readonly Color Pale = new Color32(207, 224, 245, 255);
        private readonly Canvas canvas;
        private readonly RectTransform pane, lobby, sight, status, line;
        private readonly Text role, heading, hint, keys, word, meter, last;
        private readonly Font font;
        private readonly int player;
        private readonly Color tint;
        private readonly RectTransform breathRoot;
        private readonly RawImage arc, marker, promptArt;
        private readonly Text message, count, alert, energyValue;
        private readonly RectTransform energyBar, energyFill, alertBox;
        private readonly Image sightArt;
        private int shots;
        private float flashUntil;

        public static Font MakeFont()
        {
            var f = Font.CreateDynamicFontFromOSFont(new[] {
                "Hiragino Sans", "Hiragino Kaku Gothic ProN", "ヒラギノ角ゴシック",
                "Yu Gothic", "Meiryo", "Arial Unicode MS", "Arial" }, 34);
            if (!f) return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            f.hideFlags = HideFlags.DontSave;
            return f;
        }

        public M_RelayHud(Transform parent, int index, Font hudFont)
        {
            player = index;
            font = hudFont;
            tint = index == 0 ? new Color32(88, 246, 207, 255) : new Color32(255, 192, 94, 255);
            var go = new GameObject((index + 1) + "P HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            // Overlay は各シーンのルートに配置する。
            if (go.scene != parent.gameObject.scene)
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, parent.gameObject.scene);
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60 + index;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1360, 770);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            pane = Node(go.transform, "View", .5f, .5f, 0, 0, 0, 0);
            var plate = Panel(pane, "Player", 0, 1, 151, -49, 262, 58, Ink);
            Panel(plate, "Stripe", 0, .5f, 3, 0, 6, 58, tint);
            role = Label(plate, 0, 0, 242, 44, 26, tint);
            var strip = Panel(pane, "Controls", .5f, 0, 0, 43, 622, 48, Ink);
            keys = Label(strip, 0, 0, 604, 42, 20, Color.white);
            status = Panel(pane, "Voice", .5f, 0, 0, 136, 622, 124, Ink);
            word = Label(status, -70, 31, 442, 40, 25, Color.white, TextAnchor.MiddleLeft);
            meter = Label(status, 222, 31, 132, 40, 22, tint, TextAnchor.MiddleRight);
            var track = Panel(status, "Power", .5f, .5f, 0, -1, 582, 8, new Color32(65, 85, 110, 255));
            line = Panel(track, "Fill", 0, .5f, 0, 0, 0, 8, tint);
            line.pivot = new Vector2(0, .5f);
            last = Label(status, 0, -32, 582, 38, 19, Pale, TextAnchor.MiddleLeft);
            sight = Node(pane, "Aim", .5f, .5f, 0, 0, 42, 42);
            for (int side = -1; side <= 1; side += 2)
            {
                Panel(sight, "Outline", .5f, .5f, 14 * side, 0, 16, 6, Ink);
                Panel(sight, "Outline", .5f, .5f, 0, 14 * side, 6, 16, Ink);
                Panel(sight, "Reticle", .5f, .5f, 14 * side, 0, 12, 3, Color.white);
                Panel(sight, "Reticle", .5f, .5f, 0, 14 * side, 3, 12, Color.white);
            }
            Panel(sight, "Center", .5f, .5f, 0, 0, 4, 4, tint);
            sightArt = Panel(sight, "Snyper", .5f,.5f,0,0,75,80,Color.white).GetComponent<Image>();
            sightArt.enabled = false;
            breathRoot = Node(pane,"Breath",.5f,0,0,0,0,0);
            arc = Artwork("Gauge");
            marker = Artwork("Timing");
            promptArt = Artwork("Grade");
            var strip2 = Panel(pane,"Race State",.5f,1,0,-110,602,43,Ink);
            message = Label(strip2,0,0,580,38,20,Pale);
            energyBar=Panel(pane,"Support Stamina",1,1,-186,-49,332,58,Ink);
            energyValue=Label(energyBar,-102,0,114,42,20,Color.white);
            var bar=Panel(energyBar,"Track",.5f,.5f,52,0,202,24,new Color32(56,77,92,255));
            energyFill=Panel(bar,"Fill",0,.5f,0,0,202,24,tint);
            energyFill.pivot=new Vector2(0,.5f);
            alertBox=Panel(pane,"Baton and incoming",.5f,1,0,-170,608,58,new Color32(95,34,28,240));
            alert=Label(alertBox,0,0,592,50,24,new Color32(255,240,166,255));
            count = Label(pane,0,0,310,140,86,Color.white);
            count.gameObject.AddComponent<Shadow>();
            lobby = Panel(pane, "Join", .5f, .5f, 0, 0, 590, 204, Ink);
            Panel(lobby, "Accent", .5f, 1, 0, -3, 590, 6, tint);
            heading = Label(lobby, 0, 39, 560, 58, 33, tint);
            hint = Label(lobby, 0, -33, 560, 74, 21, Color.white);
        }

        private RawImage Artwork(string name)
        {
            var rect = Node(breathRoot, name, .5f,.5f,0,0,0,0);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            var img = rect.gameObject.AddComponent<RawImage>();
            img.raycastTarget = false;
            return img;
        }
        private void Breath(M_LocalRelayManager g, bool active)
        {
            if (breathRoot.gameObject.activeSelf != active) breathRoot.gameObject.SetActive(active);
            if (!active || g.breathArt == null || g.breathArt.Length < 7) return;
            float w = Mathf.Min(pane.rect.width, pane.rect.height * 1.95f);
            float h = w * 9f / 16f;
            breathRoot.sizeDelta = new Vector2(w,h);
            breathRoot.anchoredPosition = new Vector2(0,h*.5f);
            arc.color=marker.color=promptArt.color=new Color(1,1,1,g.GaugeOpacity);
            arc.texture = g.breathArt[1];
            marker.texture = g.breathArt[0];
            promptArt.texture = g.breathArt[g.BreathGrade < 0 ? 2 : g.BreathGrade];
            float dx = g.Marker * .35f;
            marker.rectTransform.anchoredPosition = new Vector2(dx*w, -dx*dx*.30f*w);
        }
        public void Dispose() { if (canvas) Object.Destroy(canvas.gameObject); }
        public void Show(bool show) { if (canvas) canvas.enabled = show; }
        public void Route(int output, bool dual, bool support)
        {
            canvas.targetDisplay = dual ? output : 0;
            pane.anchorMin = new Vector2(dual ? 0 : .5f * output, 0);
            pane.anchorMax = new Vector2(dual ? 1 : .5f * (output + 1), 1);
            pane.offsetMin = pane.offsetMax = Vector2.zero;
            role.text = (player + 1) + (support ? "P    /    野次・応援" : "P    /    走者");
            status.gameObject.SetActive(support);
        }

        public void Draw(M_RelayInput input, bool support, M_VoiceWordShooter voice, MicrophoneTester mic,
            bool focus, bool tie, M_LocalRelayManager game)
        {
            var pair = input.Seats;
            var seat = pair[player];
            bool waiting = !pair.Ready || !focus;
            if (lobby.gameObject.activeSelf != waiting) lobby.gameObject.SetActive(waiting);
            energyBar.gameObject.SetActive(!waiting && support);
            if(!waiting && support)
            {
                energyValue.text="体力  "+Mathf.CeilToInt(game.SupportEnergy);
                energyFill.sizeDelta=new Vector2(2.02f*game.SupportEnergy,24);
                energyFill.GetComponent<Image>().color=game.SupportEnergy<=25?new Color32(255,105,82,255):tint;
            }
            string baton = seat.Keyboard ? (player==0?"F":"Enter") : "B / ○";
            string cue=waiting?"":game.Race.ExchangeHint(support,baton);
            if(!waiting && !support && cue.Length==0) cue=game.Shooter.Alert;
            alertBox.gameObject.SetActive(cue.Length>0);
            alert.text=cue;
            bool breath = !waiting && support && game.Breathing;
            Breath(game, breath && game.InMinigame);
            keys.transform.parent.gameObject.SetActive(!breath);
            bool aiming = support && !waiting && game.Race.Running && !breath;
            if (aiming && game.reticle && !sightArt.enabled)
            {
                sightArt.sprite = game.reticle;
                sightArt.enabled = true;
                for (int n=0; n<sight.childCount; n++)
                    if (sight.GetChild(n) != sightArt.transform) sight.GetChild(n).gameObject.SetActive(false);
            }
            count.text = support && !waiting ? game.Countdown : "";
            if (message.transform.parent.gameObject.activeSelf == waiting)
                message.transform.parent.gameObject.SetActive(!waiting);
            if (!waiting)
            {
                string progress = $"  {game.Race.Lap} / {game.Race.Laps} 周";
                message.text = support ?
                    (breath ? "深呼吸" : voice.Cheer ? "応援  /  味方" :
                        (voice.IsFever ? "FEVER" : "野次") + "  /  " + game.Race.Players[game.TargetIndex].name)
                    + "      " + progress :
                    ($"レーン {game.runner.CurrentLane}  "+(game.runner.Following?"隣のレーンで追い抜こう":game.runner.Multiplier>1?"加速中":game.runner.Multiplier<1?"減速中":"")) + "     " +
                    $" {game.Race.Rank} 位     {progress}     {game.Race.Seconds:0.0} s";
            }
            if (sight.gameObject.activeSelf != aiming) sight.gameObject.SetActive(aiming);
            if (waiting)
            {
                if (status.gameObject.activeSelf) status.gameObject.SetActive(false);
                heading.text = !focus ? "ゲーム画面をクリック" :
                    seat.Ready ? "準備 OK" :
                    seat.Vacant ? (pair.Next == player ? "A / × を押して参加" : "1P の参加を待っています") :
                    seat.Action < 0 ? "B / ○ を押してください" : seat.Heckle<0 ? "Y / △ を押してください" : "X / □ を押してください";
                hint.text = tie ? "同時に参加がありました。\n1台ずつ × を押し直してください。" :
                    seat.Ready ? (seat.Keyboard ? "キーボード" : "PAD " + seat.Id) + "  /  相手の準備を待っています" :
                    "接続中のパッド  " + input.Devices + " 台\nEnter で空いている席をキーボードに割り当て";
                keys.text = "Backspace   参加をリセット      Tab   画面を交換";
                return;
            }

            bool kb = seat.Keyboard;
            bool cheer=voice.Cheer && !breath;
            string action = kb ? (cheer ? (player==0?"Q":"R") : (player == 0 ? "E" : "Space")) : (cheer?"A / ×":"Y / △");
            string move = kb ? (player == 0 ? "WASD" : "矢印") : "左スティック";
            if (!support)
            {
                keys.text = (kb ? (player == 0 ? "A / D  レーン     W / S  加速・減速" : "← / →  レーン     ↑ / ↓  加速・減速") :
                    "左スティック     左右でレーン変更    上下で加速・減速");
                return;
            }
            if (breath || !game.Race.Running)
            {
                status.gameObject.SetActive(false);
                if(breath)
                    message.text=game.GoingInfield ? "コース内側へ移動中" :
                        game.InMinigame ? "深呼吸    中央で " + action + "    体力 " + game.readyAbove + " 超で復帰" : "呼吸が整った！";
                else keys.text = "スタートを待っています";
                return;
            }
            if (!status.gameObject.activeSelf) status.gameObject.SetActive(true);
            if (shots != voice.Shots) { shots = voice.Shots; flashUntil = Time.unscaledTime + .8f; }
            bool fired = Time.unscaledTime < flashUntil;
            string reload = action;
            string center = kb ? (player == 0 ? "C" : "/") : "X / □";
            string prompt;
            switch (voice.State)
            {
                case M_VoiceWordShooter.Phase.Listening: prompt = "発声中   離すと発射"; break;
                case M_VoiceWordShooter.Phase.Empty: prompt = reload + "   長押しでリロード"; break;
                default: prompt = action + "   長押しで発声・離すと発射"; break;
            }
            if(voice.Hint.Length>0) prompt=voice.Hint;
            keys.text = move + "   照準      " + center + (voice.Cheer ? "   追尾      " : "   相手切替      ") + prompt;
            word.text = (!game.Shooter.Ready ? "Tools > Master > 4 で TextGP を設定" :
                voice.NextWord.Length==0 ? "Voice の単語設定を確認" :
                !mic.IsReceiving ? "マイク未接続   M で再試行" :
                (voice.Cheer ? "応援    " : voice.IsFever ? "FEVER    " : "") +
                (voice.State == M_VoiceWordShooter.Phase.Empty ? "未装填" : voice.LoadedWord));
            bool empty = voice.State == M_VoiceWordShooter.Phase.Empty;
            meter.text = empty ? $"装填  {voice.ReloadProgress:P0}" : "威力  " + voice.Power;
            line.sizeDelta = new Vector2(582f * (empty ? voice.ReloadProgress : voice.Power*.01f), 8);
            last.color = fired ? tint : Pale;
            last.text = game.Feedback.Length > 0 ? game.Feedback : "NEXT   " + voice.NextWord + (shots == 0 ? "" :
                "       発射  #" + shots + "    " + voice.LastWord + "   /   " + voice.LastPower);
        }

        private static RectTransform Node(Transform parent, string name, float ax, float ay, float x, float y, float w, float h)
        {
            RectTransform r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = new Vector2(ax, ay);
            r.sizeDelta = new Vector2(w, h);
            r.anchoredPosition = new Vector2(x, y);
            return r;
        }
        private static RectTransform Panel(Transform parent, string name, float ax, float ay,
            float x, float y, float w, float h, Color color)
        {
            var r = Node(parent, name, ax, ay, x, y, w, h);
            var img = r.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return r;
        }
        private Text Label(Transform parent, float x, float y, float w, float h,
            int size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var t = Node(parent, "Label", .5f, .5f, x, y, w, h).gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 13;
            t.resizeTextMaxSize = size;
            t.supportRichText = false;
            t.raycastTarget = false;
            return t;
        }
    }
}
