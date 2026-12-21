using TMPro;
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.SDK3.Data;
using VRC.SDK3.Persistence;
using VRC.SDKBase;
using VRC.Udon.Common;

namespace Utsushi
{
    // Personal script card. Everything is local to the reader; nothing is synced.
    //
    // The behaviour sits on the Handle (the VRCPickup). Everything visible is a sibling that follows the handle or the
    // head in PostLateUpdate, because VRChat's hover highlight hides UI canvases under a pickup.
    //   GripFace  the handle's face: a bar under the card when hand-held, a presenter remote in HUD mode
    //             (an invisible box under the handle gives VRChat's hover highlight the grip's outline)
    //   Display   Face (script, read-only canvas), Controls (button row), Panel (reader settings, beside the face)
    //   Station   the start panel in the world
    // A whole scene is shown at once and split into pages only when it does not fit.
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class UtsushiPrompter : UdonSharpBehaviour
    {
        // ---------- layout shared with the installer (canvas pixels, 0.3 mm each) ----------

        public const float Pixel = 0.0003f;
        public const float FaceWidth = 1000f, FaceHeight = 720f, Padding = 40f, Gap = 12f;
        public const float ButtonHeight = 96f, GripHeight = 96f, RemoteWidth = 160f, RemoteHeight = 440f;
        public const float OutlineDepth = 0.004f;
        public const float HeaderY = 312f, TrackY = 268f, BodyTop = 244f, BodyBottom = -268f, DividerY = -288f, FooterY = -324f;
        public const float PanelWidth = 440f, PanelHeight = FaceHeight + Gap * 2f + ButtonHeight + GripHeight, PanelGap = 16f;
        public const float StationWidth = 900f, StationHeight = 560f, StationCloseWidth = 240f;
        public const int LineSlots = 12, IndexRows = 10;
        public const float IndexRowHeight = 48f;

        // Centre of the face above the centre of the grip, at card scale 1, in metres.
        public const float GripToFace = (FaceHeight / 2f + Gap + ButtonHeight + Gap + GripHeight / 2f) * Pixel;

        private const float TextWidth = FaceWidth - Padding * 2f, BodyHeight = BodyTop - BodyBottom;
        private const float LongPress = 0.5f, HoldFeedback = 0.15f, NoticeSeconds = 3f, HudScale = 0.8f;
        // HUD: the remote returns beside the reader when left this far (teleports, respawns, walking off);
        // the right stick held down this long hides or shows the card.
        private const float RemoteReturn = 1.2f, StickDown = -0.7f, StickUp = 0.7f, StickHold = 0.5f, RevealSpeed = 6f;
        private const float RemoteFollowSeconds = 3f;
        private const string SpokenKind = "セリフ", CautionKind = "注意", HexDigits = "0123456789ABCDEF";

        // Palette roles (see Palette()).
        private const int Base = 0, Raised = 1, Rule = 2, Ink = 3, InkSoft = 4, Muted = 5, Accent = 6, Primary = 7,
            OnPrimary = 8, Caution = 9, Selection = 10;

        private const string KeyTextSize = "utsushi.prompter.textSize", KeyLineSpacing = "utsushi.prompter.lineSpacing",
            KeyCardScale = "utsushi.prompter.cardScale", KeyTheme = "utsushi.prompter.theme", KeyHud = "utsushi.prompter.hud",
            KeyScript = "utsushi.prompter.script", KeyTransparency = "utsushi.prompter.transparency",
            KeyHudHeight = "utsushi.prompter.hudHeight", KeyHudSide = "utsushi.prompter.hudSide", KeyHudDistance = "utsushi.prompter.hudDistance";

        // Settings tabs.
        private const int TabText = 0, TabCard = 1, TabView = 2;

        // ---------- inspector ----------

        public UtsushiSource source;
        [Tooltip("候補にする台本（公開範囲名）。1つなら固定。空なら公開中のすべての範囲。")]
        public string[] rangeNames = new string[0];
        [Tooltip("設定を保存していない人の表示。オフなら手持ち、オンなら HUD。")]
        public bool startInHud;

        // ---------- scene references (wired by the installer) ----------

        [HideInInspector] public VRCPickup pickup;
        [HideInInspector] public BoxCollider grab;
        [HideInInspector] public Transform display, gripFace;
        [HideInInspector] public GameObject bar, remote;
        [HideInInspector] public MeshRenderer outline;
        [HideInInspector] public TMP_Text remotePosition;

        // Face
        [HideInInspector] public TMP_Text sceneTitle, position, footer, clock;
        [HideInInspector] public TMP_Text[] lineTexts, indexTimes;
        [HideInInspector] public RectTransform[] lineRects;
        [HideInInspector] public RectTransform progressFill, holdFill, highlight;
        [HideInInspector] public Image highlightImage;
        [HideInInspector] public GameObject holdRing;
        [HideInInspector] public Image holdRingTrack, holdRingFill;
        [HideInInspector] public TMP_Text holdRingLabel;

        // Controls
        [HideInInspector] public TMP_Text backLabel, indexLabel, nextLabel;
        [HideInInspector] public Image settingsImage, nextImage;
        [HideInInspector] public Image settingsIcon;

        // Panel
        [HideInInspector] public GameObject panel;
        [HideInInspector] public GameObject[] tabPages;
        [HideInInspector] public Image[] tabButtons, tabMarks;
        [HideInInspector] public TMP_Text[] tabLabels;
        [HideInInspector] public TMP_Text textValue, cardValue, transparencyValue, heightValue, sideValue, distanceValue;
        // − / ＋ pairs in this order: text, card, transparency, HUD height, HUD side, HUD distance.
        [HideInInspector] public TMP_Text[] stepLabels;
        [HideInInspector] public Image[] textTicks, cardTicks, transparencyTicks, heightTicks, sideTicks, distanceTicks;
        [HideInInspector] public TMP_Text[] hudCaptions;
        [HideInInspector] public Image[] spacingSegments, themeSegments, modeSegments;
        [HideInInspector] public TMP_Text[] spacingLabels, themeLabels, modeLabels;

        // Station
        [HideInInspector] public TMP_Text status, selectionLabel, countLabel, startLabel;
        [HideInInspector] public RectTransform startRect;
        [HideInInspector] public GameObject startButton, closeButton, selectorPrevious, selectorNext;
        [HideInInspector] public Image[] stationModeSegments;
        [HideInInspector] public TMP_Text[] stationModeLabels;

        // Themed graphics by role. Card graphics follow the reader's theme; station graphics always use the dark one.
        [HideInInspector] public Image[] cardBase, cardRaised, cardRule, cardAccent, cardPrimary;
        [HideInInspector] public TMP_Text[] cardInk, cardMuted, cardOnPrimary;
        [HideInInspector] public Image[] stationBase, stationRaised, stationRule, stationPrimary;
        [HideInInspector] public TMP_Text[] stationInk, stationMuted, stationOnPrimary;

        // ---------- reader settings ----------

        private readonly int[] textSizes = { 24, 28, 32, 36, 40, 44, 48, 54, 60 };
        private readonly int[] cardScales = { 70, 80, 90, 100, 110, 120, 130, 140, 150 };
        private readonly float[] lineSpacings = { -10f, 0f, 16f };   // TMP line spacing, 1/100 em
        private readonly int[] transparencies = { 0, 10, 20, 30, 40, 50 };          // % of the card background
        private readonly int[] hudHeights = { -30, -25, -20, -15, -10, -5, 0 };     // cm from the eyes
        private readonly int[] hudSides = { -20, -15, -10, -5, 0, 5, 10, 15, 20 };  // cm, right is positive
        private readonly int[] hudDistances = { 35, 40, 45, 50, 55, 60, 65 };       // cm in front of the eyes
        private int textStep = 2, cardStep = 3, spacingStep = 1, theme;
        private int transparencyStep, heightStep = 3, sideStep = 4, distanceStep = 2, tab;
        private bool hud, restored;
        private string savedScript = "";

        // ---------- script ----------

        private string[] texts, kinds, scenes, memos, times;
        private int[] sceneOf, sceneFirst;
        private float[] heights;
        private int count, sceneCount;
        private string bookName = "";
        private int revision;
        private DataDictionary positions = new DataDictionary();

        // ---------- session ----------

        private bool running, indexMode, settingsMode;
        private int cursor, indexSel, selected;
        private string error = "";
        private string notice = "";
        private string staleWarning = "";
        private bool noticeWarning;
        private float noticeUntil, pollAt, nextPress;
        private float useDownAt = -1f;
        private bool longFired;
        // HUD hide: reveal is how open the card is (1 shown, 0 hidden); it follows the stick while held.
        private float stickY, stickDownAt = -1f, reveal = 1f;
        private bool hudHidden, stickFired, leftHanded, stickUp;
        private float remoteFollowUntil;
        private float ringUntil;
        private Color[] palette;

        // =====================================================================================================
        // Lifecycle
        // =====================================================================================================

        private void Start()
        {
            if (!restored) hud = startInHud;
            SetVisible(false);
            RefreshAppearance();
            Poll();
        }

        private void OnDisable() { if (running) EndSession(); }

        public override void OnPlayerRestored(VRCPlayerApi player)
        {
            if (!Utilities.IsValid(player) || !player.isLocal) return;
            int value;
            string name;
            if (PlayerData.TryGetInt(player, KeyTextSize, out value)) textStep = Nearest(textSizes, value);
            if (PlayerData.TryGetInt(player, KeyCardScale, out value)) cardStep = Nearest(cardScales, value);
            if (PlayerData.TryGetInt(player, KeyLineSpacing, out value)) spacingStep = Mathf.Clamp(value, 0, lineSpacings.Length - 1);
            if (PlayerData.TryGetInt(player, KeyTheme, out value)) theme = Mathf.Clamp(value, 0, 1);
            if (PlayerData.TryGetInt(player, KeyHud, out value)) hud = value != 0;
            if (PlayerData.TryGetInt(player, KeyTransparency, out value)) transparencyStep = Nearest(transparencies, value);
            if (PlayerData.TryGetInt(player, KeyHudHeight, out value)) heightStep = Nearest(hudHeights, value);
            if (PlayerData.TryGetInt(player, KeyHudSide, out value)) sideStep = Nearest(hudSides, value);
            if (PlayerData.TryGetInt(player, KeyHudDistance, out value)) distanceStep = Nearest(hudDistances, value);
            if (PlayerData.TryGetString(player, KeyScript, out name)) savedScript = name;
            restored = true;
            SettingsChanged(true);
            Poll();
        }

        private void Update()
        {
            float now = Time.realtimeSinceStartup;
            if (now >= pollAt) Poll();
            bool up = stickY > StickUp;
            if (up && !stickUp && running && hud && !pickup.IsHeld)
            {
                VRCPlayerApi player = Networking.LocalPlayer;
                if (Utilities.IsValid(player) && player.IsUserInVR())
                {
                    leftHanded = false;
                    remoteFollowUntil = now + RemoteFollowSeconds;
                }
            }
            stickUp = up;
            if (!running) return;
            if (useDownAt >= 0f && !longFired) UpdateHold(now - useDownAt);
            if (hud) { UpdateReveal(now); KeepRemoteNear(); }
            if (Input.GetKeyDown(KeyCode.PageDown)) Next();
            if (Input.GetKeyDown(KeyCode.PageUp)) Previous();
            if (Input.GetKeyDown(KeyCode.Home)) ToggleIndex();
        }

        // Twice a second: clock, notices, station text, live reload, auto return.
        private void Poll()
        {
            pollAt = Time.realtimeSinceStartup + 0.5f;
            UpdateClock();
            if (noticeUntil > 0f && Time.realtimeSinceStartup >= noticeUntil) { noticeUntil = 0f; Render(); }

            bool ready = SourceReady();
            bool allowed = ready && source.GetAccessStatus() == 0;
            if (!allowed && running) EndSession();

            DataList candidates = Candidates();
            RestoreSavedScript(candidates);
            UpdateStation(candidates, allowed);
            if (!allowed)
            {
                status.text = !ready ? "データ元が設定されていません" :
                    source.GetAccessStatus() == 2 ? source.GetPermissionDeniedText() : source.GetPermissionWaitingText();
                return;
            }

            VRCPlayerApi player = Networking.LocalPlayer;
            bool hasPlayer = Utilities.IsValid(player);
            if (source.nearRadius > 0 && hasPlayer && Vector3.Distance(running ? transform.position : startButton.transform.position, player.GetPosition()) <= source.nearRadius)
                source._ReportNear(0.5f);

            if (running)
            {
                if (!pickup.IsHeld && hasPlayer && Vector3.Distance(player.GetPosition(), transform.position) > 4f) Summon();
                if (revision != source.GetRevision()) Reload();
                int s = sceneOf[cursor];
                status.text = "いま　" + SceneLabel(s) + "　" + (s + 1) + " / " + sceneCount;
            }
            else if (error != "") status.text = error;
            else if (!source.HasData())
            {
                string text = source.GetStatusText();
                status.text = string.IsNullOrEmpty(text) ? "台本を読み込んでいます…" : text;
            }
            else status.text = "";
        }

        // =====================================================================================================
        // Station
        // =====================================================================================================

        private bool SourceReady() { return source != null && source.enabled && source.gameObject.activeInHierarchy; }

        private DataList Candidates()
        {
            DataList result = new DataList();
            if (rangeNames != null && rangeNames.Length > 0)
            {
                for (int i = 0; i < rangeNames.Length; i++)
                    if (!string.IsNullOrEmpty(rangeNames[i])) result.Add(rangeNames[i]);
                return result;
            }
            if (!SourceReady() || !source.HasData()) return result;
            return source.GetRangeNames();
        }

        private void RestoreSavedScript(DataList candidates)
        {
            if (savedScript == "" || running) return;
            for (int i = 0; i < candidates.Count; i++)
            {
                if (candidates[i].String != savedScript) continue;
                selected = i;
                savedScript = "";
                return;
            }
        }

        private void UpdateStation(DataList candidates, bool allowed)
        {
            int n = candidates.Count;
            bool choosable = n > 1;
            selectorPrevious.SetActive(choosable);
            selectorNext.SetActive(choosable);
            if (n == 0) selectionLabel.text = SourceReady() && !source.HasData() ? "読み込み中…" : "台本がありません";
            else
            {
                selected = Mathf.Clamp(selected, 0, n - 1);
                if (running)
                    for (int i = 0; i < n; i++)
                        if (candidates[i].String == bookName) { selected = i; break; }
                selectionLabel.text = candidates[selected].String;
            }
            countLabel.text = choosable ? (selected + 1) + " / " + n : "";
            startButton.SetActive(allowed);
            closeButton.SetActive(allowed && running);
            startLabel.text = running ? "手元に呼ぶ" : "台本を開く";
            // Full row when idle; while reading the row is shared with 閉じる.
            float full = StationWidth - Padding * 2f, close = StationCloseWidth;
            startRect.sizeDelta = new Vector2(running ? full - close - Gap : full, startRect.sizeDelta.y);
            startRect.anchoredPosition = new Vector2(running ? -(close + Gap) / 2f : 0f, startRect.anchoredPosition.y);
        }

        public void SelectPrevious() { Select(-1); }
        public void SelectNext() { Select(1); }

        private void Select(int step)
        {
            DataList list = Candidates();
            if (list.Count == 0) return;
            int proposed = (selected + step + list.Count) % list.Count;
            if (!running || Open(list[proposed].String, true)) selected = proposed;
            else { ShowNotice(error, true); error = ""; }
            Poll();
        }

        public void Begin()
        {
            if (!SourceReady() || source.GetAccessStatus() != 0) return;
            if (running) { if (hudHidden) SetHudHidden(false); Summon(); return; }
            error = "";
            if (!source.HasData()) { source.RequestRefresh(); Poll(); return; }
            DataList list = Candidates();
            if (list.Count == 0) { error = "台本がありません。データ元と範囲名を確認してください"; Poll(); return; }
            selected = Mathf.Clamp(selected, 0, list.Count - 1);
            if (!Open(list[selected].String, true)) { Poll(); return; }
            running = true;
            SetVisible(true);
            Summon();
            Poll();
        }

        public void EndSession()
        {
            if (running && bookName != "") positions.SetValue(bookName, cursor);
            running = false;
            indexMode = false;
            hudHidden = false;
            reveal = 1f;
            staleWarning = "";
            SetSettingsMode(false);
            noticeUntil = 0f;
            useDownAt = -1f;
            texts = null;
            SetVisible(false);
            pollAt = 0f;
        }

        // =====================================================================================================
        // Placement
        // =====================================================================================================

        private float CardScale() { return cardScales[cardStep] / 100f; }
        private float Scale() { return CardScale() * (hud ? HudScale : 1f); }

        private void SetVisible(bool visible)
        {
            if (!visible && pickup.IsHeld) pickup.Drop();
            grab.enabled = visible;
            pickup.pickupable = visible;
            gripFace.gameObject.SetActive(visible);
            display.gameObject.SetActive(visible);
            if (!visible) { remoteFollowUntil = 0f; holdRing.SetActive(false); stickDownAt = -1f; stickFired = false; ringUntil = 0f; }
            ApplyGrip();
        }

        // The bar under the card when hand-held; a presenter remote, not scaled with the card, in HUD mode.
        private void ApplyGrip()
        {
            bool visible = gripFace.gameObject.activeSelf;
            bar.SetActive(!hud);
            remote.SetActive(hud);
            grab.size = hud ? new Vector3(RemoteWidth * Pixel, RemoteHeight * Pixel, 0.03f) : new Vector3(FaceWidth * Pixel, GripHeight * Pixel, 0.02f);
            // The hover highlight traces this box; thin so that seen at an angle it stays close to the face.
            outline.enabled = visible;
            outline.transform.localScale = new Vector3(grab.size.x, grab.size.y, OutlineDepth);
            float scale = hud ? 1f : CardScale();
            transform.localScale = Vector3.one * scale;
            gripFace.localScale = Vector3.one * (Pixel * scale);
        }

        // Hand mode: the face a little below eye level at arm's length. HUD mode: the remote near the hands.
        public void Summon()
        {
            if (!running) return;
            VRCPlayerApi player = Networking.LocalPlayer;
            if (!Utilities.IsValid(player) || pickup.IsHeld) return;
            VRCPlayerApi.TrackingData head = player.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
            Vector3 forward = head.rotation * Vector3.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            forward.Normalize();
            if (hud)
            {
                // Beside the hand that last held it (right at first), at hand height, facing the reader.
                Vector3 side = Vector3.Cross(Vector3.up, forward) * (leftHanded ? -0.2f : 0.2f);
                Vector3 spot = head.position + forward * 0.3f + side + Vector3.down * 0.45f;
                transform.SetPositionAndRotation(spot, Quaternion.LookRotation(spot - head.position, Vector3.up));
                return;
            }
            Vector3 face = head.position + forward * 0.42f + Vector3.down * 0.16f;
            Quaternion rotation = Quaternion.LookRotation(face - head.position, Vector3.up);
            transform.SetPositionAndRotation(face - rotation * new Vector3(0f, GripToFace * CardScale(), 0f), rotation);
        }

        // HUD: a remote left behind comes back beside the reader at once, so it is in reach after a teleport.
        private void KeepRemoteNear()
        {
            if (!running || pickup.IsHeld) return;
            VRCPlayerApi player = Networking.LocalPlayer;
            if (!Utilities.IsValid(player)) return;
            Vector3 offset = transform.position - player.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position;
            float height = offset.y;
            offset.y = 0f;
            if (offset.magnitude > RemoteReturn || height < -1.5f || height > 0.8f) Summon();
        }

        // Centre the grab box on the hand, facing the reader like Summon.
        private void PlaceRemoteAtHand(Vector3 hand, Vector3 head)
        {
            Vector3 direction = hand - head;
            if (direction.sqrMagnitude < 0.0001f) direction = Vector3.forward;
            transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
            transform.position = hand - transform.TransformVector(grab.center);
        }

        public override void PostLateUpdate()
        {
            if (!running) return;
            if (remoteFollowUntil > 0f)
            {
                VRCPlayerApi follower = Networking.LocalPlayer;
                if (!hud || pickup.IsHeld || Time.realtimeSinceStartup >= remoteFollowUntil || !Utilities.IsValid(follower))
                    remoteFollowUntil = 0f;
                else
                    PlaceRemoteAtHand(follower.GetTrackingData(VRCPlayerApi.TrackingDataType.RightHand).position,
                        follower.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position);
            }
            gripFace.SetPositionAndRotation(transform.position, transform.rotation);
            float open = reveal * reveal * (3f - 2f * reveal);
            bool show = !hud || open > 0.01f;
            if (display.gameObject.activeSelf != show) display.gameObject.SetActive(show);
            if (!hud)
            {
                display.SetPositionAndRotation(transform.position + transform.rotation * new Vector3(0f, GripToFace * CardScale(), 0f), transform.rotation);
                return;
            }
            // Hiding folds the card shut from top and bottom towards its middle line, and opening unfolds it.
            display.localScale = new Vector3(1f, Mathf.Max(open, 0.002f), 1f) * Scale();
            VRCPlayerApi player = Networking.LocalPlayer;
            if (!Utilities.IsValid(player)) return;
            VRCPlayerApi.TrackingData head = player.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
            // Fixed in the view every frame (a card that trails the head is harder to read), where the reader put it.
            Vector3 target = head.position + head.rotation * new Vector3(hudSides[sideStep], hudHeights[heightStep], hudDistances[distanceStep]) * 0.01f;
            Quaternion rotation = Quaternion.LookRotation(target - head.position, head.rotation * Vector3.up);
            display.SetPositionAndRotation(target, rotation);
            holdRing.transform.SetPositionAndRotation(target - rotation * Vector3.forward * 0.001f, rotation);
            holdRing.transform.localScale = Vector3.one * (Pixel * Scale());
        }

        // =====================================================================================================
        // HUD hide (right stick down)
        // =====================================================================================================

        public override void InputLookVertical(float value, UdonInputEventArgs args) { stickY = value; }

        // VR only (on desktop the look axis is the mouse). Holding the stick down closes the card (or opens it if
        // hidden) in step with the hold; at StickHold it stays that way. Let go early and it springs back.
        private void UpdateReveal(float now)
        {
            VRCPlayerApi player = Networking.LocalPlayer;
            bool vr = running && hud && Utilities.IsValid(player) && player.IsUserInVR();
            bool down = vr && stickY < StickDown;
            if (!down)
            {
                stickDownAt = -1f;
                if (!vr || !stickFired || now >= ringUntil) holdRing.SetActive(false);
                if (now >= ringUntil) stickFired = false;
                reveal = Mathf.MoveTowards(reveal, hudHidden ? 0f : 1f, Time.deltaTime * RevealSpeed);
                return;
            }
            if (stickDownAt < 0f && !stickFired) stickDownAt = now;
            if (stickFired)
            {
                if (now >= ringUntil) holdRing.SetActive(false);
                return;
            }
            UpdateStickHold(now);
        }

        private void UpdateStickHold(float now)
        {
            float progress = Mathf.Clamp01((now - stickDownAt) / StickHold);
            holdRingFill.fillAmount = progress;
            holdRingLabel.text = hudHidden ? "表示" : "隠す";
            if (!holdRing.activeSelf) holdRing.SetActive(true);
            reveal = hudHidden ? progress : 1f - progress;
            if (progress < 1f) return;
            stickFired = true;
            ringUntil = now + 0.25f;
            SetHudHidden(!hudHidden);
        }

        private void SetHudHidden(bool hidden)
        {
            hudHidden = hidden;
            reveal = hidden ? 0f : 1f;
            if (hidden)
            {
                indexMode = false;
                if (settingsMode) SetSettingsMode(false);
            }
            Render();
        }

        public bool IsHudHidden() { return hudHidden; }

        // =====================================================================================================
        // Loading
        // =====================================================================================================

        private string Cell(DataList cells, int column)
        {
            if (column < 0 || column >= cells.Count) return "";
            DataToken cell = cells[column];
            if (cell.TokenType == TokenType.Double) return cell.Double.ToString();
            if (cell.TokenType == TokenType.Int) return cell.Int.ToString();
            if (cell.TokenType == TokenType.Long) return cell.Long.ToString();
            if (cell.TokenType != TokenType.String) return "";
            return cell.String.Replace("\r\n", "\n").Replace("\r", "\n").Trim();
        }

        // "H:mm" or "HH:mm" → "HH:mm"; anything else → "".
        private string ParseTime(string value)
        {
            string[] parts = value.Split(':');
            if (parts.Length != 2 || parts[0].Length < 1 || parts[0].Length > 2 || parts[1].Length != 2) return "";
            int h, m;
            if (!int.TryParse(parts[0], out h) || !int.TryParse(parts[1], out m)) return "";
            if (h < 0 || h > 23 || m < 0 || m > 59) return "";
            return h.ToString("00") + ":" + m.ToString("00");
        }

        // Columns by header (場面/種別/本文/時刻/メモ, Scene/Type/Text/Time/Memo/Note) or by position:
        // 1 column = text, 2 = scene + text, 3 or more = scene + type + text. Time and memo need a header.
        private bool Open(string name, bool render)
        {
            DataDictionary range = source.GetRange(name);
            DataToken token;
            if (range == null || !range.TryGetValue("rows", out token) || token.TokenType != TokenType.DataList)
            {
                error = "「" + name + "」がシートにありません";
                return false;
            }
            DataList rows = token.DataList;
            bool header = range.TryGetValue("header", out token) && token.TokenType == TokenType.Boolean && token.Boolean;

            int width = 0;
            for (int i = 0; i < rows.Count; i++)
                if (rows[i].TokenType == TokenType.DataList) width = Mathf.Max(width, rows[i].DataList.Count);
            int sceneColumn = -1, kindColumn = -1, textColumn = -1, timeColumn = -1, memoColumn = -1;
            bool recognizedHeader = false;
            // A first row naming the text column (or two known columns) is a header even when the range's header box
            // is not ticked; otherwise it would be read as the first line of the script.
            if (rows.Count > 0 && rows[0].TokenType == TokenType.DataList)
            {
                DataList labels = rows[0].DataList;
                int known = 0;
                for (int i = 0; i < labels.Count; i++)
                {
                    string label = Cell(labels, i).ToLower();
                    if (label == "場面" || label == "scene") { sceneColumn = i; known++; }
                    else if (label == "種別" || label == "type") { kindColumn = i; known++; }
                    else if (label == "本文" || label == "text") { textColumn = i; known++; }
                    else if (label == "時刻" || label == "time") { timeColumn = i; known++; }
                    else if (label == "メモ" || label == "memo" || label == "note") { memoColumn = i; known++; }
                }
                if (textColumn >= 0 || known >= 2) { header = true; recognizedHeader = true; }
                else if (!header) { sceneColumn = -1; kindColumn = -1; timeColumn = -1; memoColumn = -1; }
            }
            if (textColumn < 0 && recognizedHeader)
            {
                for (int i = 0; i < width; i++)
                    if (i != sceneColumn && i != kindColumn && i != timeColumn && i != memoColumn) { textColumn = i; break; }
            }
            else if (textColumn < 0)
            {
                sceneColumn = width >= 2 ? 0 : -1;
                kindColumn = width >= 3 ? 1 : -1;
                textColumn = width >= 3 ? 2 : (width >= 2 ? 1 : 0);
            }

            int capacity = rows.Count;
            string[] newTexts = new string[capacity], newKinds = new string[capacity], newScenes = new string[capacity];
            string[] newMemos = new string[capacity], newTimes = new string[capacity];
            int n = 0;
            string scene = "";
            string time = "";
            for (int i = header ? 1 : 0; i < rows.Count; i++)
            {
                if (rows[i].TokenType != TokenType.DataList) continue;
                DataList cells = rows[i].DataList;
                string value = Cell(cells, sceneColumn);
                if (value != "" && value != scene) { scene = value; time = ""; }
                if (time == "") time = ParseTime(Cell(cells, timeColumn));
                string text = Cell(cells, textColumn);
                if (text == "") continue;
                newTexts[n] = text;
                newKinds[n] = Cell(cells, kindColumn);
                newScenes[n] = scene;
                newMemos[n] = Cell(cells, memoColumn);
                newTimes[n] = time;
                n++;
            }
            if (n == 0)
            {
                error = "「" + name + "」に本文がありません";
                return false;
            }

            if (running && bookName != "") positions.SetValue(bookName, cursor);
            if (name != bookName)
            {
                indexMode = false;
                if (restored) PlayerData.SetString(KeyScript, name);
            }
            staleWarning = "";
            texts = newTexts; kinds = newKinds; scenes = newScenes; memos = newMemos; times = newTimes; count = n;
            sceneOf = new int[n];
            sceneFirst = new int[n];
            sceneCount = 0;
            for (int i = 0; i < n; i++)
            {
                if (i == 0 || scenes[i] != scenes[i - 1]) sceneFirst[sceneCount++] = i;
                sceneOf[i] = sceneCount - 1;
            }
            // A scene's planned time is the first time written anywhere in it.
            for (int s = 0; s < sceneCount; s++)
            {
                string planned = "";
                for (int j = sceneFirst[s]; j < SceneEnd(s) && planned == ""; j++) planned = times[j];
                for (int j = sceneFirst[s]; j < SceneEnd(s); j++) times[j] = planned;
            }
            indexSel = Mathf.Clamp(indexSel, 0, sceneCount - 1);
            bookName = name;
            revision = source.GetRevision();
            int saved = positions.TryGetValue(name, out token) && token.TokenType == TokenType.Int ? token.Int : 0;
            Measure();
            cursor = PageOf(Mathf.Clamp(saved, 0, n - 1));
            error = "";
            if (render) Render();
            return true;
        }

        // The sheet changed while reading: keep the same first line, preferring the nearest identical text in the same scene.
        private void Reload()
        {
            string keep = texts[cursor], keepScene = scenes[cursor];
            string keepIndexScene = indexMode ? SceneLabel(indexSel) : "";
            int old = cursor;
            if (!Open(bookName, false))
            {
                revision = source.GetRevision();
                staleWarning = "台本を更新できませんでした（前の内容のまま）";
                error = "";
                Render();
                return;
            }
            int best = -1, sameScene = -1;
            for (int i = 0; i < count; i++)
            {
                if (texts[i] != keep) continue;
                if (best < 0 || Mathf.Abs(i - old) < Mathf.Abs(best - old)) best = i;
                if (scenes[i] == keepScene && (sameScene < 0 || Mathf.Abs(i - old) < Mathf.Abs(sameScene - old))) sameScene = i;
            }
            if (sameScene >= 0) best = sameScene;
            cursor = PageOf(best >= 0 ? best : Mathf.Clamp(old, 0, count - 1));
            if (indexMode)
            {
                indexSel = sceneOf[cursor];
                for (int i = 0; i < sceneCount; i++)
                    if (SceneLabel(i) == keepIndexScene) { indexSel = i; break; }
            }
            ShowNotice(best >= 0 ? "台本を更新しました" : "読んでいた行が変更されました", best < 0);
        }

        // =====================================================================================================
        // Input and navigation
        // =====================================================================================================

        public override void OnPickupUseDown()
        {
            useDownAt = Time.realtimeSinceStartup;
            longFired = false;
        }

        public override void OnPickupUseUp()
        {
            bool tap = useDownAt >= 0f && !longFired;
            useDownAt = -1f;
            if (tap) Next();
            EndHold();
        }

        public override void OnDrop() { useDownAt = -1f; EndHold(); }

        private void EndHold() { if (holdFill.gameObject.activeSelf) Render(); }

        public override void OnPickup() { remoteFollowUntil = 0f; leftHanded = pickup.currentHand == VRC_Pickup.PickupHand.Left; }

        // Holding the trigger: a bar fills along the footer divider; at LongPress it goes back.
        private void UpdateHold(float held)
        {
            if (held >= LongPress)
            {
                longFired = true;
                Previous();
                EndHold();
                return;
            }
            if (held < HoldFeedback) return;
            holdFill.gameObject.SetActive(true);
            holdFill.sizeDelta = new Vector2(TextWidth * Mathf.Clamp01(held / LongPress), holdFill.sizeDelta.y);
            footer.text = indexMode ? "長押しで上へ" : "長押しで戻る";
            footer.color = palette[Accent];
        }

        private void Move(int target)
        {
            if (Time.realtimeSinceStartup < nextPress) return;
            nextPress = Time.realtimeSinceStartup + 0.15f;
            cursor = Mathf.Clamp(target, 0, count - 1);
            Render();
            Poll();
        }

        // Next page of this scene when it overflowed, otherwise the next scene. Settings stay open while paging,
        // so the reader can check other pages at the new size.
        public void Next()
        {
            if (!running) return;
            if (indexMode) { indexSel = Mathf.Min(indexSel + 1, sceneCount - 1); Render(); return; }
            int end = PageEnd(cursor);
            if (end < count) Move(end);
            else ShowNotice("最後のページです", true);
        }

        public void Previous()
        {
            if (!running) return;
            if (indexMode) { indexSel = Mathf.Max(indexSel - 1, 0); Render(); return; }
            int s = sceneOf[cursor];
            if (cursor > sceneFirst[s]) Move(PageOf(cursor - 1));
            else if (s > 0) Move(PageOf(sceneFirst[s] - 1));
            else ShowNotice("最初のページです", true);
        }

        // Opening the scene being read keeps the current page; another scene opens at its top.
        public void ToggleIndex()
        {
            if (!running) return;
            SetSettingsMode(false);
            if (indexMode)
            {
                if (indexSel != sceneOf[cursor]) cursor = sceneFirst[indexSel];
                indexMode = false;
            }
            else
            {
                indexSel = sceneOf[cursor];
                indexMode = true;
            }
            Render();
        }

        private void ShowNotice(string message, bool warning)
        {
            notice = message;
            noticeWarning = warning;
            noticeUntil = Time.realtimeSinceStartup + NoticeSeconds;
            Render();
        }

        // =====================================================================================================
        // Paging
        // =====================================================================================================

        private int SceneEnd(int s) { return s + 1 < sceneCount ? sceneFirst[s + 1] : count; }

        private void Measure()
        {
            heights = new float[count];
            for (int i = 0; i < count; i++) heights[i] = ItemHeight(i, SizeOf(i));
        }

        // First line after the page that starts at `start`. Pages never cross a scene.
        private int PageEnd(int start)
        {
            int end = SceneEnd(sceneOf[start]);
            float used = 0f;
            int i = start;
            while (i < end && i - start < LineSlots)
            {
                float height = heights[i];
                if (i > start && used + height > BodyHeight) break;
                used += height + ItemGap();
                i++;
            }
            return Mathf.Max(i, start + 1);
        }

        private int PageOf(int line)
        {
            int start = sceneFirst[sceneOf[line]];
            int end = PageEnd(start);
            while (end <= line) { start = end; end = PageEnd(start); }
            return start;
        }

        private bool Spoken(int i) { return kinds[i] == "" || kinds[i] == SpokenKind; }
        private bool HasMemo(int i) { return memos != null && memos[i] != ""; }
        private float SizeOf(int i) { return Spoken(i) ? textSizes[textStep] : Mathf.Round(textSizes[textStep] * 0.85f); }
        private float ItemGap() { return Mathf.Round(textSizes[textStep] * 0.45f); }

        // TMP measurement is not exposed to Udon, so heights are estimated: half-width units per wrapped line
        // (ASCII 1, everything else 2), times the line height for the current spacing.
        private float Estimate(string text, float size)
        {
            int capacity = Mathf.Max(2, Mathf.FloorToInt(TextWidth * 2f / size));
            int lines = 0, run = 0;
            for (int i = 0; i <= text.Length; i++)
            {
                if (i == text.Length || text[i] == '\n')
                {
                    lines += Mathf.Max(1, (run + capacity - 1) / capacity);
                    run = 0;
                }
                else if (text[i] < '\uDC00' || text[i] > '\uDFFF') run += text[i] < 128 ? 1 : 2;
            }
            float spacing = lineSpacings[spacingStep] / 100f;
            return lines * size * 1.45f + (lines - 1) * size * spacing + 4f;
        }

        private float ItemHeight(int i, float size)
        {
            // The tag is drawn at 75 % and followed by one full-width space.
            string measured = Spoken(i) ? texts[i] : kinds[i].Substring(0, Mathf.CeilToInt(kinds[i].Length * 0.75f)) + "　" + texts[i];
            float height = Estimate(measured, size);
            if (HasMemo(i)) height += Estimate("メモ　" + memos[i], size * 0.8f);
            return height;
        }

        // =====================================================================================================
        // Drawing
        // =====================================================================================================

        private string SceneLabel(int s)
        {
            string name = scenes[sceneFirst[s]];
            return name == "" ? "（場面名なし）" : name;
        }

        // Sheet text is never parsed as rich text.
        private string Plain(string value) { return value.Replace("<", "<noparse><</noparse>"); }

        private string Colored(string text, int role) { return "<color=" + Hex(palette[role]) + ">" + text + "</color>"; }

        private void Render()
        {
            if (texts == null) return;
            UpdateControls();
            UpdateClock();
            holdFill.gameObject.SetActive(false);
            int s = sceneOf[cursor];
            remotePosition.text = hudHidden ? "非表示中" : (s + 1) + " / " + sceneCount;
            progressFill.sizeDelta = new Vector2(Mathf.Max(8f, TextWidth * (s + 1) / sceneCount), progressFill.sizeDelta.y);
            highlight.gameObject.SetActive(indexMode);
            if (indexMode) RenderIndex(s);
            else RenderPage(s);
            if (noticeUntil > Time.realtimeSinceStartup)
            {
                footer.text = notice;
                footer.color = palette[noticeWarning ? Caution : Accent];
            }
        }

        private void RenderPage(int s)
        {
            int first = sceneFirst[s], sceneEnd = SceneEnd(s), end = PageEnd(cursor);
            int page = 1, pages = 1;
            for (int p = first; p < sceneEnd; )
            {
                int next = PageEnd(p);
                if (next >= sceneEnd) break;
                pages++;
                if (next <= cursor) page++;
                p = next;
            }

            string planned = times[first];
            sceneTitle.text = Plain(SceneLabel(s)) + (planned != "" ? "<size=24>　" + Colored(planned, Muted) + "</size>" : "");
            string dots = "";
            if (pages > 1)
            {
                if (pages > 8) dots = Colored(page + "/" + pages, Accent);
                else for (int p = 1; p <= pages; p++) dots += Colored("●", p == page ? Accent : Rule);
                dots = "<size=60%>" + dots + "</size>　 ";
            }
            position.text = dots + (s + 1) + " / " + sceneCount;
            bool tooLong = false;
            float y = BodyTop;
            for (int k = 0; k < LineSlots; k++)
            {
                int i = cursor + k;
                indexTimes[k].gameObject.SetActive(false);
                if (i >= end) { lineRects[k].gameObject.SetActive(false); continue; }
                float size = SizeOf(i);
                float height = heights[i];
                // A single item taller than the body shrinks down to 18 px; anything still too tall is clipped with a warning.
                while (height > BodyHeight && size > 18f)
                {
                    size = Mathf.Max(18f, size - 2f);
                    height = ItemHeight(i, size);
                }
                if (height > BodyHeight) tooLong = true;
                TMP_Text label = lineTexts[k];
                label.fontSize = size;
                label.lineSpacing = lineSpacings[spacingStep];
                label.alignment = TextAlignmentOptions.TopLeft;
                label.color = palette[kinds[i] == CautionKind ? Caution : Spoken(i) ? Ink : InkSoft];
                string tag = Spoken(i) ? "" : "<size=75%>" + Colored(Plain(kinds[i]), kinds[i] == CautionKind ? Caution : Accent) + "</size>　";
                string memo = HasMemo(i) ? "\n<size=80%>" + Colored("メモ　" + Plain(memos[i]), Muted) + "</size>" : "";
                label.text = tag + Plain(texts[i]) + memo;
                lineRects[k].sizeDelta = new Vector2(TextWidth, height);
                lineRects[k].anchoredPosition = new Vector2(0f, y - height / 2f);
                lineRects[k].gameObject.SetActive(true);
                y -= height + ItemGap();
            }

            footer.color = palette[InkSoft];
            if (staleWarning != "") { footer.text = staleWarning; footer.color = palette[Caution]; }
            else if (tooLong) { footer.text = "この行は長すぎるため一部だけ表示しています"; footer.color = palette[Caution]; }
            else if (end < sceneEnd) footer.text = Colored("▼", Accent) + "　続きがあります";
            else if (s + 1 < sceneCount) footer.text = Colored("次", Muted) + "　" + Plain(SceneLabel(s + 1));
            else footer.text = Colored("台本の終わり", Muted);
        }

        private void RenderIndex(int s)
        {
            sceneTitle.text = "目次";
            position.text = Plain(bookName);
            int start = Mathf.Clamp(indexSel - IndexRows / 2, 0, Mathf.Max(0, sceneCount - IndexRows));
            for (int k = 0; k < LineSlots; k++)
            {
                int row = start + k;
                if (k >= IndexRows || row >= sceneCount)
                {
                    lineRects[k].gameObject.SetActive(false);
                    continue;
                }
                TMP_Text label = lineTexts[k];
                label.fontSize = 28f;
                label.lineSpacing = 0f;
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.color = palette[row == indexSel ? Ink : InkSoft];
                label.text = Colored((row + 1).ToString(), Muted) + "<pos=2.2em>" + Plain(SceneLabel(row)) +
                    (row == s ? "<size=80%>　" + Colored("● いま", Accent) + "</size>" : "");
                lineRects[k].sizeDelta = new Vector2(TextWidth - 120f, IndexRowHeight);
                lineRects[k].anchoredPosition = new Vector2(-60f, BodyTop - IndexRowHeight / 2f - k * IndexRowHeight);
                lineRects[k].gameObject.SetActive(true);
                indexTimes[k].text = times[sceneFirst[row]];
                indexTimes[k].color = palette[Muted];
                indexTimes[k].gameObject.SetActive(true);
            }
            highlight.anchoredPosition = new Vector2(0f, BodyTop - IndexRowHeight / 2f - (indexSel - start) * IndexRowHeight);
            footer.color = palette[Muted];
            footer.text = "トリガーで下へ・長押しで上へ・「開く」で移動";
        }

        private void UpdateControls()
        {
            bool atEnd = !indexMode && PageEnd(cursor) >= count;
            backLabel.text = indexMode ? "<size=70%>▲</size> 上へ" : "<size=70%>◀</size> 戻る";
            indexLabel.text = indexMode ? (indexSel == sceneOf[cursor] ? "閉じる" : "開く") : "目次";
            nextLabel.text = indexMode ? "<size=70%>▼</size> 下へ" : "次へ <size=70%>▶</size>";
            settingsImage.color = palette[settingsMode ? Selection : Raised];
            settingsIcon.color = palette[indexMode ? Muted : settingsMode ? Accent : Ink];
            nextImage.color = palette[atEnd ? Raised : Primary];
            nextLabel.color = palette[atEnd ? Muted : OnPrimary];
        }

        // Clock, preceded by how late the reader is: past the next scene's planned time while still on this one.
        private void UpdateClock()
        {
            System.DateTime now = System.DateTime.Now;
            string late = "";
            if (running && texts != null)
            {
                int next = sceneOf[cursor] + 1;
                string planned = next < sceneCount ? times[sceneFirst[next]] : "";
                if (planned != "")
                {
                    int minutes = now.Hour * 60 + now.Minute - (int.Parse(planned.Substring(0, 2)) * 60 + int.Parse(planned.Substring(3, 2)));
                    minutes = (minutes + 1440 + 720) % 1440 - 720;   // nearest way round midnight
                    if (minutes > 0) late = Colored("+" + minutes + "分", Caution) + "　";
                }
            }
            clock.text = late + now.ToString("HH:mm");
        }

        // =====================================================================================================
        // Reader settings
        // =====================================================================================================

        public void ToggleSettings()
        {
            if (!running || indexMode) return;
            SetSettingsMode(!settingsMode);
            Render();
        }

        private void SetSettingsMode(bool open)
        {
            settingsMode = open;
            panel.SetActive(open);
        }

        public void TextSmaller() { StepText(-1); }
        public void TextLarger() { StepText(1); }
        public void CardSmaller() { StepCard(-1); }
        public void CardLarger() { StepCard(1); }
        public void SpacingTight() { SetSpacing(0); }
        public void SpacingNormal() { SetSpacing(1); }
        public void SpacingLoose() { SetSpacing(2); }
        public void SetDark() { SetTheme(0); }
        public void SetLight() { SetTheme(1); }
        public void SetHand() { ApplyHud(false); }
        public void SetHud() { ApplyHud(true); }
        public void LessTransparent() { StepTransparency(-1); }
        public void MoreTransparent() { StepTransparency(1); }
        public void HudLower() { StepHud(0, -1); }
        public void HudHigher() { StepHud(0, 1); }
        public void HudLeft() { StepHud(1, -1); }
        public void HudRight() { StepHud(1, 1); }
        public void HudNearer() { StepHud(2, -1); }
        public void HudFarther() { StepHud(2, 1); }
        public void ShowTextTab() { ShowTab(TabText); }
        public void ShowCardTab() { ShowTab(TabCard); }
        public void ShowViewTab() { ShowTab(TabView); }

        private void ShowTab(int value)
        {
            tab = value;
            RefreshAppearance();
        }

        private void StepTransparency(int step)
        {
            int next = Mathf.Clamp(transparencyStep + step, 0, transparencies.Length - 1);
            if (next == transparencyStep) return;
            transparencyStep = next;
            Save(KeyTransparency, transparencies[next]);
            SettingsChanged(false);
        }

        // 0 = height, 1 = side, 2 = distance. Only meaningful in HUD mode; the rows are dimmed otherwise.
        private void StepHud(int which, int step)
        {
            if (!hud) return;
            if (which == 0)
            {
                int next = Mathf.Clamp(heightStep + step, 0, hudHeights.Length - 1);
                if (next == heightStep) return;
                heightStep = next;
                Save(KeyHudHeight, hudHeights[next]);
            }
            else if (which == 1)
            {
                int next = Mathf.Clamp(sideStep + step, 0, hudSides.Length - 1);
                if (next == sideStep) return;
                sideStep = next;
                Save(KeyHudSide, hudSides[next]);
            }
            else
            {
                int next = Mathf.Clamp(distanceStep + step, 0, hudDistances.Length - 1);
                if (next == distanceStep) return;
                distanceStep = next;
                Save(KeyHudDistance, hudDistances[next]);
            }
            RefreshAppearance();
        }

        private void StepText(int step)
        {
            int next = Mathf.Clamp(textStep + step, 0, textSizes.Length - 1);
            if (next == textStep) return;
            textStep = next;
            Save(KeyTextSize, textSizes[textStep]);
            SettingsChanged(true);
        }

        private void StepCard(int step)
        {
            int next = Mathf.Clamp(cardStep + step, 0, cardScales.Length - 1);
            if (next == cardStep) return;
            cardStep = next;
            Save(KeyCardScale, cardScales[cardStep]);
            SettingsChanged(false);
            if (running && !hud && !pickup.IsHeld) Summon();
        }

        private void SetSpacing(int step)
        {
            if (step == spacingStep) return;
            spacingStep = step;
            Save(KeyLineSpacing, step);
            SettingsChanged(true);
        }

        private void SetTheme(int value)
        {
            if (value == theme) return;
            theme = value;
            Save(KeyTheme, value);
            SettingsChanged(false);
        }

        private void ApplyHud(bool value)
        {
            if (value == hud) return;
            hud = value;
            remoteFollowUntil = 0f;
            holdRing.SetActive(false);
            stickDownAt = -1f;
            stickFired = false;
            ringUntil = 0f;
            hudHidden = false;
            reveal = 1f;
            Save(KeyHud, value ? 1 : 0);
            SettingsChanged(false);
            if (running) Summon();
        }

        private void Save(string key, int value) { if (restored) PlayerData.SetInt(key, value); }

        private int Nearest(int[] values, int value)
        {
            int best = 0;
            for (int i = 1; i < values.Length; i++)
                if (Mathf.Abs(values[i] - value) < Mathf.Abs(values[best] - value)) best = i;
            return best;
        }

        // Re-page only when text measurements change, on the page that holds the previous first line.
        private void SettingsChanged(bool measure)
        {
            if (texts != null && measure)
            {
                Measure();
                cursor = PageOf(cursor);
            }
            RefreshAppearance();
            if (texts != null) Render();
        }

        // =====================================================================================================
        // Appearance
        // =====================================================================================================

        // Also called by the installer so the scene shows the final colours before play.
        public void RefreshAppearance()
        {
            palette = Palette(0);
            Paint(stationBase, stationRaised, stationRule, stationPrimary, stationInk, stationMuted, stationOnPrimary);
            Segments(stationModeSegments, stationModeLabels, hud ? 1 : 0);
            palette = Palette(theme);
            // Transparency thins the surfaces (card, buttons, grip) and leaves text and the primary button solid.
            float alpha = 1f - transparencies[transparencyStep] / 100f;
            Fade(Base, alpha);
            Fade(Raised, alpha);
            Fade(Selection, alpha);
            Paint(cardBase, cardRaised, cardRule, cardPrimary, cardInk, cardMuted, cardOnPrimary);
            Fill(cardAccent, Accent);
            holdRingTrack.color = palette[Rule];
            highlightImage.color = palette[Selection];
            Segments(spacingSegments, spacingLabels, spacingStep);
            Segments(themeSegments, themeLabels, theme);
            Segments(modeSegments, modeLabels, hud ? 1 : 0);
            for (int i = 0; i < tabPages.Length; i++)
            {
                tabPages[i].SetActive(i == tab);
                tabButtons[i].color = i == tab ? palette[Selection] : Color.clear;
                tabLabels[i].color = palette[i == tab ? Ink : Muted];
                tabMarks[i].gameObject.SetActive(i == tab);
            }
            textValue.text = textSizes[textStep].ToString();
            cardValue.text = cardScales[cardStep] + "%";
            transparencyValue.text = transparencies[transparencyStep] + "%";
            int height = hudHeights[heightStep], side = hudSides[sideStep];
            heightValue.text = height == 0 ? "目の高さ" : "下 " + (-height) + " cm";
            sideValue.text = side == 0 ? "中央" : (side < 0 ? "左 " + (-side) : "右 " + side) + " cm";
            distanceValue.text = hudDistances[distanceStep] + " cm";
            Stepper(textTicks, 0, textStep, textValue, true);
            Stepper(cardTicks, 2, cardStep, cardValue, true);
            Stepper(transparencyTicks, 4, transparencyStep, transparencyValue, true);
            Stepper(heightTicks, 6, heightStep, heightValue, hud);
            Stepper(sideTicks, 8, sideStep, sideValue, hud);
            Stepper(distanceTicks, 10, distanceStep, distanceValue, hud);
            Tint(hudCaptions, hud ? Muted : Rule);
            // The bar grows with the card; the remote keeps its size. In HUD mode the card is a little smaller.
            ApplyGrip();
            display.localScale = Vector3.one * Scale();
            if (texts != null) UpdateControls();
        }

        private void Fade(int role, float alpha)
        {
            Color color = palette[role];
            color.a = alpha;
            palette[role] = color;
        }

        // Ticks filled up to the step, the − / ＋ at stepLabels[first] and [first + 1] dimmed at the ends.
        private void Stepper(Image[] ticks, int first, int step, TMP_Text value, bool enabled)
        {
            for (int i = 0; i < ticks.Length; i++) ticks[i].color = palette[enabled && i <= step ? Accent : Rule];
            stepLabels[first].color = palette[!enabled || step == 0 ? Rule : Ink];
            stepLabels[first + 1].color = palette[!enabled || step == ticks.Length - 1 ? Rule : Ink];
            value.color = palette[enabled ? Ink : Rule];
        }

        private void Paint(Image[] bases, Image[] raised, Image[] rules, Image[] primary, TMP_Text[] ink, TMP_Text[] muted, TMP_Text[] onPrimary)
        {
            Fill(bases, Base);
            Fill(raised, Raised);
            Fill(rules, Rule);
            Fill(primary, Primary);
            Tint(ink, Ink);
            Tint(muted, Muted);
            Tint(onPrimary, OnPrimary);
        }

        private void Fill(Image[] items, int role)
        {
            if (items == null) return;
            for (int i = 0; i < items.Length; i++) if (items[i] != null) items[i].color = palette[role];
        }

        private void Tint(TMP_Text[] items, int role)
        {
            if (items == null) return;
            for (int i = 0; i < items.Length; i++) if (items[i] != null) items[i].color = palette[role];
        }

        private void Segments(Image[] segments, TMP_Text[] labels, int active)
        {
            if (segments == null) return;
            for (int i = 0; i < segments.Length; i++)
            {
                segments[i].color = palette[i == active ? Primary : Raised];
                labels[i].color = palette[i == active ? OnPrimary : Ink];
            }
        }

        // The two Utsushi board themes: 0 = ダーク, 1 = ライト (same colours as UtsushiDisplay).
        private Color[] Palette(int which)
        {
            if (which == 1)
            {
                return new Color[]
                {
                    Rgb(0xFF, 0xFF, 0xFF), Rgb(0xF1, 0xF3, 0xF4), Rgb(0xDA, 0xDC, 0xE0), Rgb(0x20, 0x21, 0x24),
                    Rgb(0x3C, 0x46, 0x50), Rgb(0x5F, 0x63, 0x68), Rgb(0x0F, 0x76, 0x6E), Rgb(0x0F, 0x76, 0x6E),
                    Rgb(0xFF, 0xFF, 0xFF), Rgb(0xB0, 0x60, 0x00), Rgb(0xE7, 0xF1, 0xF0)
                };
            }
            return new Color[]
            {
                Rgb(0x12, 0x16, 0x1C), Rgb(0x22, 0x28, 0x30), Rgb(0x33, 0x3A, 0x44), Rgb(0xE8, 0xED, 0xF2),
                Rgb(0xAE, 0xB8, 0xC2), Rgb(0x8B, 0x96, 0xA1), Rgb(0x5E, 0xC4, 0xBA), Rgb(0x1F, 0x6F, 0x69),
                Rgb(0xF1, 0xF5, 0xF7), Rgb(0xFD, 0xD6, 0x63), Rgb(0x1E, 0x32, 0x35)
            };
        }

        private Color Rgb(int r, int g, int b) { return new Color(r / 255f, g / 255f, b / 255f, 1f); }

        private string Hex(Color color)
        {
            return "#" + HexByte(color.r) + HexByte(color.g) + HexByte(color.b);
        }

        private string HexByte(float channel)
        {
            int value = Mathf.Clamp(Mathf.RoundToInt(channel * 255f), 0, 255);
            return HexDigits.Substring(value / 16, 1) + HexDigits.Substring(value % 16, 1);
        }
    }
}
