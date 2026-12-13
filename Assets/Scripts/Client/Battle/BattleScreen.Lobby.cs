using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Client.Menu;
using ChainKnights.Client.Net;
using ChainKnights.Client.UI;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Profile;
using ChainKnights.Core.Text;
using ChainKnights.Core.Town;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 마을(세계 허브, Docs/설계_마을.md · UI_목업_마을.html). 큰 맵 위를 32×48 도트 아바타가 걸어 다니고 카메라가 따라온다.
    /// 월드 좌표 = 맵 그림 픽셀(원점 왼쪽 아래). 맵·NPC·의뢰·상자·출구는 Core.Town.TownData, 대사는 TownScript.
    /// 장소(길드 홀·게시판·보급소·여관) 앞에서 E면 그 화면으로, NPC 앞에서 E면 할 일 목록(옥토패스식), 고르면
    /// NPC 옆에 카드가 펼쳐지는 대화(BattleScreen.Dialogue.cs). 서버가 있으면 같은 맵의 다른 사람이 보인다 (PlazaNet.cs).
    /// 이름표·말풍선·머리 위 표식·E 프롬프트는 화면 해상도 층(HUD)에 그린다.
    /// </summary>
    public sealed partial class BattleScreen
    {
        // 걷기 · 달리기 (월드 px/초). 사람 키 192px 기준 걷기는 초당 키의 두 배, 달리기(Shift)는 세 배 남짓.
        // 처음의 260 · 430은 넓은 맵에서 답답했다 (걸어서 맵을 건너는 데 15초).
        private const float WalkSpeed = 400;
        private const float RunSpeed = 620;
        // 출발 · 멈춤에 걸리는 시간(초): 아주 짧게 붙여 뚝뚝 끊기지 않게 하되 미끄러지지는 않게
        private const float StartTime = 0.08f, StopTime = 0.06f;
        // 걸음 한 프레임에 가는 거리: 빨리 갈수록 발도 빨리 움직인다
        private const float StrideLength = 40;
        private Vector2 lobbyVel, lobbyLook;
        private bool lobbyAutoRun; // 확인용 실행이 넣는 달리기
        // 도트 32×48을 3배로 (마을 그림과 같은 배율, 1도트 = 3px)
        private const float AvatarW = 96, AvatarH = 144;
        private const float InteractRadius = 170;
        /// <summary>숨은 상자는 이 거리 안에 오거나 탐문 힌트를 들은 뒤에만 보인다.</summary>
        private const float RevealRadius = 240;

        private sealed class LobbyPoi
        {
            public string Key, Icon;
            public Vector2 Pin, Trigger;
            public Action Open;
            public RectTransform Marker;
            public float Phase;
            public TownNpc Npc;
            public TownThing Thing;
            public string Prompt;
        }

        private sealed class LobbyActor
        {
            public string Name, Sub;
            public Job Job;
            public bool IsMe, IsNpc;
            public TownNpc Npc;
            public Vector2 Pos, Target;
            public Vector2 Home; // NPC가 서성이다 돌아오는 자리
            public bool Wanders;
            public float WanderAt;
            public int PeerId = -1; // 서버의 다른 사람이면 그 번호
            public int Facing; // 0 아래 1 왼쪽 2 오른쪽 3 위 (시트 줄 순서)
            public bool Moving, Running;
            public float Anim;
            public RectTransform Root, Shadow, Bubble, Tag;
            public Image Image, MarkerIcon;
            public Text BubbleText, Marker;
            public float BubbleUntil;
            public Sprite[] Frames; // 16장: 줄 × 4프레임
            public Sprite[] RunFrames; // 달리기 시트 (없으면 null)
            public float RunScale = 1f; // 달리기 시트의 그림이 걷기보다 작게 그려졌으면 그만큼 키운다
        }

        private sealed class ThingView
        {
            public TownThing Thing;
            public RectTransform Root, Sparkle;
            public Image Icon;
            public float Phase;
        }

        private RectTransform lobbyWorld, lobbyHud, lobbyLabels, lobbyPrompt, lobbyPlayers, lobbyMenu, townList;
        private Text lobbyPromptText, lobbyChatLog, lobbyStatus, lobbyChatNote, lobbyTitle;
        private InputField lobbyChatInput;
        private bool lobbyActive, lobbyPlayersHidden, lobbyTraveling;
        private Vector2 lobbyPos = new Vector2(1920, 690);
        private Vector2 lobbyCam;
        private int lobbyFacing;
        private LobbyActor lobbyMe, lobbyClerk;
        private TownMap townMap;
        private string townMapId = "plaza";
        private Vector2[] lobbyFloor;
        private readonly List<LobbyActor> lobbyActors = new List<LobbyActor>();
        private readonly List<LobbyPoi> lobbyPois = new List<LobbyPoi>();
        private readonly List<ThingView> lobbyThings = new List<ThingView>();
        private readonly List<string> lobbyChat = new List<string>();
        private LobbyPoi lobbyNear;
        private bool lobbyChatWasEmpty = true;
        private Vector2 lobbyAutoMove; // 확인용 실행이 넣는 입력
        private static readonly Dictionary<string, Sprite[]> lobbySheets = new Dictionary<string, Sprite[]>();
        private static readonly Dictionary<string, float> lobbySheetHeights = new Dictionary<string, float>();

        private float LobbyScale => (townMap != null ? townMap.Scale : 1f) * lobbyZoom;

        // 월드 확대 · 축소: 마우스 휠, - / = (또는 키패드 - / +). 0.75 ~ 1.5배, 이 PC에 남는다
        private const float ZoomMin = 0.75f, ZoomMax = 1.5f, ZoomStep = 0.125f;
        private float lobbyZoom = Mathf.Clamp(PlayerPrefs.GetFloat("town.zoom", 1f), ZoomMin, ZoomMax);

        private void UpdateZoom(Keyboard keyboard)
        {
            float step = 0;
            var mouse = Mouse.current;
            if (mouse != null)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (wheel > 0.1f) step = ZoomStep;
                else if (wheel < -0.1f) step = -ZoomStep;
            }
            if (keyboard != null)
            {
                if (keyboard.equalsKey.wasPressedThisFrame || keyboard.numpadPlusKey.wasPressedThisFrame) step = ZoomStep;
                if (keyboard.minusKey.wasPressedThisFrame || keyboard.numpadMinusKey.wasPressedThisFrame) step = -ZoomStep;
            }
            if (step == 0)
                return;
            float next = Mathf.Clamp(lobbyZoom + step, ZoomMin, ZoomMax);
            if (Mathf.Approximately(next, lobbyZoom))
                return;
            lobbyZoom = next;
            PlayerPrefs.SetFloat("town.zoom", lobbyZoom);
            if (lobbyWorld != null)
                lobbyWorld.localScale = Vector3.one * LobbyScale;
            UpdateCamera(0, true);
        }
        /// <summary>서버에 보내는 맵 번호 (TownData.Maps 순서).</summary>
        private int TownMapIndex
        {
            get
            {
                for (int i = 0; i < TownData.Maps.Count; i++)
                    if (TownData.Maps[i].Id == townMapId) return i;
                return 0;
            }
        }

        private void ShowHome() => ShowLobby();

        private void ShowLobby()
        {
            ClearScreens();
            ApplyBackground("-"); // 맵 그림은 월드 안에 있다. 바깥은 어둡게.
            lobbyActive = true;
            dialogue = null;
            townList = null;
            lobbyTraveling = false;
            lobbyWorld = null;
            lobbyPlayers = null;
            lobbyActors.Clear();
            lobbyPois.Clear();
            lobbyThings.Clear();
            lobbyNear = null;
            proseOpen = false;
            objectiveChip = objectiveArrow = walkHint = null;
            MigrateTownQuests();

            BuildLobbyHud();
            BuildTownWorld(townMapId, lobbyPos, lobbyFacing);
            ConnectPlaza();
            // 처음 온 사람: 촌장이 말을 건다 (의뢰 줄기의 첫 손잡이)
            if (townMapId == "plaza" && !TownProgress.Has(profile, "intro") && TownScript.Get("intro") != null)
                StartDialogue("intro", TownData.Npc("olga"));
            if (PlazaOnline)
            {
                SendPlazaPosition();
                SendPlazaStatus(0);
            }

            if (lobbyChat.Count == 0)
            {
                lobbyChat.Add(L.T("lobby.sysWelcome"));
            }
            RefreshLobbyChat();
            UpdateLobby();
        }

        /// <summary>월드(맵 픽셀, 원점 왼쪽 아래) → HUD 화면 좌표(원점 가운데). 카메라가 보는 점이 화면 가운데.</summary>
        private Vector2 LobbyScreen(Vector2 world) => (world - lobbyCam) * LobbyScale;

        // ───────────────────────── 맵 ─────────────────────────

        /// <summary>맵 하나를 세운다 (월드 층과 그 위의 모든 것). 맵을 옮길 때는 HUD는 두고 이것만 다시 부른다.</summary>
        private void BuildTownWorld(string mapId, Vector2 at, int facing)
        {
            foreach (var actor in lobbyActors.ToList())
                DestroyLobbyActor(actor);
            lobbyActors.Clear();
            foreach (var peer in plazaPeers.Values)
                peer.Actor = null;
            lobbyPois.Clear();
            lobbyThings.Clear();
            lobbyNear = null;
            lobbyClerk = null;
            if (lobbyWorld != null)
                Destroy(lobbyWorld.gameObject);
            if (lobbyPrompt != null)
                lobbyPrompt.gameObject.SetActive(false);

            townMapId = mapId;
            townMap = TownData.Map(mapId) ?? TownData.Maps[0];
            townMapId = townMap.Id;
            lobbyFloor = new Vector2[townMap.Floor.Length / 2];
            for (int i = 0; i < lobbyFloor.Length; i++)
                lobbyFloor[i] = new Vector2(townMap.Floor[i * 2], townMap.Floor[i * 2 + 1]);
            Sound.Music(townMap.Music);
            if (lobbyTitle != null)
                lobbyTitle.text = TownTitle();

            lobbyWorld = Ui.Rect(battleLayer, "TownWorld");
            lobbyWorld.anchorMin = lobbyWorld.anchorMax = new Vector2(0.5f, 0.5f);
            lobbyWorld.pivot = Vector2.zero;
            lobbyWorld.sizeDelta = new Vector2(townMap.Width, townMap.Height);
            lobbyWorld.localScale = Vector3.one * LobbyScale;
            if (!BuildTownScene(townMap))
            {
                var ground = Ui.Rect(lobbyWorld, "Map").gameObject.AddComponent<Image>();
                ground.rectTransform.Fill();
                ground.raycastTarget = false;
                if (!Art.TryApply(ground, townMap.Background, Color.white))
                    ground.color = Ui.Hex("#2A3A2E");
                ground.preserveAspect = false;
            }

            BuildLobbyPois();
            BuildTownThings();
            foreach (var npc in TownData.Npcs.Where(n => n.Map == townMapId))
                AddTownNpc(npc);
            StagePrologueActors();

            BuildExitSigns();
            BuildExitPois();
            lobbyPos = at;
            lobbyFacing = facing;
            // 등록 전(프롤로그)엔 파티 이름이 없으니 머리 위엔 대표 이름
            string myName = MyPlazaName();
            lobbyMe = AddLobbyActor(myName, L.F("lobby.tag", CardText.JobName(myJob), profile.AdventurerLevel) + " · " + L.T("lobby.me"), myJob, lobbyPos, isMe: true);
            lobbyMe.Facing = facing;
            RebuildPlazaActors();
            RefreshLobbyPlayers();
            UpdateCamera(0, true);
            RefreshTownMarkers();
            RefreshTownThings();
            RefreshObjective();
        }

        /// <summary>왼쪽 위 장소 이름 + 시간대 (「길드 앞 광장 · 저녁」).</summary>
        private string TownTitle() => L.T(townMap.NameKey) + " · " + L.T("town.time." + CurrentTimeOfDay().ToString().ToLowerInvariant());

        /// <summary>머리 위 이름: 등록 전(프롤로그)엔 대표 이름, 그 뒤엔 파티 이름. 서버에도 이 이름으로 알린다.</summary>
        private string MyPlazaName() =>
            autoPlazaName ?? (TownProgress.Has(profile, "pro:start") && !TownProgress.Has(profile, "pro:registered") ? Ui.CharacterName(myJob) : profile.Name);

        /// <summary>자동 협동 시험(-coopmatch)에서만: 창마다 다른 광장 이름.</summary>
        private string autoPlazaName;

        /// <summary>
        /// 시간대. 광장 서버에 붙어 있으면 서버 시계로 정한다 (모든 PC가 같은 낮·저녁·밤, 5분마다 한 칸).
        /// 혼자일 때는 지금처럼 이긴 전투 · 여관에서 쉰 수로 돈다.
        /// </summary>
        private TimeOfDay CurrentTimeOfDay()
        {
            if (PlazaOnline && plazaClockKnown)
            {
                double now = plazaClockAtConnect + (Time.realtimeSinceStartupAsDouble - plazaClockLocalAt);
                return (TimeOfDay)(int)(System.Math.Floor(now / TownPhaseSeconds) % 3);
            }
            return TownProgress.TimeOfDay(profile);
        }

        private const double TownPhaseSeconds = 300;

        /// <summary>출구마다 「E → 가는 곳」. 출구 한가운데(맵 안쪽으로 조금 당긴 자리)에 다가가면 뜬다.</summary>
        private void BuildExitPois()
        {
            foreach (var exit in townMap.Exits)
            {
                var to = TownData.Map(exit.ToMap);
                if (to == null) continue;
                var target = exit;
                var center = new Vector2(exit.X + exit.W / 2, exit.Y + exit.H / 2);
                center.x = Mathf.Clamp(center.x, 60, townMap.Width - 60);
                center.y = Mathf.Clamp(center.y, 50, townMap.Height - 60);
                lobbyPois.Add(new LobbyPoi
                {
                    Key = "exit:" + exit.ToMap, Trigger = center, Phase = lobbyPois.Count * 0.9f,
                    Prompt = L.F("town.exitPrompt", L.T(to.NameKey)),
                    Open = () => { if (!lobbyTraveling) StartCoroutine(Travel(target)); },
                });
            }
        }

        /// <summary>출구마다 가는 곳 이름을 작게 (쯔꾸르 표지판처럼). 저녁 막 위에 둔다.</summary>
        private void BuildExitSigns()
        {
            var parent = townGlow != null ? (Transform)townGlow : lobbyWorld;
            foreach (var exit in townMap.Exits)
            {
                var to = TownData.Map(exit.ToMap);
                if (to == null) continue;
                var sign = Ui.Label(parent, L.T(to.NameKey), Ui.Small, Ui.GoldHi, TextAnchor.MiddleCenter, bold: true);
                sign.rectTransform.anchorMin = sign.rectTransform.anchorMax = Vector2.zero;
                sign.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                sign.rectTransform.sizeDelta = new Vector2(320, 30);
                sign.rectTransform.anchoredPosition = new Vector2(exit.X + exit.W / 2, exit.Y + exit.H / 2 + (exit.H > 100 ? 0 : 36));
                sign.AddOutline(0.85f, 1.5f);
                sign.raycastTarget = false;
            }
        }

        private void UpdateCamera(float dt, bool snap)
        {
            if (lobbyWorld == null || lobbyMe == null)
                return;
            float s = LobbyScale;
            float hw = 960 / s, hh = 540 / s;
            // 가는 쪽을 조금 앞서 본다 (멈추면 천천히 가운데로 돌아온다)
            if (snap)
                lobbyVel = Vector2.zero;
            lobbyLook = snap ? Vector2.zero : Vector2.Lerp(lobbyLook, lobbyVel * 0.28f, 1 - Mathf.Exp(-3f * dt));
            var target = lobbyMe.Pos + new Vector2(0, AvatarH * 0.5f) + lobbyLook;
            target.x = townMap.Width <= hw * 2 ? townMap.Width / 2 : Mathf.Clamp(target.x, hw, townMap.Width - hw);
            target.y = townMap.Height <= hh * 2 ? townMap.Height / 2 : Mathf.Clamp(target.y, hh, townMap.Height - hh);
            lobbyCam = snap ? target : Vector2.Lerp(lobbyCam, target, 1 - Mathf.Exp(-9f * dt));
            // 화면 px에 맞춰 놓는다 (반 픽셀에 걸치면 그림이 번진다)
            lobbyWorld.anchoredPosition = new Vector2(Mathf.Round(-lobbyCam.x * s), Mathf.Round(-lobbyCam.y * s));
        }

        /// <summary>출구 위에 서면 맵을 옮긴다: 어두워지고, 다음 맵에 서고, 밝아진다. 연결은 유지된다.</summary>
        private IEnumerator Travel(TownExit exit)
        {
            lobbyTraveling = true;
            lobbyMe.Moving = false;
            SendPlazaMove();
            var veil = Ui.Box(overlayLayer, "TravelVeil", Ui.Ink.WithAlpha(0), 1);
            veil.rectTransform.Fill(inset: -200);
            veil.transform.SetAsLastSibling();
            yield return Tween(0.22f, t => veil.color = Ui.Ink.WithAlpha(t));
            BuildTownWorld(exit.ToMap, new Vector2(exit.ArriveX, exit.ArriveY), exit.ArriveFacing);
            SendPlazaPosition();
            Toast(L.T(townMap.NameKey));
            veil.transform.SetAsLastSibling();
            yield return Tween(0.25f, t => veil.color = Ui.Ink.WithAlpha(1 - t));
            Destroy(veil.gameObject);
            lobbyTraveling = false;
        }

        /// <summary>확인용 실행이 쓴다: 바로 다른 맵의 한 자리에 선다.</summary>
        private void TravelTo(string mapId, Vector2 at, int facing)
        {
            BuildTownWorld(mapId, at, facing);
            SendPlazaPosition();
        }

        // ───────────────────────── 장소 ─────────────────────────

        private void BuildLobbyPois()
        {
            void Add(string key, string icon, Vector2 pin, Vector2 trigger, Action open)
            {
                var poi = new LobbyPoi { Key = key, Icon = icon, Pin = pin, Trigger = trigger, Open = open, Phase = lobbyPois.Count * 0.9f, Prompt = L.T("lobby.prompt." + key) };
                poi.Marker = pin == Vector2.zero ? null : BuildLobbyMarker(poi); // 핀 자리가 없으면 다가갔을 때 안내만
                lobbyPois.Add(poi);
            }
            // 좌표는 TownScenes 기준점 ×3. 길드 홀 문은 출구(실내로)라 표식이 없다
            if (townMapId == "plaza")
            {
                // 보급소·여관·대장간·집은 문(출구)으로 들어간다
                Add("board", "Icons/icon_signal_chain", new Vector2(2700, 1380), new Vector2(2700, 1230), () => ShowPlazaFrom(ShowHome));
            }
            else if (townMapId == "fairy")
                Add("dungeon", "Icons/icon_cat_dungeon", new Vector2(1920, 1560), new Vector2(1920, 1420), () => OpenQuestCounterAt(QuestCategory.Dungeon, ShowHome));
            else if (townMapId == "gate")
                Add("boss", "Icons/icon_cat_boss", new Vector2(1920, 1290), new Vector2(1920, 1150), () => OpenQuestCounterAt(QuestCategory.Boss, ShowHome));
            else if (townMapId == "summit")
                Add("raid", "Icons/icon_cat_raid", new Vector2(1920, 1380), new Vector2(1920, 1200), () => OpenQuestCounterAt(QuestCategory.Raid, ShowHome));
            else if (townMapId == "inn")
            {
                Add("deck", "Cards/card_back", Vector2.zero, new Vector2(300, 720), () => ShowDeck(ShowHome));
                Add("stairs", null, Vector2.zero, new Vector2(144, 800), () => Toast(L.T("town.toast.stairs")));
            }
            else if (townMapId == "supply")
                Add("chest", "Gacha/gacha_chest", Vector2.zero, new Vector2(1152, 600), () => ShowGacha(ShowHome));
            else if (townMapId == "smithy")
                Add("forge", "Icons/icon_kind_physical", Vector2.zero, new Vector2(1152, 600), () => ShowCollection(ShowHome));
            else if (townMapId == "hall")
            {
                // 실내에는 핀을 띄우지 않는다 (들어온 사람 눈에 접수대·게시판이 보인다). 다가가면 안내만
                // 프롤로그: 게시판(과 접수대)은 쪽지 장면으로, 등록 뒤 정찰 중이면 접수대는 마르그리트에게 말 걸기
                var stage = Stage();
                var clerk = TownData.Npc("clerk");
                Action desk = stage == ProStage.Walk ? () => StartDialogue("pro.board", clerk)
                    : stage == ProStage.Sortie ? () => StartDialogue(TownScript.StartFor(clerk, profile, myJob), clerk)
                    : (Action)ShowDesk;
                Add("guild", "Lobby/lobby_quest_board", Vector2.zero, new Vector2(1152, 600), desk);
                Add("board", "Icons/icon_signal_chain", Vector2.zero, new Vector2(1800, 780), stage == ProStage.Walk ? desk : () => ShowPlazaFrom(ShowHome));
                if (stage == ProStage.Walk)
                    lobbyPois[lobbyPois.Count - 1].Prompt = L.T("pro.prompt.board");
                // 2층 계단은 그림뿐: 올라가 보려는 손님에게 한 줄
                Add("stairs", null, Vector2.zero, new Vector2(144, 800), () => Toast(L.T("town.toast.stairs")));
            }
        }

        private RectTransform BuildLobbyMarker(LobbyPoi poi)
        {
            var marker = Ui.Rect(lobbyWorld, "Poi_" + poi.Key);
            marker.anchorMin = marker.anchorMax = Vector2.zero;
            marker.pivot = new Vector2(0.5f, 0);
            marker.sizeDelta = new Vector2(420, 120);
            marker.anchoredPosition = poi.Pin;
            var pin = Ui.Circle(marker, "Pin", Ui.Ink);
            pin.rectTransform.At(0.5f, 1, 0, -6, 56, 56);
            pin.raycastTarget = false;
            var ring = Ui.Rect(pin.transform, "Ring").gameObject.AddComponent<Image>();
            ring.sprite = UiSprites.Ring(6);
            ring.color = Ui.Gold;
            ring.rectTransform.Fill();
            ring.raycastTarget = false;
            string poiIcon = "Icons/icon_poi_" + poi.Key;
            var icon = Ui.Icon(pin.transform, Art.Get(poiIcon) != null ? poiIcon : poi.Icon, 32);
            if (icon != null)
                icon.rectTransform.At(0.5f, 0.5f, 0, 0, 32, 32);
            else
                Ui.Label(pin.transform, "◆", Ui.H3, Ui.GoldHi, TextAnchor.MiddleCenter, bold: true).rectTransform.Fill();
            pin.AddShadow(0.6f, 4);

            string name = L.T("lobby.poi." + poi.Key);
            var plate = Ui.Plate(marker, "Name", 0.9f, 4, Ui.Ink, Ui.GoldDark);
            float width = name.Length * 17 + 30;
            plate.rectTransform.At(0.5f, 1, 0, -68, width, 32);
            plate.raycastTarget = false;
            Ui.Label(plate.transform, name, Ui.Small + 2, Ui.GoldHi, TextAnchor.MiddleCenter, bold: true).rectTransform.Fill();
            return marker;
        }

        // ───────────────────────── NPC · 상자 · 이스터에그 ─────────────────────────

        private static Color NpcTint(string key)
        {
            switch (key)
            {
                case "harley": return Ui.Hex("#F0C9A0");
                case "olga": return Ui.Hex("#B9B4D6");
                case "pip": return Ui.Hex("#A8D8B0");
                case "born": return Ui.Hex("#B7C3D8");
                case "ines": return Ui.Hex("#C9D6A3");
                case "farmer": return Ui.Hex("#D9C79A");
                case "guard": return Ui.Hex("#AAB8CC");
                case "innkeeper": return Ui.Hex("#E0B0A0");
                case "shopkeeper": return Ui.Hex("#B8D4E8");
                case "smith": return Ui.Hex("#C8B49A");
                case "hermit": return Ui.Hex("#B0B8A0");
                case "scholar": return Ui.Hex("#D8C8F0");
                case "hunter": return Ui.Hex("#B89878");
                default: return Color.white;
            }
        }

        private void AddTownNpc(TownNpc npc)
        {
            var actor = AddLobbyActor(npc.Name, npc.Role, Job.None, new Vector2(npc.X, npc.Y), isNpc: true, sheet: npc.SpriteKey);
            actor.Npc = npc;
            actor.Facing = npc.Facing;
            actor.Home = actor.Target = actor.Pos;
            // 카운터 뒤에 선 사람은 제자리, 나머지는 몇 걸음씩 서성인다
            actor.Wanders = npc.Key != "clerk" && npc.Key != "innkeeper" && npc.Key != "shopkeeper" && npc.Key != "smith";
            actor.WanderAt = Time.unscaledTime + UnityEngine.Random.Range(2f, 6f);
            var marker = Ui.Label(lobbyLabels, "", Ui.H2, Ui.GoldHi, TextAnchor.LowerCenter, bold: true);
            marker.rectTransform.anchorMin = marker.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            marker.rectTransform.sizeDelta = new Vector2(60, 44);
            marker.rectTransform.pivot = new Vector2(0.5f, 0);
            marker.AddOutline(0.95f, 2);
            marker.raycastTarget = false;
            actor.Marker = marker;
            var markerIcon = Ui.Rect(marker.transform, "MarkerIcon").gameObject.AddComponent<Image>();
            markerIcon.rectTransform.At(0.5f, 0, 0, 18, 30, 30);
            markerIcon.raycastTarget = false;
            markerIcon.gameObject.SetActive(false);
            actor.MarkerIcon = markerIcon;
            if (npc.Key == "clerk")
                lobbyClerk = actor;
            lobbyPois.Add(new LobbyPoi
            {
                Key = "npc:" + npc.Key, Npc = npc, Trigger = actor.Pos + new Vector2(0, -20),
                // 이름 · 역할은 머리 위 이름표가 이미 보여 준다. 안내는 E가 하는 일만
                Prompt = L.T("lobby.prompt.talk"), Open = () => OpenInteractList(npc),
            });
        }

        /// <summary>머리 위 표식: ! 의뢰, ? 대표 고유 행동, ~ 새로 할 말(금빛 말풍선), … 잡담. 진행이 바뀔 때마다.</summary>
        private void RefreshTownMarkers()
        {
            foreach (var actor in lobbyActors)
                if (actor.Npc != null && actor.Marker != null)
                {
                    string mark = TownProgress.Marker(profile, actor.Npc, myJob);
                    string key = mark == "!" ? "quest" : mark == "?" ? "talk" : "chat";
                    bool fresh = mark == "~";
                    var sprite = string.IsNullOrEmpty(mark) ? null : Art.Get("Icons/mark_" + key);
                    actor.Marker.text = sprite == null ? mark : "";
                    if (actor.MarkerIcon != null)
                    {
                        actor.MarkerIcon.sprite = sprite;
                        actor.MarkerIcon.gameObject.SetActive(sprite != null);
                        actor.MarkerIcon.color = fresh ? Ui.GoldHi : Color.white;
                        actor.MarkerIcon.rectTransform.localScale = Vector3.one * (fresh ? 1.25f : 1f);
                    }
                }
        }

        private void BuildTownThings()
        {
            foreach (var thing in TownData.Things.Where(t => t.Map == townMapId))
            {
                var view = new ThingView { Thing = thing, Phase = lobbyThings.Count * 1.3f };
                var root = Ui.Rect(lobbyWorld, "Thing_" + thing.Key);
                root.anchorMin = root.anchorMax = Vector2.zero;
                root.pivot = new Vector2(0.5f, 0);
                root.sizeDelta = new Vector2(96, 110);
                root.anchoredPosition = new Vector2(thing.X, thing.Y);
                view.Root = root;
                if (thing.Kind == TownThingKind.Chest)
                {
                    var shadow = Ui.Circle(root, "Shadow", Color.black.WithAlpha(0.3f));
                    shadow.rectTransform.At(0.5f, 0, 0, 2, 70, 18);
                    shadow.raycastTarget = false;
                    var icon = Ui.Icon(root, Art.Get("Lobby/chest_closed") != null ? "Lobby/chest_closed" : "Gacha/gacha_chest", 64);
                    if (icon != null)
                    {
                        icon.rectTransform.At(0.5f, 0, 0, 8, 64, 64);
                        icon.raycastTarget = false;
                        view.Icon = icon;
                    }
                    var spark = Ui.Label(root, "◆", Ui.Small, Ui.GoldHi, TextAnchor.MiddleCenter, bold: true);
                    spark.rectTransform.At(0.5f, 0, 28, 70, 24, 24);
                    spark.AddOutline(0.8f, 1.5f);
                    spark.raycastTarget = false;
                    view.Sparkle = spark.rectTransform;
                }
                else if (thing.Key == "cat")
                {
                    // 자리 표시: 노란 고양이 (Lobby/cat.png가 오면 그것으로)
                    var cat = Ui.Icon(root, "Lobby/cat", 48);
                    if (cat != null)
                        cat.rectTransform.At(0.5f, 0, 0, 2, 48, 48);
                    else
                    {
                        var body = Ui.Box(root, "Body", Ui.Hex("#E8C25A"), 10);
                        body.rectTransform.At(0.5f, 0, 0, 4, 40, 24);
                        body.raycastTarget = false;
                        var head = Ui.Box(root, "Head", Ui.Hex("#E8C25A"), 8);
                        head.rectTransform.At(0.5f, 0, 18, 18, 22, 22);
                        head.raycastTarget = false;
                        var ear = Ui.Diamond(head.transform, Ui.Hex("#E8C25A"), 12);
                        ear.rectTransform.anchoredPosition = new Vector2(-6, 12);
                        var ear2 = Ui.Diamond(head.transform, Ui.Hex("#E8C25A"), 12);
                        ear2.rectTransform.anchoredPosition = new Vector2(6, 12);
                        var eye = Ui.Box(head.transform, "Eye", Ui.Hex("#2B2A33"), 2);
                        eye.rectTransform.At(0.5f, 0.5f, -4, 1, 3, 5);
                        var eye2 = Ui.Box(head.transform, "Eye2", Ui.Hex("#2B2A33"), 2);
                        eye2.rectTransform.At(0.5f, 0.5f, 4, 1, 3, 5);
                    }
                }
                else if (thing.Key == "statue" && townMap.Scene == null)
                {
                    var stone = Ui.Box(root, "Stone", Ui.Hex("#6E7480"), 6);
                    stone.rectTransform.At(0.5f, 0, 0, 0, 70, 30);
                    stone.raycastTarget = false;
                    var fig = Ui.Box(root, "Figure", Ui.Hex("#858B98"), 10);
                    fig.rectTransform.At(0.5f, 0, 0, 28, 46, 70);
                    fig.raycastTarget = false;
                    var sign = Ui.Plate(root, "Sign", 1f, 2, Ui.Paper, Ui.GoldDark);
                    sign.rectTransform.At(0.5f, 0, 44, 14, 36, 22);
                    sign.raycastTarget = false;
                }
                lobbyThings.Add(view);
                lobbyPois.Add(new LobbyPoi
                {
                    Key = "thing:" + thing.Key, Thing = thing, Trigger = new Vector2(thing.X, thing.Y),
                    Prompt = L.T(thing.Kind == TownThingKind.Chest ? "town.prompt.chest" : "town.prompt.look"), Open = () => UseThing(thing),
                });
            }
        }

        private bool ThingUsable(TownThing thing)
        {
            var view = lobbyThings.FirstOrDefault(v => v.Thing == thing);
            if (view == null || !view.Root.gameObject.activeSelf)
                return false;
            return thing.Kind != TownThingKind.Chest || !TownProgress.ChestOpened(profile, thing);
        }

        private void RefreshTownThings()
        {
            foreach (var v in lobbyThings)
            {
                bool opened = v.Thing.Kind == TownThingKind.Chest && TownProgress.ChestOpened(profile, v.Thing);
                bool hidden = v.Thing.Hidden && !opened && !TownProgress.Hinted(profile, townMapId)
                    && lobbyMe != null && Vector2.Distance(lobbyMe.Pos, new Vector2(v.Thing.X, v.Thing.Y)) > RevealRadius;
                if (v.Root.gameObject.activeSelf == hidden)
                    v.Root.gameObject.SetActive(!hidden);
                if (v.Icon != null)
                    v.Icon.color = opened ? Color.white.WithAlpha(0.45f) : Color.white;
                if (v.Sparkle != null)
                {
                    v.Sparkle.gameObject.SetActive(!opened);
                    v.Sparkle.anchoredPosition = new Vector2(26 + Mathf.Sin(Time.unscaledTime * 2.1f + v.Phase) * 6, 54 + Mathf.Cos(Time.unscaledTime * 2.7f + v.Phase) * 6);
                    v.Sparkle.localScale = Vector3.one * (0.7f + 0.3f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f + v.Phase)));
                }
            }
        }

        private void UseThing(TownThing thing)
        {
            if (thing.Kind == TownThingKind.Chest)
            {
                if (TownProgress.ChestOpened(profile, thing))
                    return;
                TownProgress.Set(profile, "chest:" + thing.Key);
                string got = GrantTownReward(thing.Gold, thing.Materials, thing.Tokens, thing.CardId);
                Toast(L.F("town.toast.chest", got));
                Sound.Play("sfx_reward", "sfx_button");
                ProfileStore.Save(profile);
                RefreshTownThings();
                var view = lobbyThings.FirstOrDefault(v => v.Thing == thing);
                if (view != null)
                    StartCoroutine(Pop(view.Root));
                return;
            }
            TownProgress.Set(profile, "egg:" + thing.Key);
            if (TownProgress.StoryUnlocked(profile) && !TownProgress.Has(profile, "eggs:story"))
            {
                // 여덟 개째: 촌장이 들려줄 이야기가 생긴다 (대화가 끝나면 알려 준다)
                TownProgress.Set(profile, "eggs:story");
                StartCoroutine(StoryHint());
            }
            ProfileStore.Save(profile);
            StartDialogue(thing.Node, null, new Vector2(thing.X, thing.Y + 40));
        }

        private IEnumerator StoryHint()
        {
            yield return new WaitUntil(() => dialogue == null || !lobbyActive);
            if (!lobbyActive) yield break;
            yield return new WaitForSeconds(0.3f);
            Toast(L.T("town.toast.story"));
            Sound.Play("sfx_memo", "sfx_button", 0.6f);
            RefreshTownMarkers();
        }

        /// <summary>골드·재료·증표·카드를 더하고 「골드 +300 · 강화 재료 +2」 꼴로 돌려준다.</summary>
        private string GrantTownReward(int gold, int materials, int tokens, int cardId)
        {
            var parts = new List<string>();
            if (gold > 0) { profile.Gold += gold; parts.Add($"{L.T("home.gold")} +{gold:N0}"); }
            if (materials > 0) { profile.Materials += materials; parts.Add($"{L.T("home.materials")} +{materials}"); }
            if (tokens > 0) { profile.Tokens += tokens; parts.Add($"{L.T("home.tokens")} +{tokens}"); }
            if (cardId != 0 && CardCatalog.TryGet(cardId, out var card))
            {
                profile.AddCard(cardId);
                parts.Add(card.Name);
            }
            return parts.Count > 0 ? string.Join(" · ", parts) : L.T("town.toast.nothing");
        }

        // ───────────────────────── 아바타 ─────────────────────────

        private static Sprite[] LobbySheet(string key)
        {
            if (lobbySheets.TryGetValue(key, out var frames))
                return frames;
            var texture = Resources.Load<Texture2D>("Art/Lobby/lobby_sprite_" + key);
            if (texture == null)
            {
                lobbySheets[key] = null;
                return null;
            }
            texture.filterMode = FilterMode.Point;
            frames = new Sprite[16];
            for (int row = 0; row < 4; row++)
                for (int col = 0; col < 4; col++)
                    frames[row * 4 + col] = Sprite.Create(texture, new Rect(col * 32, texture.height - (row + 1) * 48, 32, 48), new Vector2(0.5f, 0), 100, 0, SpriteMeshType.FullRect);
            lobbySheets[key] = frames;
            return frames;
        }

        /// <summary>
        /// 시트에서 사람이 실제로 그려진 높이(픽셀, 16칸 중 가장 큰 것). 걷기 시트와 달리기 시트의 키를 맞추는 데 쓴다.
        /// 텍스처가 읽기 전용이라 RenderTexture로 복사해 읽는다. 못 읽으면 0.
        /// </summary>
        private static float SheetFigureHeight(string key)
        {
            if (lobbySheetHeights.TryGetValue(key, out var cached))
                return cached;
            float best = 0;
            var texture = Resources.Load<Texture2D>("Art/Lobby/lobby_sprite_" + key);
            if (texture != null)
            {
                try
                {
                    var rt = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32);
                    var was = RenderTexture.active;
                    Graphics.Blit(texture, rt);
                    RenderTexture.active = rt;
                    var copy = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
                    copy.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
                    RenderTexture.active = was;
                    RenderTexture.ReleaseTemporary(rt);
                    var px = copy.GetPixels32();
                    int w = copy.width, h = copy.height;
                    for (int row = 0; row < 4; row++)
                        for (int col = 0; col < 4; col++)
                        {
                            int top = -1, bottom = -1;
                            for (int y = 0; y < 48; y++)
                            {
                                bool any = false;
                                int py = h - (row + 1) * 48 + y; // 아래에서 위로
                                for (int x = 0; x < 32 && !any; x++)
                                    any = px[py * w + col * 32 + x].a > 24;
                                if (!any) continue;
                                if (bottom < 0) bottom = y;
                                top = y;
                            }
                            if (top >= 0)
                                best = Mathf.Max(best, top - bottom + 1);
                        }
                    Destroy(copy);
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"lobby sheet height {key}: {e.Message}");
                }
            }
            lobbySheetHeights[key] = best;
            return best;
        }

        private LobbyActor AddLobbyActor(string name, string sub, Job job, Vector2 pos, bool isMe = false, bool isNpc = false, string sheet = null)
        {
            var actor = new LobbyActor { Name = name, Sub = sub, Job = job, IsMe = isMe, IsNpc = isNpc, Pos = pos, Facing = 0 };
            string key = sheet ?? (isNpc ? "clerk" : Ui.JobKey(job));
            actor.Frames = LobbySheet(key);
            actor.RunFrames = LobbySheet(key + "_run");
            if (actor.RunFrames != null)
            {
                // 달리기 시트가 걷기보다 작게 그려져 있으면(키가 들쭉날쭉) 그 비율만큼 키워 발을 맞춘다
                float walkH = SheetFigureHeight(key), runH = SheetFigureHeight(key + "_run");
                if (walkH > 0 && runH > 0)
                    actor.RunScale = Mathf.Clamp(walkH / runH, 0.8f, 1.25f);
            }
            var tint = Color.white;
            if (actor.Frames == null && isNpc)
            {
                // 아직 시트가 없는 마을 사람: 접수원 시트를 색만 바꿔 세운다 (에셋_목록 §10)
                actor.Frames = LobbySheet("clerk");
                tint = NpcTint(key);
            }
            var shadow = Ui.Circle(lobbyWorld, "Shadow", Color.black.WithAlpha(0.35f));
            shadow.rectTransform.anchorMin = shadow.rectTransform.anchorMax = Vector2.zero;
            shadow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            shadow.rectTransform.sizeDelta = new Vector2(72, 18);
            shadow.raycastTarget = false;
            actor.Shadow = shadow.rectTransform;

            var root = Ui.Rect(lobbyWorld, "Actor_" + name);
            root.anchorMin = root.anchorMax = Vector2.zero;
            root.pivot = new Vector2(0.5f, 0);
            root.sizeDelta = new Vector2(AvatarW, AvatarH);
            actor.Root = root;
            var image = Ui.Rect(root, "Sprite").gameObject.AddComponent<Image>();
            image.rectTransform.Fill();
            image.rectTransform.pivot = new Vector2(0.5f, 0); // 발 기준으로 키운다
            image.raycastTarget = false;
            image.color = tint;
            if (actor.Frames == null)
            {
                image.sprite = UiSprites.Rounded(8);
                image.type = Image.Type.Sliced;
                image.color = isNpc ? Ui.Hex("#2B3550") : Ui.JobColor(job);
            }
            actor.Image = image;

            // 이름표
            var tagRoot = Ui.Rect(lobbyLabels, "Tag_" + name);
            tagRoot.sizeDelta = new Vector2(400, 44);
            tagRoot.pivot = new Vector2(0.5f, 0);
            var nameLabel = Ui.Label(tagRoot, name, Ui.Body, isMe ? Ui.GoldHi : Color.white, TextAnchor.LowerCenter, bold: true);
            nameLabel.rectTransform.Fill(0, 0.45f, 1, 1);
            nameLabel.AddOutline(0.95f, 1.5f);
            nameLabel.raycastTarget = false;
            var subLabel = Ui.Label(tagRoot, sub, Ui.Caption, Color.white.WithAlpha(0.9f), TextAnchor.UpperCenter);
            subLabel.rectTransform.Fill(0, 0, 1, 0.45f);
            subLabel.AddOutline(0.9f, 1);
            subLabel.raycastTarget = false;
            actor.Tag = tagRoot;

            // 말풍선 (채팅·혼잣말)
            var bubble = Ui.Rect(lobbyLabels, "Bubble_" + name);
            bubble.pivot = new Vector2(0.5f, 0);
            bubble.sizeDelta = new Vector2(240, 44);
            var bubbleBg = Ui.Box(bubble, "Bg", Ui.Memo, 10);
            bubbleBg.rectTransform.Fill();
            bubbleBg.raycastTarget = false;
            bubbleBg.AddShadow(0.5f, 3);
            var tail = Ui.Rect(bubble, "Tail").gameObject.AddComponent<Image>();
            tail.sprite = UiSprites.SpeechTail;
            tail.color = Ui.Memo;
            tail.rectTransform.At(0.5f, 0, 0, -6, 20, 14);
            tail.raycastTarget = false;
            actor.Bubble = bubble;
            actor.BubbleText = Ui.Label(bubble, "", Ui.Small, Ui.PaperInk, TextAnchor.MiddleCenter, bold: true);
            actor.BubbleText.rectTransform.Fill(inset: 6);
            actor.BubbleText.raycastTarget = false;
            bubble.gameObject.SetActive(false);

            lobbyActors.Add(actor);
            PlaceLobbyActor(actor);
            return actor;
        }

        private void DestroyLobbyActor(LobbyActor actor)
        {
            if (actor.Root != null) Destroy(actor.Root.gameObject);
            if (actor.Shadow != null) Destroy(actor.Shadow.gameObject);
            if (actor.Tag != null) Destroy(actor.Tag.gameObject);
            if (actor.Bubble != null) Destroy(actor.Bubble.gameObject);
            if (actor.Marker != null) Destroy(actor.Marker.gameObject);
            lobbyActors.Remove(actor);
        }

        private void PlaceLobbyActor(LobbyActor actor)
        {
            // 정수 px에 놓는다 (반 픽셀에 걸치면 도트가 번진다). 도트 칸(4px)에 맞추면 프레임마다 4 · 8px씩
            // 불규칙하게 튀어서, 매끄럽게 따라오는 카메라 앞에서 사람이 떨려 보였다.
            var dot = new Vector2(Mathf.Round(actor.Pos.x), Mathf.Round(actor.Pos.y));
            actor.Root.anchoredPosition = dot;
            actor.Shadow.anchoredPosition = dot + new Vector2(0, 4);
            var head = LobbyScreen(actor.Pos + new Vector2(0, AvatarH));
            actor.Tag.anchoredPosition = head + new Vector2(0, 6);
            actor.Bubble.anchoredPosition = head + new Vector2(0, 118);
            if (actor.Marker != null)
                actor.Marker.rectTransform.anchoredPosition = head + new Vector2(0, 52 + Mathf.Sin(Time.unscaledTime * 3f + actor.Pos.x * 0.01f) * 5);
            if (actor.Frames != null)
            {
                int frame = actor.Moving ? (int)actor.Anim % 4 : 1;
                bool running = actor.Moving && actor.Running && actor.RunFrames != null;
                var sheet = running ? actor.RunFrames : actor.Frames;
                actor.Image.sprite = sheet[actor.Facing * 4 + frame];
                actor.Image.rectTransform.localScale = running ? new Vector3(actor.RunScale, actor.RunScale, 1) : Vector3.one;
            }
        }

        private void LobbySay(LobbyActor actor, string text, float seconds = 4.5f)
        {
            actor.BubbleText.text = text;
            float width = Mathf.Clamp(text.Length * 14 + 40, 100, 460);
            int lines = Mathf.Max(1, Mathf.CeilToInt(text.Length * 14f / 420f));
            actor.Bubble.sizeDelta = new Vector2(width, 22 + lines * 22);
            actor.Bubble.gameObject.SetActive(true);
            actor.BubbleUntil = Time.unscaledTime + seconds;
            StartCoroutine(Pop(actor.Bubble));
        }

        // ───────────────────────── 매 프레임 ─────────────────────────

        private void UpdateLobby()
        {
            if (!lobbyActive || lobbyWorld == null)
                return;
            float dt = Time.deltaTime;
            bool typing = lobbyChatInput != null && lobbyChatInput.isFocused;
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            // 빈 채팅 칸에서 걷기 키 · E를 누르면 채팅을 닫고 그대로 걷는다.
            // Enter를 「확인」으로 누른 손님이 채팅 칸에 갇혀 못 움직이는 일이 있었다 (몽키 테스트에서 찾음)
            if (typing && keyboard != null && lobbyChatWasEmpty
                && (keyboard.wKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame
                    || keyboard.eKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame
                    || keyboard.leftArrowKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame))
            {
                lobbyChatInput.text = "";
                lobbyChatInput.DeactivateInputField();
                if (UnityEngine.EventSystems.EventSystem.current != null)
                    UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
                typing = false;
            }
            lobbyChatWasEmpty = lobbyChatInput == null || string.IsNullOrEmpty(lobbyChatInput.text);
            if (UpdateWorldMap(keyboard, pad))
                return;
            if (!(lobbyChatInput != null && lobbyChatInput.isFocused) && dialogue == null && lobbyMenu == null && !settingsOpen)
                UpdateZoom(keyboard);
            bool busy = typing || settingsOpen || lobbyMenu != null || townList != null || dialogue != null || lobbyTraveling || proseOpen;

            // 걷기
            var move = Vector2.zero;
            if (!busy)
            {
                if (keyboard != null)
                {
                    if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) move.x -= 1;
                    if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) move.x += 1;
                    if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) move.y += 1;
                    if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) move.y -= 1;
                }
                if (pad != null && move == Vector2.zero)
                {
                    var stick = pad.leftStick.ReadValue();
                    if (stick.magnitude > 0.25f) move = stick;
                }
                if (move == Vector2.zero) move = lobbyAutoMove;
            }
            if (move.sqrMagnitude > 1) move.Normalize();
            bool wantsMove = move != Vector2.zero;
            lobbyMe.Running = wantsMove && !typing && (lobbyAutoRun || (keyboard != null && keyboard.leftShiftKey.isPressed) || (pad != null && pad.rightTrigger.ReadValue() > 0.5f));
            float speed = lobbyMe.Running ? RunSpeed : WalkSpeed;
            // 짧게 붙었다 짧게 서는 속도 (키를 떼면 0.06초 안에 선다)
            lobbyVel = Vector2.MoveTowards(lobbyVel, move * speed, (wantsMove ? speed / StartTime : RunSpeed / StopTime) * dt);
            lobbyMe.Moving = lobbyVel.sqrMagnitude > 1f;
            if (wantsMove)
            {
                // 대각선이면 보던 쪽을 유지한다 (두 방향 사이에서 얼굴이 깜빡이지 않게)
                int across = move.x < 0 ? 1 : 2, along = move.y > 0 ? 3 : 0;
                bool diagonal = Mathf.Abs(move.x) > 0.3f && Mathf.Abs(move.y) > 0.3f;
                if (!diagonal || (lobbyMe.Facing != across && lobbyMe.Facing != along))
                    lobbyMe.Facing = Mathf.Abs(move.x) >= Mathf.Abs(move.y) ? across : along;
            }
            if (!lobbyMe.Moving)
                lobbyMe.Anim = 0;
            if (lobbyMe.Moving)
            {
                var step = lobbyVel * dt;
                var before = lobbyMe.Pos;
                var target = lobbyMe.Pos + step;
                if (InsideFloor(target)) lobbyMe.Pos = target;
                else if (InsideFloor(lobbyMe.Pos + new Vector2(step.x, 0))) { lobbyMe.Pos += new Vector2(step.x, 0); lobbyVel.y = 0; }
                else if (InsideFloor(lobbyMe.Pos + new Vector2(0, step.y))) { lobbyMe.Pos += new Vector2(0, step.y); lobbyVel.x = 0; }
                else lobbyVel = Vector2.zero;
                lobbyMe.Anim += (lobbyMe.Pos - before).magnitude / StrideLength;
                lobbyPos = lobbyMe.Pos;
                lobbyFacing = lobbyMe.Facing;
                // 출구는 밟아도 넘어가지 않는다 (실수로 들어가는 일이 잦았다): 가까이 가면 E로 (BuildExitPois)
            }
            SendPlazaMove();
            InterpolatePeers(dt);
            UpdateCamera(dt, false);
            RefreshTownThings();

            // 가까운 것과 E
            LobbyPoi near = null;
            float best = InteractRadius;
            foreach (var poi in lobbyPois)
            {
                if (poi.Thing != null && !ThingUsable(poi.Thing))
                    continue;
                // 서성이는 NPC는 지금 선 자리 기준
                var trigger = poi.Npc != null ? (lobbyActors.FirstOrDefault(x => x.Npc == poi.Npc)?.Pos ?? poi.Trigger) : poi.Trigger;
                float d = Vector2.Distance(lobbyMe.Pos, trigger);
                if (d < best) { best = d; near = poi; }
                if (poi.Marker != null)
                    poi.Marker.anchoredPosition = poi.Pin + new Vector2(0, Mathf.Sin(Time.unscaledTime * 3.2f + poi.Phase) * 6);
            }
            if (busy)
                near = null;
            if (near != lobbyNear)
            {
                lobbyNear = near;
                lobbyPrompt.gameObject.SetActive(near != null);
                if (near != null)
                {
                    lobbyPromptText.text = $"<color=#F4D67B><b> E </b></color>  {near.Prompt}";
                    lobbyPrompt.sizeDelta = new Vector2(Mathf.Clamp(near.Prompt.Length * 15 + 90, 200, 520), 36);
                    StartCoroutine(Pop(lobbyPrompt));
                }
            }
            if (near != null && !busy && keyboard != null && (keyboard.eKey.wasPressedThisFrame || (pad != null && pad.buttonSouth.wasPressedThisFrame)))
            {
                if (near.Npc == null && near.Thing == null)
                    Sound.Play("sfx_button");
                near.Open();
                if (near.Npc == null && near.Thing == null)
                    return;
            }

            // 할 일 목록 · 대화의 키
            if (townList != null && keyboard != null)
            {
                bool fresh = Time.unscaledTime - townListAt < 0.15f; // 목록을 연 E·A가 그대로 첫 줄을 고르지 않게
                bool up = keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame || (pad != null && (pad.dpad.up.wasPressedThisFrame || pad.leftStick.up.wasPressedThisFrame));
                bool down = keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame || (pad != null && (pad.dpad.down.wasPressedThisFrame || pad.leftStick.down.wasPressedThisFrame));
                bool pick = !fresh && (keyboard.enterKey.wasPressedThisFrame || keyboard.eKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame || (pad != null && pad.buttonSouth.wasPressedThisFrame));
                if (keyboard.escapeKey.wasPressedThisFrame || keyboard.qKey.wasPressedThisFrame || (pad != null && pad.buttonEast.wasPressedThisFrame))
                    CloseInteractList();
                else if (up || down)
                    MoveListCursor(down ? 1 : -1);
                else if (pick && townListCursor >= 0 && townListCursor < townListActions.Count)
                    townListActions[townListCursor]?.Invoke();
                else
                {
                    var digits = new[] { keyboard.digit1Key, keyboard.digit2Key, keyboard.digit3Key, keyboard.digit4Key, keyboard.digit5Key };
                    for (int i = 0; i < digits.Length && i < townListActions.Count; i++)
                        if (digits[i].wasPressedThisFrame)
                        {
                            townListActions[i]?.Invoke();
                            break;
                        }
                }
            }
            else if (dialogue != null)
                UpdateDialogue(keyboard, pad);

            // 채팅·목록·메뉴 키
            if (keyboard != null && !busy)
            {
                if (keyboard.enterKey.wasPressedThisFrame)
                {
                    lobbyChatInput.ActivateInputField();
                    lobbyChatInput.Select();
                }
                if (keyboard.mKey.wasPressedThisFrame || (pad != null && pad.selectButton.wasPressedThisFrame))
                    ToggleWorldMap();
                if (keyboard.tabKey.wasPressedThisFrame)
                {
                    lobbyPlayersHidden = !lobbyPlayersHidden;
                    if (lobbyPlayers != null)
                        lobbyPlayers.gameObject.SetActive(!lobbyPlayersHidden);
                }
                if (keyboard.escapeKey.wasPressedThisFrame)
                    OpenLobbyMenu();
            }
            else if (keyboard != null && typing && keyboard.escapeKey.wasPressedThisFrame)
                lobbyChatInput.DeactivateInputField();

            if (dialogue == null && townList == null)
                WanderNpcs(dt);

            // 그리기: 아래(앞)에 있는 사람이 위에 그려지게 y 내림차순 (도트 장면이면 소품과 함께 SortTownScene이 세운다)
            bool sceneSorted = townMap?.Scene != null;
            if (sceneSorted)
                SortTownScene();
            foreach (var actor in lobbyActors.OrderByDescending(a => a.Pos.y))
            {
                PlaceLobbyActor(actor);
                if (!sceneSorted)
                {
                    actor.Shadow.SetAsLastSibling();
                    actor.Root.SetAsLastSibling();
                }
                if (actor.Bubble.gameObject.activeSelf && Time.unscaledTime > actor.BubbleUntil)
                    actor.Bubble.gameObject.SetActive(false);
            }
            if (lobbyPrompt.gameObject.activeSelf)
                lobbyPrompt.anchoredPosition = LobbyScreen(lobbyMe.Pos + new Vector2(0, AvatarH)) + new Vector2(0, 70);
            UpdateObjectiveArrow();
        }

        /// <summary>마을 사람 서성임: 제자리 둘레를 몇 걸음 오간다. 플레이어 가까이로는 가지 않고, 대화 중엔 멈춘다.</summary>
        private void WanderNpcs(float dt)
        {
            const float speed = 110f, radius = 100f;
            foreach (var actor in lobbyActors)
            {
                if (!actor.IsNpc || !actor.Wanders)
                    continue;
                if (actor.Moving)
                {
                    var delta = actor.Target - actor.Pos;
                    float distance = delta.magnitude;
                    if (distance <= 2f || !InsideFloor(actor.Pos + delta.normalized * Mathf.Min(distance, speed * dt)))
                    {
                        actor.Moving = false;
                        actor.WanderAt = Time.unscaledTime + UnityEngine.Random.Range(3f, 7f);
                        continue;
                    }
                    actor.Pos += delta / distance * Mathf.Min(distance, speed * dt);
                    actor.Anim += dt * 6;
                    actor.Facing = Mathf.Abs(delta.x) > Mathf.Abs(delta.y) ? (delta.x < 0 ? 1 : 2) : (delta.y < 0 ? 0 : 3);
                }
                else if (Time.unscaledTime > actor.WanderAt)
                {
                    var target = actor.Home + UnityEngine.Random.insideUnitCircle * radius;
                    if (InsideFloor(target) && (lobbyMe == null || Vector2.Distance(target, lobbyMe.Pos) > 150f))
                    {
                        actor.Target = target;
                        actor.Moving = true;
                    }
                    else
                        actor.WanderAt = Time.unscaledTime + 2f;
                }
            }
        }

        private bool InsideFloor(Vector2 p)
        {
            if (TownBlocked(p))
                return false;
            var floor = lobbyFloor;
            if (floor == null || floor.Length < 3)
                return true;
            bool inside = false;
            for (int i = 0, j = floor.Length - 1; i < floor.Length; j = i++)
            {
                var a = floor[i];
                var b = floor[j];
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside;
        }

        // ───────────────────────── 할 일 목록 (NPC 앞 E) ─────────────────────────

        private readonly List<Action> townListActions = new List<Action>();
        private readonly List<Image> townListRows = new List<Image>();
        private int townListCursor;
        private float townListAt;

        /// <summary>옥토패스식: NPC 이름·역할 아래 할 수 있는 일. 대표 고유 행동은 내 대표가 아니면 잠겨 보인다.</summary>
        private void OpenInteractList(TownNpc npc)
        {
            if (townList != null || dialogue != null)
                return;
            var actor = lobbyActors.FirstOrDefault(a => a.Npc == npc);
            if (actor != null)
                actor.Facing = lobbyMe.Pos.x < actor.Pos.x ? 1 : 2;
            lobbyMe.Moving = false;
            Sound.Play("sfx_button");
            townListActions.Clear();
            townListRows.Clear();
            townListAt = Time.unscaledTime;
            var rows = npc.Actions;
            float h = 86 + rows.Count * 50;
            townList = Ui.Rect(lobbyHud, "InteractList");
            townList.At(0.5f, 0, 0, 236 + h / 2, 560, h);
            var plate = Ui.Plate(townList, "Bg", 0.94f, 8, Ui.Ink, Ui.GoldDark);
            plate.rectTransform.Fill();
            plate.AddShadow(0.6f, 6);
            var name = Ui.Heading(townList, npc.Name, Ui.H3, Ui.GoldHi, TextAnchor.UpperLeft);
            name.rectTransform.TopLeft(22, 14, 320, 30);
            var role = Ui.Label(townList, npc.Role, Ui.Caption, Ui.Dim, TextAnchor.UpperLeft);
            role.rectTransform.TopLeft(22, 48, 320, 18);
            var hint = Ui.Label(townList, L.T("town.list.hint"), Ui.Caption, Ui.Dim, TextAnchor.UpperRight);
            hint.rectTransform.TopRight(22, 22, 260, 18);
            for (int i = 0; i < rows.Count; i++)
            {
                var action = rows[i];
                bool locked = action.Kind == TownActionKind.Hero && action.Hero != myJob;
                var row = Ui.Box(townList, "Row", locked ? Ui.Panel2.WithAlpha(0.45f) : Ui.Panel2, 6);
                row.rectTransform.TopLeft(16, 78 + i * 50, 528, 44);
                var key = Ui.Plate(row.transform, "Key", 1f, 4, locked ? Ui.Panel2 : Ui.Wax, null);
                key.rectTransform.At(0, 0.5f, 25, 0, 30, 28);
                key.raycastTarget = false;
                Ui.Label(key.transform, (i + 1).ToString(), Ui.Small, Color.white, TextAnchor.MiddleCenter, bold: true).rectTransform.Fill();
                string label = L.T(action.LabelKey);
                if (action.Kind == TownActionKind.Hero)
                    label += locked
                        ? $"  <color=#9A9AA6>{L.F("town.list.only", Ui.CharacterName(action.Hero.Value))}</color>"
                        : $"  <color=#F4D67B>{L.T("town.list.hero")}</color>";
                var text = Ui.Label(row.transform, label, Ui.Body, locked ? Ui.Dim : Ui.Text, TextAnchor.MiddleLeft, bold: !locked);
                text.rectTransform.Inset(56, 0, 12, 0);
                text.raycastTarget = false;
                townListRows.Add(row);
                if (locked)
                {
                    row.raycastTarget = false;
                    townListActions.Add(null);
                }
                else
                {
                    var pick = action;
                    Action act = () => PickInteract(npc, pick);
                    Ui.MakeButton(row, act);
                    townListActions.Add(act);
                }
            }
            townListCursor = -1;
            MoveListCursor(1, silent: true); // 첫 줄(잠기지 않은 것)에 커서
            StartCoroutine(Pop(townList));
        }

        /// <summary>목록 커서를 한 칸 (↑↓·십자키). 잠긴 줄은 건너뛰고, 선 줄은 금빛.</summary>
        private void MoveListCursor(int step, bool silent = false)
        {
            int n = townListRows.Count;
            if (n == 0) return;
            int at = townListCursor < 0 ? (step > 0 ? -1 : n) : townListCursor;
            for (int tries = 0; tries < n; tries++)
            {
                at = ((at + step) % n + n) % n;
                if (townListActions[at] != null) break;
            }
            if (townListActions[at] == null) return;
            townListCursor = at;
            for (int i = 0; i < n; i++)
            {
                bool locked = townListActions[i] == null;
                townListRows[i].color = locked ? Ui.Panel2.WithAlpha(0.45f) : i == at ? Ui.GoldDark : Ui.Panel2;
                townListRows[i].rectTransform.localScale = Vector3.one * (i == at ? 1.03f : 1f);
            }
            if (!silent)
                Sound.Play("sfx_card_flip", "sfx_button", 0.25f);
        }

        private void CloseInteractList()
        {
            if (townList != null)
                Destroy(townList.gameObject);
            townList = null;
            townListActions.Clear();
            townListRows.Clear();
        }

        private void PickInteract(TownNpc npc, TownAction action)
        {
            CloseInteractList();
            switch (action.Kind)
            {
                case TownActionKind.Talk:
                    StartDialogue(TownScript.StartFor(npc, profile, myJob), npc);
                    break;
                case TownActionKind.Observe:
                    LobbySay(lobbyMe, TownScript.Observe(npc.Key, myJob), 5.5f);
                    Sound.Play("sfx_memo", "sfx_button", 0.5f);
                    break;
                case TownActionKind.Trade:
                    StartDialogue(npc.Key + ".trade", npc);
                    break;
                case TownActionKind.Rest:
                    OpenRestMenu(npc);
                    break;
                case TownActionKind.Hero:
                {
                    string node = npc.Key + "." + action.Key;
                    if (action.Key == "comfort" && TownProgress.Has(profile, "comfort:" + npc.Key) && TownScript.Get(node + ".again") != null)
                        node += ".again";
                    StartDialogue(node, npc);
                    break;
                }
            }
        }

        // ───────────────────────── 여관: 방에서 쉬기 (대표 바꾸기 · 시간이 흐른다) ─────────────────────────

        /// <summary>네 영웅 중 대표를 고른다. 지금 대표는 첫 줄에 표시. 고르면 잠깐 어두워진 뒤 시간대가 한 칸 돌고 아바타가 바뀐다.</summary>
        private void OpenRestMenu(TownNpc npc)
        {
            if (lobbyMenu != null)
                return;
            void Close()
            {
                if (lobbyMenu != null) Destroy(lobbyMenu.gameObject);
                lobbyMenu = null;
            }
            var items = new List<(string, Action, bool, bool)>();
            foreach (var job in PlayerProfile.Jobs)
            {
                var pick = job;
                string label = $"{Ui.CharacterName(job)} · {CardText.JobName(job)}" + (job == myJob ? $"  <color=#7CC4E2>{L.T("town.rest.now")}</color>" : "");
                items.Add((label, () => { Close(); StartCoroutine(RestAs(npc, pick)); }, false, job == myJob));
            }
            items.Add((L.T("town.rest.back"), Close, false, false));
            lobbyMenu = OpenMenu(L.T("town.rest.title"), Close, items.ToArray());
            var sub = Kit.Label(lobbyMenu.Find("Panel"), L.T("town.rest.sub"), 16, Kit.Dim, look: Kit.Look.Plain);
            sub.rectTransform.TopLeft(104, 66, 600, 22);
        }

        private IEnumerator RestAs(TownNpc npc, Job job)
        {
            bool changed = job != myJob;
            lobbyTraveling = true;
            lobbyMe.Moving = false;
            var veil = Ui.Box(overlayLayer, "RestVeil", Ui.Ink.WithAlpha(0), 1);
            veil.rectTransform.Fill(inset: -200);
            veil.transform.SetAsLastSibling();
            Sound.Play("sfx_memo", "sfx_button", 0.6f);
            yield return Tween(0.5f, t => veil.color = Ui.Ink.WithAlpha(t));
            yield return new WaitForSeconds(0.5f);
            myJob = job;
            profile.MainJob = job;
            profile.RestCount++;
            if (!ProfileStore.ReadOnly)
                ProfileStore.Save(profile);
            // 같은 방에 다시 선다: 시간대 막·등불·내 아바타가 새로 그려진다
            BuildTownWorld(townMapId, lobbyPos, lobbyFacing);
            SendPlazaPosition();
            veil.transform.SetAsLastSibling();
            Toast(changed ? L.F("town.rest.toast", Ui.CharacterName(job)) : TownTitle());
            yield return Tween(0.4f, t => veil.color = Ui.Ink.WithAlpha(1 - t));
            Destroy(veil.gameObject);
            lobbyTraveling = false;
            var keeper = lobbyActors.FirstOrDefault(a => a.Npc == npc);
            if (keeper != null)
                LobbySay(keeper, changed ? "푹 잘 잤어요? …어라, 자고 일어났더니 앞장서는 얼굴이 좀 달라 보이네요." : "벌써 단잠 다 자고 나왔네요. 피로는 좀 풀렸어요?", 4.5f);
            // 프롤로그에서 고르지 않았던 사람을 처음 대표로 고르면 그 사람의 아침을 한 번 (옥토패스의 다른 주인공 1장처럼)
            if (changed && !festival && TownProgress.Has(profile, "pro:start") && !TownProgress.Has(profile, "morning:" + Ui.JobKey(job)))
            {
                TownProgress.Set(profile, "morning:" + Ui.JobKey(job));
                ProfileStore.Save(profile);
                ShowProse(MorningLines(job), null);
            }
        }

        // ───────────────────────── HUD ─────────────────────────

        private void BuildLobbyHud()
        {
            lobbyHud = Ui.Rect(overlayLayer, "LobbyHud").Fill();
            lobbyLabels = Ui.Rect(lobbyHud, "Labels").Fill();

            // 왼쪽 위: 장소와 서버 상태
            var place = Ui.Plate(lobbyHud, "Place", 0.9f, 6, Ui.Ink, Ui.Line);
            place.rectTransform.TopLeft(24, 24, 380, 84);
            place.raycastTarget = false;
            var eyebrow = Ui.Label(place.transform, L.T("lobby.eyebrow"), Ui.Caption, Ui.Gold, TextAnchor.UpperLeft, bold: true);
            eyebrow.rectTransform.TopLeft(16, 10, 300, 14);
            eyebrow.font = Ui.BannerFont;
            lobbyTitle = Ui.Heading(place.transform, townMap != null ? TownTitle() : L.T("lobby.title"), Ui.H2 - 2, Ui.GoldHi, TextAnchor.UpperLeft);
            lobbyTitle.rectTransform.TopLeft(16, 26, 340, 30);
            lobbyStatus = Ui.Label(place.transform, "", Ui.Caption, Ui.Dim, TextAnchor.UpperLeft);
            lobbyStatus.rectTransform.TopLeft(16, 60, 350, 16);
            RefreshLobbyStatus();

            // 왼쪽 아래: 채팅
            var chat = Ui.Rect(lobbyHud, "Chat");
            chat.BottomLeft(24, 24, 520, 196);
            var log = Ui.Plate(chat, "Log", 0.8f, 6, Ui.Ink, Ui.Line);
            log.rectTransform.Fill(0, 0, 1, 1);
            log.rectTransform.offsetMin = new Vector2(0, 44);
            log.raycastTarget = false;
            log.gameObject.AddComponent<RectMask2D>(); // 줄이 넘치면 위가 잘린다 (판 밖으로 새지 않게)
            lobbyChatLog = Ui.Label(log.transform, "", Ui.Small, Ui.Text, TextAnchor.LowerLeft);
            lobbyChatLog.rectTransform.Inset(14, 8, 14, 8);
            lobbyChatLog.lineSpacing = 1.5f;
            lobbyChatLog.raycastTarget = false;
            var inputBox = Ui.Box(chat, "Input", Ui.Ink.WithAlpha(0.95f), 6);
            inputBox.rectTransform.Fill(0, 0, 1, 0);
            inputBox.rectTransform.offsetMax = new Vector2(0, 40);
            var inputLine = Ui.Rect(inputBox.transform, "Line").gameObject.AddComponent<Image>();
            inputLine.sprite = UiSprites.Ring(1);
            inputLine.color = Ui.GoldDark;
            inputLine.rectTransform.Fill();
            inputLine.raycastTarget = false;
            lobbyChatInput = inputBox.gameObject.AddComponent<InputField>();
            var text = Ui.Label(inputBox.transform, "", Ui.Small, Ui.Text, TextAnchor.MiddleLeft);
            text.rectTransform.Inset(14, 0, 14, 0);
            text.supportRichText = false;
            var placeholder = Ui.Label(inputBox.transform, L.T("lobby.chatHint"), Ui.Small, Ui.Dim.WithAlpha(0.7f), TextAnchor.MiddleLeft);
            placeholder.rectTransform.Inset(14, 0, 14, 0);
            lobbyChatInput.textComponent = text;
            lobbyChatInput.placeholder = placeholder;
            lobbyChatInput.characterLimit = 80;
            lobbyChatInput.caretColor = Ui.GoldHi;
            lobbyChatInput.selectionColor = Ui.Gold.WithAlpha(0.5f);
            lobbyChatInput.onSubmit.AddListener(SubmitLobbyChat);
            lobbyChatNote = Ui.Label(inputBox.transform, "", Ui.Caption, Ui.Dim.WithAlpha(0.7f), TextAnchor.MiddleRight);
            lobbyChatNote.rectTransform.Inset(0, 0, 12, 0);
            lobbyChatNote.raycastTarget = false;

            // 오른쪽 아래: 조작
            float x = 0;
            var keys = new[] { ("WASD", L.T("lobby.key.move")), ("Shift", L.T("lobby.key.run")), ("E", L.T("lobby.key.interact")), ("Enter", L.T("lobby.key.chat")), ("Tab", L.T("lobby.key.players")), ("M", L.T("lobby.key.map")), ("Wheel", L.T("lobby.key.zoom")), ("Esc", L.T("lobby.key.menu")) };
            var hints = Ui.Rect(lobbyHud, "Keys");
            hints.BottomRight(24, 24, 700, 30);
            for (int i = keys.Length - 1; i >= 0; i--)
            {
                var (key, label) = keys[i];
                float width = key.Length * 9 + label.Length * 14 + 40;
                var chip = Ui.Plate(hints, "Key", 0.85f, 15, Ui.Ink, Ui.Line);
                chip.rectTransform.anchorMin = chip.rectTransform.anchorMax = new Vector2(1, 0.5f);
                chip.rectTransform.pivot = new Vector2(1, 0.5f);
                chip.rectTransform.anchoredPosition = new Vector2(-x, 0);
                chip.rectTransform.sizeDelta = new Vector2(width, 30);
                chip.raycastTarget = false;
                Ui.Label(chip.transform, $"<color=#F4D67B><b>{key}</b></color>  {label}", Ui.Caption, Ui.Dim, TextAnchor.MiddleCenter).rectTransform.Fill();
                x += width + 8;
            }

            // E 프롬프트 (내 머리 위, 화면 좌표)
            lobbyPrompt = Ui.Rect(lobbyHud, "Prompt");
            lobbyPrompt.sizeDelta = new Vector2(380, 36);
            var promptBg = Ui.Box(lobbyPrompt, "Bg", Ui.Wax, 18);
            promptBg.rectTransform.Fill();
            promptBg.raycastTarget = false;
            promptBg.AddShadow(0.6f, 4);
            lobbyPromptText = Ui.Label(lobbyPrompt, "", Ui.Small, Color.white, TextAnchor.MiddleCenter, bold: true);
            lobbyPromptText.rectTransform.Fill();
            lobbyPromptText.raycastTarget = false;
            lobbyPrompt.gameObject.SetActive(false);
        }

        /// <summary>오른쪽 위 접속자 목록. 사람이 들고 날 때마다 다시 그린다.</summary>
        private void RefreshLobbyPlayers()
        {
            if (lobbyPlayers != null)
                Destroy(lobbyPlayers.gameObject);
            var people = lobbyActors.Where(a => !a.IsNpc).ToList();
            lobbyPlayers = Ui.Rect(lobbyHud, "Players");
            lobbyPlayers.TopRight(24, 24, 300, 44 + 36 * Mathf.Max(1, people.Count));
            var plate = Ui.Plate(lobbyPlayers, "Plate", 0.9f, 6, Ui.Ink, Ui.Line);
            plate.rectTransform.Fill();
            plate.raycastTarget = false;
            var head = Ui.Label(plate.transform, L.T("lobby.players"), Ui.Caption, Ui.Dim, TextAnchor.MiddleLeft);
            head.rectTransform.TopLeft(18, 10, 200, 20);
            var count = Ui.Label(plate.transform, $"{people.Count} / 10", Ui.Caption, Ui.Dim, TextAnchor.MiddleRight);
            count.rectTransform.TopRight(18, 10, 100, 20);
            for (int i = 0; i < people.Count; i++)
            {
                var actor = people[i];
                var row = Ui.Box(plate.transform, "Row", actor.IsMe ? Ui.Gold.WithAlpha(0.12f) : Color.clear, 4);
                row.rectTransform.TopLeft(8, 36 + i * 36, 284, 34);
                row.raycastTarget = false;
                var face = Ui.Rect(row.transform, "Face").gameObject.AddComponent<Image>();
                face.rectTransform.At(0, 0.5f, 22, 2, 24, 36);
                face.raycastTarget = false;
                if (actor.Frames != null) face.sprite = actor.Frames[1];
                else face.color = Ui.JobColor(actor.Job);
                var name = Ui.Label(row.transform, actor.Name, Ui.Small, actor.IsMe ? Ui.GoldHi : Ui.Text, TextAnchor.MiddleLeft, bold: true);
                name.rectTransform.Inset(44, 0, 90, 0);
                int peerState = PlazaStateOf(actor);
                var state = Ui.Label(row.transform, L.T(peerState == 2 ? "lobby.state.battle" : peerState == 1 ? "lobby.state.party" : "lobby.state.plaza"), Ui.Caption,
                    peerState == 2 ? Ui.Wax : peerState == 1 ? Ui.GoldHi : Ui.Dim, TextAnchor.MiddleRight);
                state.rectTransform.Inset(0, 0, 12, 0);
            }
            lobbyPlayers.gameObject.SetActive(!lobbyPlayersHidden);
            RefreshLobbyStatus();
        }

        private void RefreshLobbyStatus()
        {
            if (lobbyStatus == null)
                return;
            lobbyStatus.text = PlazaOnline
                ? $"<color=#7CCF95>●</color> {L.F("lobby.online", plaza.Address, plazaPeers.Count + 1)}"
                : (plaza != null && plaza.State == PlazaLink.LinkState.Connecting) || plazaDiscovery != null
                    ? $"<color=#E0B64A>●</color> {L.F("lobby.connecting", plaza != null ? plaza.Address : "LAN")}"
                    // 한 번도 붙은 적 없으면 그냥 「오프라인」. 붙었다가 끊긴 뒤에만 「다시 연결하는 중」
                    : $"<color=#9A9AA6>●</color> {(plazaLastError != null && plazaWasOnline && !festival ? L.F("lobby.offlineWhy", plazaLastError) : L.T("lobby.offline"))}";
        }

        private void SubmitLobbyChat(string text)
        {
            text = Ui.WithIme(text).Trim();
            lobbyChatInput.text = "";
            lobbyChatInput.DeactivateInputField();
            if (text.Length == 0)
                return;
            if (PlazaOnline)
            {
                // 서버가 모두에게(나 포함) 돌려주면 그때 표시한다
                plaza.Send(new ChainKnights.Core.Net.Packets.C2S_Chat { message = text }.Serialize());
                Sound.Play("sfx_button");
                return;
            }
            AddLobbyChat($"<color=#F4D67B><b>{ChatSafe(lobbyMe.Name)}</b></color>: {ChatSafe(text)}");
            LobbySay(lobbyMe, text);
            Sound.Play("sfx_memo", "sfx_button", 0.5f);
        }

        /// <summary>
        /// 채팅 줄에 넣는 바깥 글(사람이 친 말 · 이름 · 서버 오류 문장)을 한 줄로 만들고 꺾쇠를 바꾼다.
        /// 오류 문장의 줄바꿈이나 누가 친 「&lt;b&gt;」 하나로 색 태그 짝이 깨지면 채팅 전체가 태그째 보였다.
        /// </summary>
        private static string ChatSafe(string text)
        {
            if (string.IsNullOrEmpty(text))
                return "";
            var chars = text.Where(c => !char.IsControl(c)).Select(c => c == '<' ? '‹' : c == '>' ? '›' : c);
            return new string(chars.ToArray()).Trim();
        }

        private void AddLobbyChat(string line)
        {
            lobbyChat.Add(line);
            if (lobbyChat.Count > 60)
                lobbyChat.RemoveAt(0);
            RefreshLobbyChat();
        }

        private void RefreshLobbyChat()
        {
            if (lobbyChatLog != null)
                lobbyChatLog.text = string.Join("\n", lobbyChat.Skip(Mathf.Max(0, lobbyChat.Count - 5)));
        }

        // ───────────────────────── Esc 메뉴 ─────────────────────────

        private void OpenLobbyMenu()
        {
            if (lobbyMenu != null)
                return;
            void Close()
            {
                if (lobbyMenu != null) Destroy(lobbyMenu.gameObject);
                lobbyMenu = null;
            }
            lobbyMenu = OpenMenu(L.T("lobby.menu.title"), Close,
                (L.T("lobby.menu.resume"), Close, false, true),
                (L.T("lobby.menu.map"), () => { Close(); ToggleWorldMap(); }, false, false),
                (L.T("lobby.menu.desk"), () => { Close(); ShowDesk(); }, false, false),
                (L.T("lobby.menu.settings"), () => { Close(); OpenSettings(null); }, false, false),
                (L.T(festival ? "festival.restart" : "lobby.menu.toTitle"), () => { Close(); FestivalRestart(); }, true, false));
        }

        /// <summary>접수원의 한마디: 지금 할 일(다음 의뢰·덱 문제)을 말풍선으로. 대화 「말 걸기」가 끝난 뒤와 확인용 실행이 쓴다.</summary>
        private void TalkToClerk()
        {
            if (lobbyClerk == null)
                return;
            string problem = DeckRules.ValidateAll(profile);
            string text = problem != null ? L.F("home.memoProblem", problem) : HomeScreen.NextMemo(profile);
            LobbySay(lobbyClerk, text, 7f);
            lobbyClerk.Facing = lobbyMe.Pos.x < lobbyClerk.Pos.x ? 1 : 2;
            Sound.Play("sfx_memo", "sfx_button", 0.6f);
        }
    }
}
