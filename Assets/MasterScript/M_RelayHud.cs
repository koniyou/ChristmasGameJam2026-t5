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
        private readonly RectTransform pane, lobby, sight, status, plate, strip, raceInfo;
        private readonly Text role, heading, hint, keys;
        private readonly Font font;
        private readonly int player;
        private readonly Color tint;
        private readonly RectTransform breathRoot;
        private readonly RawImage arc, marker, promptArt;
        private readonly Text message, count, alert, energyValue;
        private readonly RectTransform energyBar, energyFill, alertBox;
        private readonly WordPanel heckle, cheer;
        private readonly Image energyColor;
        private readonly Image sightArt;
        private static readonly Color Red = new Color32(255, 115, 91, 255);
        private static readonly Color Green = new Color32(78, 240, 193, 255);
        private static readonly Color Navy = new Color32(9, 22, 41, 248);
        private static readonly Color Muted = new Color32(70, 91, 113, 255);
        private Vector2 cachedSize;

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
            plate = Panel(pane, "Player", 0, 1, 151, -49, 262, 58, Ink);
            Panel(plate, "Stripe", 0, .5f, 3, 0, 6, 58, tint);
            role = Label(plate, 0, 0, 242, 44, 26, tint);
            strip = Panel(pane, "Controls", .5f, 0, 0, 43, 622, 48, Ink);
            keys = Label(strip, 0, 0, 604, 42, 20, Color.white);
            // 発声UIの中央は一人称のメガホンのために空けておく。
            status = Node(pane, "Voice", .5f, .5f, 0, 0, 0, 0);
            status.anchorMin = Vector2.zero;
            status.anchorMax = Vector2.one;
            heckle = new WordPanel(this, false);
            cheer = new WordPanel(this, true);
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
            sightArt.preserveAspect = true;
            sightArt.enabled = false;
            breathRoot = Node(pane,"Breath",.5f,0,0,0,0,0);
            arc = Artwork("Gauge");
            marker = Artwork("Timing");
            promptArt = Artwork("Grade");
            raceInfo = Panel(pane,"Race State",.5f,1,0,-110,602,43,Ink);
            message = Label(raceInfo,0,0,580,38,20,Pale);
            energyBar = Node(pane, "Support Stamina", 0, 0, 50, 32, 54, 540);
            energyBar.pivot = new Vector2(.5f,0);
            Shape(energyBar, Navy, Muted, 16, 2);
            var title = Label(energyBar,0,245,48,26,18,Pale);
            title.text = "体力";
            energyValue = Label(energyBar,0,215,50,32,23,Color.white);
            var bar = Panel(energyBar, "Track", .5f, 0, 0, 12, 30, 448, Muted);
            bar.pivot = new Vector2(.5f, 0);
            energyFill = Panel(bar, "Fill", .5f, 0, 0, 0, 30, 448, Green);
            energyFill.pivot = new Vector2(.5f, 0);
            energyColor = energyFill.GetComponent<Image>();
            for (int tick = 1; tick < 10; tick++)
                Panel(bar, "Tick", .5f, tick / 10f, 0, 0, 30, 3, Navy);
            alertBox=Panel(pane,"Baton and incoming",.5f,1,0,-170,608,58,new Color32(95,34,28,240));
            alert=Label(alertBox,0,0,592,50,24,new Color32(255,240,166,255));
            count = Label(pane,0,0,310,140,86,Color.white);
            count.gameObject.AddComponent<Shadow>();
            lobby = Panel(pane, "Join", .5f, .5f, 0, 0, 590, 204, Ink);
            Panel(lobby, "Accent", .5f, 1, 0, -3, 590, 6, tint);
            heading = Label(lobby, 0, 39, 560, 58, 33, tint);
            hint = Label(lobby, 0, -33, 560, 74, 21, Color.white);
        }

        private static M_HudPlate Shape(RectTransform r, Color fill, Color rim, float radius, float border)
        {
            var graphic = r.gameObject.AddComponent<M_HudPlate>();
            graphic.Setup(fill, rim, radius, border);
            return graphic;
        }

        // 横幅の狭い左右分割時も、各自の画面内で左ゲージ・両手元・中央の空きを確保。
        private void FitSupport()
        {
            Vector2 size = pane.rect.size;
            if (size == cachedSize || size.x < 1 || size.y < 1) return;
            cachedSize = size;
            float w = size.x, h = size.y;
            float sx = Mathf.Clamp(w / 1360f, .66f, 1.15f);
            float sy = Mathf.Clamp(h / 770f, .75f, 1.20f);
            energyBar.localScale = new Vector3(sx, sy, 1);
            energyBar.anchoredPosition = new Vector2(48 * sx, 32 * sy);
            float scale = Mathf.Min(sx, sy);
            float offset = Mathf.Max(112 * sx + 120 * scale, w * .20f);
            heckle.Place(offset, scale, sy);
            cheer.Place(offset, scale, sy);
            float diameter = Mathf.Clamp(Mathf.Min(w * .13f, h * .21f), 84f, 168f);
            sightArt.rectTransform.sizeDelta = new Vector2(diameter, diameter);
        }

        private sealed class WordPanel
        {
            private readonly RectTransform root, fill;
            private readonly M_HudPlate face, badge;
            private readonly Text type, current, next, nextTitle, button;
            private readonly Color accent;
            private readonly string title;
            private readonly bool isCheer;
            private readonly float side;

            public WordPanel(M_RelayHud hud, bool isCheer)
            {
                this.isCheer = isCheer;
                side = isCheer ? -1 : 1;
                accent = isCheer ? Green : Red;
                title = isCheer ? "応援" : "野次";
                root = Node(hud.status, title, isCheer ? 1 : 0, 0, 0, 0, 240, 114);
                face = Shape(root, Navy, accent, 16, 3);
                type = hud.Label(root, -side * 12, 33, 182, 26, 19, accent);
                current = hud.Label(root, 0, -4, 222, 49, 32, Color.white);
                var bar = Panel(root,"Power",.5f,.5f,0,-36,206,7,Muted);
                fill = Panel(bar,"Fill",0,.5f,0,0,0,7,accent);
                fill.pivot = new Vector2(0,.5f);

                var preview = Node(root, "Next", .5f,.5f,-42 * side,-83,204,68);
                Shape(preview, Ink, Muted, 12, 2);
                nextTitle = hud.Label(preview,0,15,184,24,16,accent);
                next = hud.Label(preview,0,-12,188,33,23,Color.white);

                var key = Node(root,"Button",.5f,.5f,116 * side,54,78,78);
                badge = Shape(key, Navy, accent, 39, 4);
                button = hud.Label(key,0,0,67,48,29,Color.white);
                button.horizontalOverflow = HorizontalWrapMode.Wrap;
                button.verticalOverflow = VerticalWrapMode.Truncate;
            }

            public void Place(float offset, float scale, float heightScale)
            {
                root.anchoredPosition = new Vector2(side * offset, 32 * heightScale + 117 * scale);
                root.localScale = new Vector3(scale,scale,1);
            }

            public void DrawRunUp(M_RunUp run,string key)
            {
                type.text="助走速度";
                current.text=$"{run.Speed:0.0} m/s";
                nextTitle.text="目標速度";
                next.text=$"{run.Pace:0.0} m/s";
                button.text=key;
                button.fontSize=button.resizeTextMaxSize=21;
                button.color=Color.white;
                badge.color=Navy;
                face.SetRim(accent);
                fill.sizeDelta=new Vector2(206*Mathf.Clamp01(run.Speed/14f),7);
            }

            public void Draw(M_VoiceWordShooter voice, string key, bool auto, bool pad)
            {
                nextTitle.text = "次の" + title;
                bool selected = voice.Cheer == isCheer;
                bool empty = voice.State == M_VoiceWordShooter.Phase.Empty && !auto;
                bool speaking = selected && voice.State == M_VoiceWordShooter.Phase.Listening;
                bool loading = selected && empty && voice.ReloadProgress > 0;
                float amount = speaking ? voice.Power * .01f : loading ? voice.ReloadProgress : 0;
                button.text = key;
                button.fontSize = button.resizeTextMaxSize = key.Length > 1 ? 19 : 30;
                bool active = speaking || loading || (pad && selected);
                badge.color = active ? accent : Navy;
                button.color = active ? Navy : Color.white;
                face.SetRim(active ? Color.white : pad ? Muted : accent);
                type.text = title + (speaking ? "    威力 " + voice.Power :
                    loading ? $"    装填 {voice.ReloadProgress:P0}" :
                    pad ? (selected ? "    選択中" : "    選択") + (auto ? "・自動" : "") :
                    auto ? "    自動装填" : empty ? "" : "    長押しで発声");
                string word = voice.Word(isCheer);
                current.text = word.Length == 0 ? "設定なし" : empty ? (pad ? "L2 / R2 で装填" : "長押しで装填") : word;
                next.text = empty ? word : voice.Preview(isCheer);
                fill.sizeDelta = new Vector2(206 * Mathf.Clamp01(amount), 7);
            }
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
            status.gameObject.SetActive(false);
            cachedSize = Vector2.zero;
        }

        public void Draw(M_RelayInput input, bool support, M_VoiceWordShooter voice, MicrophoneTester mic,
            bool focus, bool tie, M_LocalRelayManager game)
        {
            var pair = input.Seats;
            var seat = pair[player];
            bool waiting = !pair.Ready || !focus;
            if (lobby.gameObject.activeSelf != waiting) lobby.gameObject.SetActive(waiting);
            bool breath = !waiting && support && game.Breathing;
            bool aiming = support && !waiting && game.Race.Running && !breath;
            plate.gameObject.SetActive(!aiming);
            strip.gameObject.SetActive(!aiming && !breath);
            status.gameObject.SetActive(aiming);
            energyBar.gameObject.SetActive(!waiting && support);
            if (!waiting && support)
            {
                FitSupport();
                energyValue.text = Mathf.CeilToInt(game.SupportEnergy).ToString();
                energyFill.sizeDelta = new Vector2(30, 448f * Mathf.Clamp01(game.SupportEnergy * .01f));
                energyColor.color = game.SupportEnergy <= 25 ? Red : Green;
            }
            raceInfo.anchoredPosition = new Vector2(0, aiming ? -38 : -110);
            alertBox.anchoredPosition = new Vector2(0, aiming ? -100 : -170);
            string baton = seat.Keyboard ? (player==0?"F":"Enter") : "×";
            string cue=waiting?"":game.Race.ExchangeHint(support,baton);
            if(!waiting && !support && cue.Length==0) cue=game.Shooter.Alert;
            alertBox.gameObject.SetActive(cue.Length>0);
            alert.text=cue;
            Breath(game, breath && game.InMinigame);
            if (aiming && game.reticle && sightArt.sprite != game.reticle)
            {
                sightArt.sprite = game.reticle;
                sightArt.enabled = true;
                for (int n=0; n<sight.childCount; n++)
                    if (sight.GetChild(n) != sightArt.transform) sight.GetChild(n).gameObject.SetActive(false);
            }
            count.text = support && !waiting ? game.Countdown : "";
            raceInfo.gameObject.SetActive(!waiting);
            if (!waiting && !aiming)
            {
                string progress = $"  {game.Race.Lap} / {game.Race.Laps} 周";
                message.text = support ? progress :
                    ($"レーン {game.runner.CurrentLane}  "+(game.runner.FixedLane!=0?"":game.runner.Following?"隣のレーンで追い抜こう":game.runner.Multiplier>1?"加速中":game.runner.Multiplier<1?"減速中":"")) + "     " +
                    $" {game.Race.Rank} 位     {progress}     {game.Race.Seconds:0.0} s";
            }
            bool showSight=aiming && !game.Receiving;
            if (sight.gameObject.activeSelf != showSight) sight.gameObject.SetActive(showSight);
            if (waiting)
            {
                heading.text = !focus ? "ゲーム画面をクリック" :
                    seat.Ready ? "準備 OK" :
                    seat.Vacant ? (pair.Next == player ? "× を押して参加" : "1P の参加を待っています") :
                    seat.Circle < 0 ? "○ を押してください" : seat.Triangle < 0 ? "△ を押してください" :
                    seat.Square < 0 ? "□ を押してください" : seat.Pad.Prompt;
                hint.text = tie ? "同時に参加がありました。\n1台ずつ × を押し直してください。" :
                    seat.Ready ? (seat.Keyboard ? "キーボード" : "PAD " + seat.Id) + "  /  相手の準備を待っています" :
                    seat.Square >= 0 ? "初回のパッド設定   スティックは中央のまま\n表示されたキーだけを押して離してください" :
                    "接続中のパッド  " + input.Devices + " 台\nEnter で空いている席をキーボードに割り当て";
                keys.text = "Backspace  参加リセット     F3  パッド再設定     Tab  画面交換";
                return;
            }

            bool kb = seat.Keyboard;
            string heckleKey = kb ? (player == 0 ? "E" : "Space") : "□";
            string cheerKey = kb ? (player == 0 ? "Q" : "R") : "○";
            string move = kb ? (player == 0 ? "WASD" : "矢印") : "左スティック";
            if (!support)
            {
                if (game.runner.FixedLane!=0)
                {
                    keys.text=(kb ? (player==0 ? "W / S" : "↑ / ↓") : "左スティック上下")+"  加速・減速    "+baton+"  バトン";
                    return;
                }
                keys.text = (kb ? (player == 0 ? "A / D  レーン     W / S  加速・減速" : "← / →  レーン     ↑ / ↓  加速・減速") :
                    "左スティック     左右でレーン変更    上下で加速・減速");
                return;
            }
            if (breath || !game.Race.Running)
            {
                if(breath)
                    message.text=game.GoingInfield ? "コース内側へ移動中" :
                        game.InMinigame ? "深呼吸    中央で " + (kb ? heckleKey : "△") + "    体力 " + game.readyAbove + " 超で復帰" : "呼吸が整った！";
                else keys.text = "スタートを待っています";
                return;
            }
            if (game.Receiving)
            {
                string trigger=kb ? cheerKey : "L2 / R2";
                heckle.DrawRunUp(game.Race.Approach,kb && player==0 ? "W/S" : "↑↓");
                cheer.Draw(voice,trigger,true,false);
                string action=game.SupportEnergy<=0 ? "体力切れ    受け渡しは可能" :
                    !game.Shooter.Ready ? "TextGP 未設定" : !mic.IsReceiving ? "マイク未接続   M で再試行" :
                    voice.Hint.Length>0 ? voice.Hint :
                    voice.State==M_VoiceWordShooter.Phase.Listening ? "離して応援" : trigger + " 長押しで応援";
                message.text=$"{player+1}P    受け取り    味方のみ    {action}";
                return;
            }
            bool fever = game.Race.Section == M_Rules.Section.Fever;
            bool home = game.Race.Section == M_Rules.Section.Cheer;
            heckle.Draw(voice, heckleKey, fever, !kb);
            cheer.Draw(voice, cheerKey, fever || home, !kb);
            string target = game.TargetIndex == 0 ? "味方" : game.Race.Players[game.TargetIndex].name;
            string center = kb ? (player == 0 ? "C" : "/") : "△";
            string info = game.Race.Relocating && game.SupportEnergy<=0 ? "体力切れ    受け渡しは可能" :
                !game.Shooter.Ready ? "Tools > Master > 4 で TextGP を設定" :
                !mic.IsReceiving ? "マイク未接続   M で再試行" :
                voice.Hint.Length > 0 ? voice.Hint :
                game.Feedback.Length > 0 ? game.Feedback :
                voice.State == M_VoiceWordShooter.Phase.Listening ? "発声中   離すと発射" :
                voice.State == M_VoiceWordShooter.Phase.Empty ?
                    (kb ? (home ? "野次は長押しで装填   応援は自動" : "長押しで装填") : "L2 / R2 長押しで装填") :
                !kb ? (fever ? "FEVER    " : "") + "L2 / R2 長押しで発声   左スティック・十字 照準   △ 切替" :
                (fever ? "FEVER   " : "") + move + "  照準    " + center + "  切替";
            message.text = $"{player + 1}P    {game.Race.Lap}/{game.Race.Laps} 周    " +
                (game.LockedRunner ? "追尾  " : "照準  ") + target + "      " + info;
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
