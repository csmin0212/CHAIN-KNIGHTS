using System;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Client.Menu;
using ChainKnights.Client.Net;
using ChainKnights.Client.UI;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 공유 로비 「길드 앞 광장」 (Docs/UI_목업_로비.html). 배경 일러스트 위를 32×48 도트 아바타가 걸어 다닌다.
    /// 월드 좌표 = 배경 그림 픽셀(2560×1440, 원점 왼쪽 아래). 서버가 없으면 나와 접수원 NPC만 있는 오프라인 광장.
    /// 장소(길드 홀·게시판·보급소·여관) 앞에서 E를 누르면 해당 화면으로 가고, 돌아오면 같은 자리에 선다.
    /// 이름표·말풍선·E 프롬프트는 화면 해상도 층(HUD)에 그린다 (월드는 0.75배라 글씨가 뭉개진다).
    /// </summary>
    public sealed partial class BattleScreen
    {
        private const float LobbyW = 2560, LobbyH = 1440;
        private const float LobbyScale = 1920f / LobbyW;
        private const float WalkSpeed = 260;
        private const float RunSpeed = 430;
        private const float AvatarW = 128, AvatarH = 192;
        private const float InteractRadius = 170;

        /// <summary>걸을 수 있는 자갈 바닥 (월드 좌표, 발끝 기준).</summary>
        private static readonly Vector2[] LobbyFloor =
        {
            new Vector2(717, 1018), new Vector2(1920, 1018), new Vector2(1997, 851), new Vector2(2112, 710), new Vector2(2253, 608), new Vector2(2534, 390),
            new Vector2(2509, 0), new Vector2(384, 0), new Vector2(320, 288), new Vector2(422, 570), new Vector2(538, 774), new Vector2(640, 877),
        };

        private sealed class LobbyPoi
        {
            public string Key, Icon;
            public Vector2 Pin, Trigger;
            public Action Open;
            public RectTransform Marker;
            public float Phase;
        }

        private sealed class LobbyActor
        {
            public string Name, Sub;
            public Job Job;
            public bool IsMe, IsNpc;
            public Vector2 Pos, Target;
            public int PeerId = -1; // 서버의 다른 사람이면 그 번호
            public int Facing; // 0 아래 1 왼쪽 2 오른쪽 3 위 (시트 줄 순서)
            public bool Moving, Running;
            public float Anim;
            public RectTransform Root, Shadow, Bubble, Tag;
            public Image Image;
            public Text BubbleText;
            public float BubbleUntil;
            public Sprite[] Frames; // 16장: 줄 × 4프레임
            public Sprite[] RunFrames; // 달리기 시트 (없으면 null)
        }

        private RectTransform lobbyWorld, lobbyHud, lobbyLabels, lobbyPrompt, lobbyPlayers, lobbyMenu;
        private Text lobbyPromptText, lobbyChatLog, lobbyStatus, lobbyChatNote;
        private InputField lobbyChatInput;
        private bool lobbyActive, lobbyPlayersHidden;
        private Vector2 lobbyPos = new Vector2(1280, 560);
        private int lobbyFacing;
        private LobbyActor lobbyMe;
        private readonly List<LobbyActor> lobbyActors = new List<LobbyActor>();
        private readonly List<LobbyPoi> lobbyPois = new List<LobbyPoi>();
        private readonly List<string> lobbyChat = new List<string>();
        private LobbyPoi lobbyNear;
        private Vector2 lobbyAutoMove; // 확인용 실행이 넣는 입력
        private static readonly Dictionary<string, Sprite[]> lobbySheets = new Dictionary<string, Sprite[]>();

        /// <summary>메인 화면 = 광장. 접수대 타일 메뉴는 Esc 메뉴의 「접수대 메뉴」로 간다.</summary>
        private void ShowHome() => ShowLobby();

        private void ShowLobby()
        {
            ClearScreens();
            ApplyBackground(Art.Get("Backgrounds/bg_lobby") != null ? "Backgrounds/bg_lobby" : "Backgrounds/bg_title");
            Sound.Music("bgm_lobby");
            lobbyActive = true;
            lobbyActors.Clear();
            lobbyPois.Clear();
            lobbyNear = null;
            lobbyPlayers = null;

            // 월드: 배경 그림 크기 그대로 두고 화면에 맞춰 줄인다 (16:9 기준)
            lobbyWorld = Ui.Rect(battleLayer, "LobbyWorld");
            lobbyWorld.At(0.5f, 0.5f, 0, 0, LobbyW, LobbyH);
            lobbyWorld.localScale = Vector3.one * LobbyScale;

            BuildLobbyPois();
            BuildLobbyHud();
            // 접수원 NPC: 길드 홀 문 앞 계단 오른쪽
            var clerk = AddLobbyActor(L.T("tut.clerk").Split('·')[0].Trim(), L.T("lobby.clerkSub"), Job.Priest, new Vector2(1500, 930), isNpc: true);
            clerk.Facing = 0;
            lobbyMe = AddLobbyActor(profile.Name, L.F("lobby.tag", CardText.JobName(myJob), profile.AdventurerLevel) + " · " + L.T("lobby.me"), myJob, lobbyPos, isMe: true);
            lobbyMe.Facing = lobbyFacing;
            ConnectPlaza();
            RebuildPlazaActors();
            RefreshLobbyPlayers();
            if (PlazaOnline)
            {
                plaza.Send(new ChainKnights.Core.Net.Packets.C2S_SetPosition { x = lobbyPos.x, y = lobbyPos.y, facing = (sbyte)lobbyFacing }.Serialize());
                SendPlazaStatus(0);
            }

            if (lobbyChat.Count == 0)
            {
                lobbyChat.Add(L.T("lobby.sysWelcome"));
                if (plaza == null)
                    lobbyChat.Add(L.T("lobby.sysOffline"));
            }
            RefreshLobbyChat();
            UpdateLobby();
        }

        /// <summary>월드(배경 픽셀, 원점 왼쪽 아래) → HUD 화면 좌표(원점 가운데).</summary>
        private static Vector2 LobbyScreen(Vector2 world) => world * LobbyScale - new Vector2(960, 540);

        // ───────────────────────── 장소 ─────────────────────────

        private void BuildLobbyPois()
        {
            void Add(string key, string icon, Vector2 pin, Vector2 trigger, Action open)
            {
                var poi = new LobbyPoi { Key = key, Icon = icon, Pin = pin, Trigger = trigger, Open = open, Phase = lobbyPois.Count * 0.9f };
                poi.Marker = BuildLobbyMarker(poi);
                lobbyPois.Add(poi);
            }
            Add("guild", "Lobby/lobby_quest_board", new Vector2(1280, 1300), new Vector2(1280, 960), ShowQuestCounter);
            Add("board", "Icons/icon_signal_chain", new Vector2(1720, 1140), new Vector2(1760, 940), ShowPlaza);
            Add("supply", "Gacha/gacha_chest", new Vector2(266, 870), new Vector2(470, 740), ShowGacha);
            Add("inn", "Cards/card_back", new Vector2(2267, 1040), new Vector2(2180, 760), ShowDeck);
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

        private LobbyActor AddLobbyActor(string name, string sub, Job job, Vector2 pos, bool isMe = false, bool isNpc = false)
        {
            var actor = new LobbyActor { Name = name, Sub = sub, Job = job, IsMe = isMe, IsNpc = isNpc, Pos = pos, Facing = 0 };
            actor.Frames = LobbySheet(isNpc ? "clerk" : Ui.JobKey(job));
            actor.RunFrames = LobbySheet((isNpc ? "clerk" : Ui.JobKey(job)) + "_run");
            var shadow = Ui.Circle(lobbyWorld, "Shadow", Color.black.WithAlpha(0.35f));
            shadow.rectTransform.anchorMin = shadow.rectTransform.anchorMax = Vector2.zero;
            shadow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            shadow.rectTransform.sizeDelta = new Vector2(100, 26);
            shadow.raycastTarget = false;
            actor.Shadow = shadow.rectTransform;

            var root = Ui.Rect(lobbyWorld, "Actor_" + name);
            root.anchorMin = root.anchorMax = Vector2.zero;
            root.pivot = new Vector2(0.5f, 0);
            root.sizeDelta = new Vector2(AvatarW, AvatarH);
            actor.Root = root;
            var image = Ui.Rect(root, "Sprite").gameObject.AddComponent<Image>();
            image.rectTransform.Fill();
            image.raycastTarget = false;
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

            // 말풍선 (채팅)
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

        private void PlaceLobbyActor(LobbyActor actor)
        {
            actor.Root.anchoredPosition = actor.Pos;
            actor.Shadow.anchoredPosition = actor.Pos + new Vector2(0, 4);
            var head = LobbyScreen(actor.Pos + new Vector2(0, AvatarH));
            actor.Tag.anchoredPosition = head + new Vector2(0, 6);
            actor.Bubble.anchoredPosition = head + new Vector2(0, 118);
            if (actor.Frames != null)
            {
                int frame = actor.Moving ? (int)actor.Anim % 4 : 1;
                var sheet = actor.Moving && actor.Running && actor.RunFrames != null ? actor.RunFrames : actor.Frames;
                actor.Image.sprite = sheet[actor.Facing * 4 + frame];
            }
        }

        private void LobbySay(LobbyActor actor, string text)
        {
            actor.BubbleText.text = text;
            float width = Mathf.Clamp(text.Length * 14 + 40, 100, 460);
            actor.Bubble.sizeDelta = new Vector2(width, 44);
            actor.Bubble.gameObject.SetActive(true);
            actor.BubbleUntil = Time.unscaledTime + 4.5f;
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

            // 걷기
            var move = Vector2.zero;
            if (!typing && !settingsOpen && lobbyMenu == null)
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
            }
            if (move == Vector2.zero) move = lobbyAutoMove;
            if (move.sqrMagnitude > 1) move.Normalize();
            lobbyMe.Moving = move != Vector2.zero;
            lobbyMe.Running = lobbyMe.Moving && !typing && ((keyboard != null && keyboard.leftShiftKey.isPressed) || (pad != null && pad.rightTrigger.ReadValue() > 0.5f));
            if (lobbyMe.Moving)
            {
                lobbyMe.Facing = Mathf.Abs(move.x) >= Mathf.Abs(move.y) ? (move.x < 0 ? 1 : 2) : (move.y > 0 ? 3 : 0);
                var step = move * (lobbyMe.Running ? RunSpeed : WalkSpeed) * dt;
                var target = lobbyMe.Pos + step;
                if (InsideFloor(target)) lobbyMe.Pos = target;
                else if (InsideFloor(lobbyMe.Pos + new Vector2(step.x, 0))) lobbyMe.Pos += new Vector2(step.x, 0);
                else if (InsideFloor(lobbyMe.Pos + new Vector2(0, step.y))) lobbyMe.Pos += new Vector2(0, step.y);
                lobbyMe.Anim += dt * (lobbyMe.Running ? 12 : 8);
                lobbyPos = lobbyMe.Pos;
                lobbyFacing = lobbyMe.Facing;
            }
            SendPlazaMove();
            InterpolatePeers(dt);

            // 가까운 장소와 E
            LobbyPoi near = null;
            float best = InteractRadius;
            foreach (var poi in lobbyPois)
            {
                float d = Vector2.Distance(lobbyMe.Pos, poi.Trigger);
                if (d < best) { best = d; near = poi; }
                poi.Marker.anchoredPosition = poi.Pin + new Vector2(0, Mathf.Sin(Time.unscaledTime * 3.2f + poi.Phase) * 6);
            }
            if (near != lobbyNear)
            {
                lobbyNear = near;
                lobbyPrompt.gameObject.SetActive(near != null);
                if (near != null)
                {
                    lobbyPromptText.text = $"<color=#F4D67B><b> E </b></color>  {L.T("lobby.prompt." + near.Key)}";
                    StartCoroutine(Pop(lobbyPrompt));
                }
            }
            if (near != null && !typing && lobbyMenu == null && keyboard != null && (keyboard.eKey.wasPressedThisFrame || (pad != null && pad.buttonSouth.wasPressedThisFrame)))
            {
                Sound.Play("sfx_button");
                near.Open();
                return;
            }

            // 채팅·목록·메뉴 키
            if (keyboard != null && !typing && lobbyMenu == null)
            {
                if (keyboard.enterKey.wasPressedThisFrame)
                {
                    lobbyChatInput.ActivateInputField();
                    lobbyChatInput.Select();
                }
                if (keyboard.tabKey.wasPressedThisFrame)
                {
                    lobbyPlayersHidden = !lobbyPlayersHidden;
                    if (lobbyPlayers != null)
                        lobbyPlayers.gameObject.SetActive(!lobbyPlayersHidden);
                }
                if (keyboard.escapeKey.wasPressedThisFrame && !settingsOpen)
                    OpenLobbyMenu();
            }
            else if (keyboard != null && typing && keyboard.escapeKey.wasPressedThisFrame)
                lobbyChatInput.DeactivateInputField();

            // 그리기: 아래(앞)에 있는 사람이 위에 그려지게 y 내림차순
            foreach (var actor in lobbyActors.OrderByDescending(a => a.Pos.y))
            {
                PlaceLobbyActor(actor);
                actor.Shadow.SetAsLastSibling();
                actor.Root.SetAsLastSibling();
                if (actor.Bubble.gameObject.activeSelf && Time.unscaledTime > actor.BubbleUntil)
                    actor.Bubble.gameObject.SetActive(false);
            }
            if (lobbyPrompt.gameObject.activeSelf)
                lobbyPrompt.anchoredPosition = LobbyScreen(lobbyMe.Pos + new Vector2(0, AvatarH)) + new Vector2(0, 70);
        }

        private static bool InsideFloor(Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = LobbyFloor.Length - 1; i < LobbyFloor.Length; j = i++)
            {
                var a = LobbyFloor[i];
                var b = LobbyFloor[j];
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside;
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
            var title = Ui.Heading(place.transform, L.T("lobby.title"), Ui.H2 - 2, Ui.GoldHi, TextAnchor.UpperLeft);
            title.rectTransform.TopLeft(16, 26, 340, 30);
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
            lobbyChatNote = Ui.Label(inputBox.transform, PlazaOnline ? "" : L.T("lobby.chatCommands"), Ui.Caption, Ui.Dim.WithAlpha(0.7f), TextAnchor.MiddleRight);
            lobbyChatNote.rectTransform.Inset(0, 0, 12, 0);
            lobbyChatNote.raycastTarget = false;

            // 오른쪽 아래: 조작
            float x = 0;
            var keys = new[] { ("WASD", L.T("lobby.key.move")), ("Shift", L.T("lobby.key.run")), ("E", L.T("lobby.key.interact")), ("Enter", L.T("lobby.key.chat")), ("Tab", L.T("lobby.key.players")), ("Esc", L.T("lobby.key.menu")) };
            var hints = Ui.Rect(lobbyHud, "Keys");
            hints.BottomRight(24, 24, 620, 30);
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
            if (lobbyChatNote != null)
                lobbyChatNote.text = PlazaOnline ? "" : L.T("lobby.chatCommands");
            lobbyStatus.text = PlazaOnline
                ? $"<color=#7CCF95>●</color> {L.F("lobby.online", plaza.Address, plazaPeers.Count + 1)}"
                : plaza != null && plaza.State == PlazaLink.LinkState.Connecting
                    ? $"<color=#E0B64A>●</color> {L.F("lobby.connecting", plaza.Address)}"
                    : $"<color=#9A9AA6>●</color> {L.T("lobby.offline")}";
        }

        private void SubmitLobbyChat(string text)
        {
            text = (text ?? "").Trim();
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
            AddLobbyChat($"<color=#F4D67B><b>{lobbyMe.Name}</b></color>: {text}");
            LobbySay(lobbyMe, text);
            Sound.Play("sfx_memo", "sfx_button", 0.5f);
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
                lobbyChatLog.text = string.Join("\n", lobbyChat.Skip(Mathf.Max(0, lobbyChat.Count - 6)));
        }

        // ───────────────────────── Esc 메뉴 ─────────────────────────

        private void OpenLobbyMenu()
        {
            if (lobbyMenu != null)
                return;
            lobbyMenu = Ui.Rect(overlayLayer, "LobbyMenu").Fill();
            Ui.Backdrop(lobbyMenu, 0.6f, blockClicks: true);
            var panel = Ui.Frame(lobbyMenu, "Panel");
            ((RectTransform)panel.transform.parent).At(0.5f, 0.5f, 0, 0, 420, 350);
            var title = Ui.Heading(panel.transform, L.T("lobby.menu.title"), Ui.H2, Ui.GoldHi, TextAnchor.MiddleCenter);
            title.rectTransform.TopLeft(0, 20, 404, 40);
            void Close()
            {
                if (lobbyMenu != null) Destroy(lobbyMenu.gameObject);
                lobbyMenu = null;
            }
            var resume = Ui.PrimaryButton(panel.transform, L.T("lobby.menu.resume"), Ui.Body, Close, out _);
            ((RectTransform)resume.transform).TopLeft(32, 84, 340, 48);
            var desk = Ui.FrameButton(panel.transform, L.T("lobby.menu.desk"), Ui.Body, () => { Close(); ShowDesk(); }, out _);
            ((RectTransform)desk.transform).TopLeft(32, 144, 340, 48);
            var settings = Ui.FrameButton(panel.transform, L.T("lobby.menu.settings"), Ui.Body, () => { Close(); OpenSettings(null); }, out _);
            ((RectTransform)settings.transform).TopLeft(32, 204, 340, 48);
            var toTitle = Ui.FrameButton(panel.transform, L.T("lobby.menu.toTitle"), Ui.Body, () => { Close(); LeaveCoop(); LeavePlaza(); ShowTitle(); }, out var toTitleLabel);
            toTitleLabel.color = Ui.Danger;
            ((RectTransform)toTitle.transform).TopLeft(32, 264, 340, 48);
            float openedAt = Time.unscaledTime;
            lobbyMenu.gameObject.AddComponent<EscapeToClose>().OnEscape = () => { if (Time.unscaledTime - openedAt > 0.15f) Close(); };
        }
    }
}
