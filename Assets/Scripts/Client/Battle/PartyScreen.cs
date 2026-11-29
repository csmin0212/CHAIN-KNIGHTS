using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Client.Net;
using ChainKnights.Client.UI;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Net;
using ChainKnights.Core.Profile;
using ChainKnights.Core.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 파티 모집 리링크풍 (Docs/UI_목업_파티.html, 1.2배).
    /// 입장: 왼쪽 메뉴 띠 둘(방 열기 · 참가하기) + 오른쪽 유리 판(고른 띠의 내용) + 가운데 내 영웅.
    /// 방: 출격 준비와 같은 세로 카드 넷. 위에 플레이어 이름, 아래 준비 띠. 빈자리는 앉을 AI 영웅을 흐리게.
    /// 연결과 규칙은 BattleScreen.Coop이 맡고, 여기서는 그리기만 한다.
    /// </summary>
    public static class PartyScreen
    {
        // ───────────────────────── 입장 ─────────────────────────

        public sealed class EntryView
        {
            public PlayerProfile Profile;
            public Job Job;
            public bool JoinTab;
            public string Address;
            public string Status;
            public IReadOnlyList<(string address, string name)> Recent;
            /// <summary>열린 방 (번호, 호스트 이름, 방 코드). 광장 중계면 번호는 광장 userid, 스팀이면 목록 순번. 없으면 null.</summary>
            public IReadOnlyList<(int id, string name, string code)> Rooms;
            /// <summary>광장 서버에 붙어 있다: 방은 서버 중계로 열리고, 참가는 방 코드나 「열린 방」에서.</summary>
            public bool Relay;
            /// <summary>내가 방을 열면 쓰일 코드 (RoomCode, 광장 번호에서). 광장 번호를 아직 못 받았으면 null.</summary>
            public string Code;
        }

        public sealed class EntryActions
        {
            public Action Host, Join, Back;
            public Action<bool> TabChanged;
            public Action<string> AddressChanged;
            /// <summary>광장에서 고른 방(호스트 userid, 이름)에 들어간다.</summary>
            public Action<int, string> JoinRoomOf;
            public Func<bool> Blocked;
        }

        private const float PanelX = 1212, PanelY = 204, PanelW = 636, PanelH = 672;

        public static void BuildEntry(Transform layer, EntryView view, EntryActions actions)
        {
            string key = Ui.JobKey(view.Job);
            // 접수대 배경 위로 왼쪽 · 오른쪽을 어둡게 (메뉴와 유리 판이 읽히게)
            Kit.Fade(layer, "Shade", Kit.Night, (0, 0.86f), (0.34f, 0.45f), (0.52f, 0.25f), (0.68f, 0.7f), (1, 0.86f)).rectTransform.Fill();
            var art = Art.Get($"Characters/arthur_full_{key}_smile") ?? Art.Get($"Characters/arthur_full_{key}");
            if (art != null)
            {
                var hero = Ui.Rect(layer, "Hero").gameObject.AddComponent<Image>();
                hero.sprite = art;
                hero.raycastTarget = false;
                // 메뉴 띠와 오른쪽 판 사이 가운데(x 880)에 서게
                float h = 1150, w = h * art.rect.width / art.rect.height;
                hero.rectTransform.BottomLeft(880 - w / 2, -150, w, h);
                hero.AddShadow(0.45f, 8);
            }
            Kit.TitleBlock(layer, L.T("plaza.title"), null);

            var panel = Ui.Rect(layer, "Panel");
            panel.TopLeft(PanelX, PanelY, PanelW, PanelH);
            TMP_InputField input = null;
            RectTransform prompts = null;
            bool joinTab = view.JoinTab;

            void ShowTab(bool join)
            {
                joinTab = join;
                Ui.Clear(panel);
                input = join ? JoinPanel(panel, view, actions) : HostPanel(panel, view, actions);
                if (prompts != null)
                    UnityEngine.Object.Destroy(prompts.gameObject);
                Kit.KeyPrompts(layer, ("↑↓", L.T("plaza.keyPick")), ("Enter", L.T(join ? "plaza.join" : "plaza.open")), ("Esc", L.T("plaza.keyDesk")));
                prompts = layer.Find("KeyPrompts") as RectTransform;
                if (prompts != null)
                    prompts.name = "KeyPrompts:" + (join ? "join" : "host");
            }

            var menuRoot = Ui.Rect(layer, "Menu");
            menuRoot.TopLeft(108, 204, KitBand.Width, 400);
            var menu = menuRoot.gameObject.AddComponent<KitMenu>();
            // 주소 칸에 글을 쓰는 동안은 메뉴가 키를 받지 않는다 (W · S · 스페이스가 글자다)
            menu.Blocked = () => (actions.Blocked != null && actions.Blocked()) || (input != null && input.isFocused);
            menu.Back = actions.Back;
            var bands = new[]
            {
                KitBand.Create(menuRoot, "host", L.T("plaza.hostTitle"), L.T("plaza.hostNote"), null, actions.Host),
                KitBand.Create(menuRoot, "join", L.T("plaza.joinTitle"), L.T(view.Relay ? "plaza.joinNoteCode" : "plaza.joinNote"), null, actions.Join),
                KitBand.Create(menuRoot, "back", L.T("plaza.toDesk"), null, null, actions.Back),
            };
            for (int i = 0; i < bands.Length; i++)
            {
                ((RectTransform)bands[i].transform).TopLeft(0, i * 86 + (i == 2 ? 31 : 0), KitBand.Width, KitBand.Height);
                menu.Add(bands[i]);
            }
            menu.Select(joinTab ? 1 : 0, sound: false);
            ShowTab(joinTab);
            menu.OnSelect = index =>
            {
                if (index > 1 || (index == 1) == joinTab)
                    return;
                ShowTab(index == 1);
                actions.TabChanged?.Invoke(joinTab);
            };
            if (joinTab && input != null)
                input.ActivateInputField();
        }

        /// <summary>방 열기 판: 친구에게 불러 줄 주소(같은 공유기의 것이 가장 크게), 연결 안내, 나, 「방 열기」 띠.</summary>
        private static TMP_InputField HostPanel(RectTransform panel, EntryView view, EntryActions actions)
        {
            var glass = Kit.Glass(panel, "Glass", PanelW, PanelH);
            glass.rectTransform.Fill();
            var t = glass.transform;
            float x = 41, w = PanelW - 82;
            if (view.Relay)
            {
                // 광장 서버 중계: 방 코드 4글자를 크게 (친구는 참가하기에 이 코드를 치거나 「열린 방」에서 고른다)
                Kicker(t, "ROOM CODE", x, 36);
                Kit.Label(t, view.Code ?? "····", 104, Color.white, TextAlignmentOptions.Left, Kit.Face.Title, Kit.Look.Glow, 28).rectTransform.TopLeft(x - 4, 82, w, 140);
                Kit.Hairline(t, x, 268, w, 0.5f);
                MeRow(t, view, x, 268 + 24, w);
                DecideBand(t, L.T("plaza.open"), actions.Host);
                return null;
            }
            Kicker(t, $"ROOM ADDRESS  ·  TCP {Coop.DefaultPort}", x, 36);

            var addresses = PreferredAddresses();
            float y = 102;
            if (addresses.Count == 0)
                addresses.Add("127.0.0.1");
            Kit.Label(t, addresses[0], 53, Color.white, face: Kit.Face.Title, look: Kit.Look.Glow, spacing: 4).rectTransform.TopLeft(x, y, w, 70);
            y += 76;
            foreach (var other in addresses.Skip(1).Take(2))
            {
                var line = Kit.Label(t, other, 29, Kit.Dim, face: Kit.Face.Title, look: Kit.Look.Plain, spacing: 2);
                line.rectTransform.TopLeft(x, y, w, 38);
                Kit.Label(t, "· " + L.T("plaza.otherNet"), 16, Kit.Dim, look: Kit.Look.Plain).rectTransform.TopLeft(x + Kit.Width(line) + 12, y + 4, 300, 34);
                y += 40;
            }
            y = Mathf.Max(y + 8, 268);
            Kit.Hairline(t, x, y, w, 0.5f);
            MeRow(t, view, x, y + 24, w);
            DecideBand(t, L.T("plaza.open"), actions.Host);
            return null;
        }

        /// <summary>참가하기 판 (광장 중계): 방 코드 칸, 실패 이유, 열린 방 목록(누르면 바로 들어간다), 나, 「참가」 띠.</summary>
        private static TMP_InputField JoinCodePanel(RectTransform panel, EntryView view, EntryActions actions)
        {
            var glass = Kit.Glass(panel, "Glass", PanelW, PanelH);
            glass.rectTransform.Fill();
            var t = glass.transform;
            float x = 41, w = PanelW - 82;
            Kicker(t, "ROOM CODE", x, 36);
            var input = InputBox(t, x, 92, w, 96, 64, "ABCD", RoomCode.Length, view.Address, actions);
            input.onValidateInput = (text, index, c) => RoomCode.Accept(c);
            input.textComponent.characterSpacing = 28;
            ((TextMeshProUGUI)input.placeholder).characterSpacing = 28;

            float y = 196;
            if (!string.IsNullOrEmpty(view.Status))
            {
                var status = Kit.Label(t, view.Status, 18, Ui.Hex("#F3A79C"), TextAlignmentOptions.TopLeft, look: Kit.Look.Plain);
                status.textWrappingMode = TextWrappingModes.Normal;
                status.rectTransform.TopLeft(x, y, w, 48);
            }
            y = 250;
            Kit.Hairline(t, x, y, w, 0.5f);
            Kicker(t, L.T("plaza.rooms"), x, y + 14, 13);
            var rooms = view.Rooms ?? new List<(int id, string name, string code)>();
            int shown = Mathf.Min(rooms.Count, 3);
            for (int i = 0; i < shown; i++)
            {
                var (id, name, code) = rooms[i];
                var chip = Kit.PillTab(t, $"{L.F("plaza.roomOf", name)}    <color=#9FE1F7>{code}</color>", false, () => actions.JoinRoomOf?.Invoke(id, name), height: 42);
                chip.TopLeft(x, y + 44 + i * 50, chip.sizeDelta.x, 42);
            }
            if (shown == 0)
                Kit.Label(t, L.T("plaza.noRoomYet"), 18, Kit.Dim, TextAlignmentOptions.MidlineLeft, look: Kit.Look.Plain).rectTransform.TopLeft(x, y + 44, w, 42);
            y += 44 + Mathf.Max(1, shown) * 50 + 4;
            Kit.Hairline(t, x, y, w, 0.5f);
            MeRow(t, view, x, y + 16, w);
            DecideBand(t, L.T("plaza.join"), actions.Join);
            return input;
        }

        /// <summary>글을 치는 칸: 어두운 칸 + 아래 하늘색 실선. Enter는 참가.</summary>
        private static TMP_InputField InputBox(Transform t, float x, float y, float w, float h, float size, string hint, int limit, string value, EntryActions actions)
        {
            var field = Ui.Rect(t, "Field").gameObject.AddComponent<Image>();
            field.color = Ui.Hex("#060C18").WithAlpha(0.75f);
            field.rectTransform.TopLeft(x, y, w, h);
            Kit.Fade(field.transform, "Line", Kit.Cyan, (0, 1), (1, 0.1f)).rectTransform.BottomLeft(0, 0, w, 2);
            var area = Ui.Rect(field.transform, "Area");
            area.Inset(22, 6, 22, 6);
            area.gameObject.AddComponent<RectMask2D>();
            var text = Kit.Label(area, "", size, Color.white, face: Kit.Face.Title, look: Kit.Look.Plain);
            text.rectTransform.Fill();
            text.richText = false;
            var placeholder = Kit.Label(area, hint, size, Kit.Dim.WithAlpha(0.35f), face: Kit.Face.Title, look: Kit.Look.Plain);
            placeholder.rectTransform.Fill();
            var input = field.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = area;
            input.textComponent = text;
            input.placeholder = placeholder;
            input.fontAsset = text.font;
            input.pointSize = size;
            input.characterLimit = limit;
            input.caretColor = Kit.Cyan;
            input.customCaretColor = true;
            input.caretWidth = 2;
            input.selectionColor = Kit.Sky.WithAlpha(0.4f);
            input.restoreOriginalTextOnEscape = false;
            input.text = value ?? "";
            input.onValueChanged.AddListener(v => actions.AddressChanged?.Invoke(v));
            input.onSubmit.AddListener(_ => actions.Join?.Invoke());
            return input;
        }

        /// <summary>참가하기 판 (광장 서버 없이 직접 연결): 주소 칸, 실패 이유, 최근에 들어간 방, 나, 「참가」 띠.</summary>
        private static TMP_InputField JoinPanel(RectTransform panel, EntryView view, EntryActions actions)
        {
            if (view.Relay)
                return JoinCodePanel(panel, view, actions);
            var glass = Kit.Glass(panel, "Glass", PanelW, PanelH);
            glass.rectTransform.Fill();
            var t = glass.transform;
            float x = 41, w = PanelW - 82;
            Kicker(t, "JOIN A ROOM", x, 36);

            // 주소 칸: 어두운 칸 + 아래 하늘색 실선
            var field = Ui.Rect(t, "Field").gameObject.AddComponent<Image>();
            field.color = Ui.Hex("#060C18").WithAlpha(0.75f);
            field.rectTransform.TopLeft(x, 106, w, 77);
            Kit.Fade(field.transform, "Line", Kit.Cyan, (0, 1), (1, 0.1f)).rectTransform.BottomLeft(0, 0, w, 2);
            var area = Ui.Rect(field.transform, "Area");
            area.Inset(22, 6, 22, 6);
            area.gameObject.AddComponent<RectMask2D>();
            var text = Kit.Label(area, "", 38, Color.white, face: Kit.Face.Bold, look: Kit.Look.Plain);
            text.rectTransform.Fill();
            text.richText = false;
            var placeholder = Kit.Label(area, "192.168.0.12", 38, Kit.Dim.WithAlpha(0.4f), look: Kit.Look.Plain);
            placeholder.rectTransform.Fill();
            var input = field.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = area;
            input.textComponent = text;
            input.placeholder = placeholder;
            input.fontAsset = text.font;
            input.pointSize = 38;
            input.characterLimit = 48;
            input.caretColor = Kit.Cyan;
            input.customCaretColor = true;
            input.caretWidth = 2;
            input.selectionColor = Kit.Sky.WithAlpha(0.4f);
            input.restoreOriginalTextOnEscape = false;
            input.text = view.Address ?? "";
            input.onValueChanged.AddListener(value => actions.AddressChanged?.Invoke(value));
            input.onSubmit.AddListener(_ => actions.Join?.Invoke());

            float y = 194;
            if (!string.IsNullOrEmpty(view.Status))
            {
                var status = Kit.Label(t, view.Status, 18, Ui.Hex("#F3A79C"), TextAlignmentOptions.TopLeft, look: Kit.Look.Plain);
                status.textWrappingMode = TextWrappingModes.Normal;
                status.rectTransform.TopLeft(x, y, w, 48);
            }
            y = 250;
            Kit.Hairline(t, x, y, w, 0.5f);
            // 광장에 열린 방: 이름 알약을 누르면 바로 들어간다 (주소 없이 서버 중계)
            if (view.Rooms != null && view.Rooms.Count > 0)
            {
                Kicker(t, L.T("plaza.rooms"), x, y + 14, 13);
                float rx = x;
                foreach (var (id, name, _) in view.Rooms)
                {
                    int captured = id;
                    string who = name;
                    var chip = Kit.PillTab(t, L.F("plaza.roomOf", name), false, () => actions.JoinRoomOf?.Invoke(captured, who), height: 38);
                    if (rx + chip.sizeDelta.x > x + w && rx > x)
                    {
                        UnityEngine.Object.Destroy(chip.gameObject);
                        break;
                    }
                    chip.TopLeft(rx, y + 44, chip.sizeDelta.x, 38);
                    rx += chip.sizeDelta.x + 12;
                }
                y += 98;
                Kit.Hairline(t, x, y, w, 0.5f);
            }
            if (view.Recent != null && view.Recent.Count > 0)
            {
                Kicker(t, "RECENT", x, y + 14, 13);
                float cx = x;
                foreach (var (address, name) in view.Recent)
                {
                    string captured = address;
                    var chip = Kit.PillTab(t, $"<color=#9FE1F7>{address}</color>  {L.F("plaza.recentRoom", name)}", false, () =>
                    {
                        input.text = captured;
                        input.ActivateInputField();
                    }, height: 38);
                    if (cx + chip.sizeDelta.x > x + w && cx > x)
                    {
                        UnityEngine.Object.Destroy(chip.gameObject);
                        break;
                    }
                    chip.TopLeft(cx, y + 44, chip.sizeDelta.x, 38);
                    cx += chip.sizeDelta.x + 12;
                }
                y += 98;
                Kit.Hairline(t, x, y, w, 0.5f);
            }
            MeRow(t, view, x, y + 16, w);
            DecideBand(t, L.T("plaza.join"), actions.Join);
            return input;
        }

        private static void Kicker(Transform parent, string text, float x, float y, float size = 15)
        {
            Kit.Label(parent, text, size, Kit.Gold, face: Kit.Face.Title, look: Kit.Look.Plain, spacing: 30).rectTransform.TopLeft(x, y, 400, 24);
        }

        /// <summary>나: 마름모 얼굴 + 이름 · 영웅 · 직업.</summary>
        private static void MeRow(Transform parent, EntryView view, float x, float y, float w)
        {
            string key = Ui.JobKey(view.Job);
            var face = Kit.DiamondPortrait(parent, Art.Get($"Characters/arthur_bust_{key}"), 66, true);
            face.TopLeft(x + 14, y + 14, 66, 66);
            Kit.Label(parent, $"{view.Profile.Name}  <size=68%><color=#B8C0CD>· {L.T("hero." + key)} · {CardText.JobName(view.Job)}</color></size>", 26, Kit.Text)
                .rectTransform.TopLeft(x + 116, y + 28, w - 116, 38);
        }

        /// <summary>판 아래 붉은 결정 띠 (규칙 VIII). 키 표시 Enter.</summary>
        private static void DecideBand(Transform parent, string text, Action run)
        {
            const float bw = PanelW - 72, bh = 62;
            var band = Ui.Rect(parent, "Decide").gameObject.AddComponent<Image>();
            band.sprite = KitArt.Chevron((int)bw, (int)bh, 20, (0, 0.92f), (1, 1));
            band.color = Kit.Wax;
            band.rectTransform.BottomLeft(36, 31, bw, bh);
            Kit.Fade(band.transform, "Top", Color.white, (0, 0.6f), (1, 0.2f)).rectTransform.TopLeft(20, 0, bw - 20, 1);
            var label = Kit.Label(band.transform, text, 26, Color.white, TextAlignmentOptions.Center, Kit.Face.Bold);
            label.rectTransform.Fill();
            Kit.Label(band.transform, "Enter", 13, Color.white.WithAlpha(0.8f), TextAlignmentOptions.MidlineRight, Kit.Face.Bold, Kit.Look.Plain).rectTransform.TopRight(30, 0, 80, bh);
            var press = band.gameObject.AddComponent<KitPress>();
            press.Label = label;
            press.Rest = Color.white;
            press.Hover = Ui.Hex("#FFE6B0");
            press.Run = run;
        }

        /// <summary>
        /// 이 PC의 주소들, 친구가 쓸 가능성이 큰 순서로: 집 · 행사장 공유기(192.168.*), 사내망(10.*), 그 밖(172.* 은 WSL · VPN이 많다).
        /// </summary>
        public static List<string> PreferredAddresses()
        {
            int Rank(string a) => a.StartsWith("192.168.") ? 0 : a.StartsWith("10.") ? 1 : a.StartsWith("172.") ? 3 : 2;
            return TcpHost.LocalAddresses().OrderBy(Rank).ToList();
        }

        // ───────────────────────── 방 ─────────────────────────

        public sealed class RoomView
        {
            public bool IsHost;
            public int MySeat;
            public PlayerInfo[] Roster;
            public QuestDef Quest;
            public string Address;
            /// <summary>광장 중계 방의 코드 (호스트 · 참가자 모두). 직접 연결 방이면 null.</summary>
            public string Code;
            /// <summary>출발 못 하는 이유 (호스트만, 없으면 출발 가능).</summary>
            public string Problem;
            public bool Animate;
        }

        public sealed class RoomActions
        {
            public Action<int> ChangeJob;
            public Action ToggleReady, ChangeQuest, Go, Leave;
            /// <summary>스팀 친구 초대 (스팀 로비 방일 때만). 없으면 띠를 그리지 않는다.</summary>
            public Action Invite;
            public Func<bool> Blocked;
        }

        private const float SeatsLeft = 72, SeatsTop = 223, SeatGap = 24, SeatH = 732, StateH = 53;

        public static void BuildRoom(Transform layer, RoomView view, RoomActions actions, MonoBehaviour host)
        {
            var roster = view.Roster;
            var me = view.MySeat >= 0 ? roster[view.MySeat] : null;
            bool locked = !view.IsHost && me != null && me.Ready;
            int humans = roster.Count(r => r != null && !r.IsAi);
            bool allReady = roster.Where(r => r != null && !r.IsAi).All(r => r.Ready);
            string hostName = roster[0] != null ? roster[0].Name : "…";

            Kit.Blurred(layer, QuestArt.Get(view.Quest) ?? QuestArt.Backdrop(view.Quest) ?? Art.Get("Backgrounds/bg_guild_desk"), 0.45f);
            Kit.FadeUp(layer, "Shade", Kit.Night, (0, 0.35f), (0.7f, 0.1f), (1, 0.55f)).rectTransform.Fill();
            Kit.TitleBlock(layer, L.T("plaza.title"),
                allReady && humans == BattleRules.MaxArthurs ? L.F("plaza.roomSubAll", humans) : L.F("plaza.roomSub", humans, BattleRules.MaxArthurs - humans));

            if (view.IsHost)
                SetupScreen.GoBand(layer, L.T("plaza.go"), view.Problem, actions.Go);
            else
                WaitBand(layer, L.F("plaza.waitBand", hostName), host);
            SetupScreen.QuestLine(layer, view.Quest, L.T(view.IsHost ? "plaza.quest" : "plaza.hostQuest"), 1000);
            float ticketW = Ticket(layer, view.Code ?? (view.IsHost ? view.Address : null), !view.IsHost ? L.F("plaza.roomOf", hostName) : null);
            if (actions.Invite != null)
            {
                // 방 표 왼쪽: 스팀 친구 초대 (오버레이 창)
                var invite = Kit.PillTab(layer, L.T("steam.invite"), false, actions.Invite, height: 42);
                invite.TopRight(72 + ticketW + 16, 155, invite.sizeDelta.x, 42);
            }

            // 빈자리에 앉을 AI 영웅: 사람이 안 고른 직업부터 (CoopRoom.Start와 같은 규칙)
            var aiJobs = new Job[BattleRules.MaxArthurs];
            var taken = roster.Where(r => r != null).Select(r => r.Job).ToList();
            for (int i = 0; i < roster.Length; i++)
            {
                if (roster[i] != null)
                    continue;
                var job = PlayerProfile.Jobs.FirstOrDefault(j => !taken.Contains(j));
                if (job == Job.None)
                    job = PlayerProfile.Jobs[i % PlayerProfile.Jobs.Length];
                taken.Add(job);
                aiJobs[i] = job;
            }

            float w = (1920 - SeatsLeft * 2 - SeatGap * 3) / 4;
            for (int i = 0; i < roster.Length; i++)
            {
                var seat = Seat(layer, i, roster[i], aiJobs[i], i == view.MySeat, i == 0, locked, view.IsHost, roster, w, actions);
                seat.TopLeft(SeatsLeft + i * (w + SeatGap), SeatsTop, w, SeatH);
                if (view.Animate)
                    host.StartCoroutine(Appear(seat, 0.05f + 0.06f * i));
            }

            var keys = new List<Kit.KeyAction>();
            if (!locked)
            {
                keys.Add(new Kit.KeyAction { Cap = "← →", Label = L.T("plaza.keyJob"), Key = Key.LeftArrow, Run = () => actions.ChangeJob(-1) });
                keys.Add(new Kit.KeyAction { Key = Key.RightArrow, Run = () => actions.ChangeJob(1) });
                keys.Add(new Kit.KeyAction { Key = Key.A, Run = () => actions.ChangeJob(-1) });
                keys.Add(new Kit.KeyAction { Key = Key.D, Run = () => actions.ChangeJob(1) });
            }
            if (view.IsHost)
            {
                keys.Add(new Kit.KeyAction { Cap = "Q", Label = L.T("setup.change"), Key = Key.Q, Run = actions.ChangeQuest });
                keys.Add(new Kit.KeyAction { Cap = "Esc", Label = L.T("plaza.closeRoom"), Key = Key.Escape, Run = actions.Leave });
                keys.Add(new Kit.KeyAction { Cap = "Enter", Label = L.T("plaza.go"), Key = Key.Enter, Primary = view.Problem == null, Run = actions.Go });
            }
            else
            {
                keys.Add(new Kit.KeyAction { Cap = "Space", Label = L.T(me != null && me.Ready ? "plaza.unready" : "plaza.ready"), Key = Key.Space, Primary = me != null && !me.Ready, Run = actions.ToggleReady });
                keys.Add(new Kit.KeyAction { Cap = "Esc", Label = L.T("plaza.leave"), Key = Key.Escape, Run = actions.Leave });
            }
            Kit.KeyActions(layer, actions.Blocked, keys.ToArray());
        }

        /// <summary>
        /// 자리 하나 (목업 .seat). 위 이름 줄(플레이어 이름 + HOST · 아래 작게 영웅 · 직업), 전신, 아래 Lv · 능력치, 맨 아래 준비 띠.
        /// 내 자리는 하늘색으로 차고 YOU 표, 양옆 꺾쇠로 직업을 바꾼다. 빈자리는 앉을 AI 영웅을 흐리게.
        /// </summary>
        private static RectTransform Seat(Transform parent, int index, PlayerInfo info, Job aiJob, bool mine, bool hostSeat, bool locked, bool iAmHost,
            PlayerInfo[] roster, float w, RoomActions actions)
        {
            var root = Ui.Rect(parent, "Seat" + index);
            root.sizeDelta = new Vector2(w, SeatH);
            bool empty = info == null;
            var job = empty ? aiJob : info.Job;
            string key = Ui.JobKey(job);

            if (mine)
            {
                var glow = Ui.Rect(root, "Glow").gameObject.AddComponent<Image>();
                glow.sprite = KitArt.Glow;
                glow.color = Kit.Cyan.WithAlpha(0.4f);
                glow.raycastTarget = false;
                glow.rectTransform.Fill();
                glow.rectTransform.offsetMin = new Vector2(-70, -70);
                glow.rectTransform.offsetMax = new Vector2(70, 70);
            }

            var window = Ui.Rect(root, "Window").gameObject.AddComponent<Image>();
            window.color = Ui.Hex("#0C1424").WithAlpha(empty ? 0.6f : 0.85f);
            window.rectTransform.Fill();
            window.gameObject.AddComponent<RectMask2D>();
            var t = window.transform;
            if (!empty)
                Kit.FadeUp(t, "Navy", Ui.Hex("#1E2C46"), (0, 0), (1, 0.6f)).rectTransform.Fill();
            if (mine)
                Kit.FadeUp(t, "Sky", Kit.Sky, (0, 0), (0.55f, 0.5f), (1, 0.8f)).rectTransform.Fill();

            var art = mine ? Art.Get($"Characters/arthur_full_{key}_smile") ?? Art.Get($"Characters/arthur_full_{key}") : Art.Get($"Characters/arthur_full_{key}");
            if (art != null)
            {
                var figure = Ui.Rect(t, "Figure").gameObject.AddComponent<Image>();
                figure.sprite = art;
                figure.raycastTarget = false;
                if (empty)
                    figure.color = new Color(0.62f, 0.66f, 0.72f, 0.3f);
                float fh = 720, fw = fh * art.rect.width / art.rect.height;
                var fr = figure.rectTransform;
                fr.anchorMin = fr.anchorMax = new Vector2(0.5f, 1);
                fr.pivot = new Vector2(0.5f, 1);
                fr.anchoredPosition = new Vector2(0, -60);
                fr.sizeDelta = new Vector2(fw, fh);
            }

            // 위 이름 줄
            Kit.Fade(t, "Bar", Kit.Night, (0, 0.6f), (1, 0.35f)).rectTransform.TopLeft(0, 0, w, 77);
            Kit.Fade(t, "BarRule", Color.white.WithAlpha(0.28f), (0, 1), (1, 1)).rectTransform.TopLeft(0, 77, w, 1);
            string heroLine = $"{L.T("hero." + key)} · {CardText.JobName(job)}";
            if (empty)
            {
                var name = Kit.Label(t, L.T("plaza.seatEmpty"), 29, Kit.Dim, face: Kit.Face.Regular);
                name.rectTransform.TopLeft(19, 10, w - 80, 38);
                Tag(t, "AI", 19 + Kit.Width(name) + 14, 18, Kit.Cyan, outline: true);
                Kit.Fit(Kit.Label(t, L.F("plaza.aiWill", heroLine), 16, Kit.Dim, look: Kit.Look.Plain), 12).rectTransform.TopLeft(19, 47, w - 38, 24);
            }
            else
            {
                var name = Kit.Fit(Kit.Label(t, info.Name, 29, mine ? Color.white : Kit.Text, face: Kit.Face.Bold), 20);
                name.rectTransform.TopLeft(19, 8, w - 150, 40);
                if (hostSeat)
                    Tag(t, "HOST", 19 + Mathf.Min(Kit.Width(name), w - 150) + 12, 18, Kit.Gold, outline: false);
                Kit.Label(t, heroLine, 16, mine ? Ui.Hex("#E6F6FF") : Kit.Dim, look: Kit.Look.Plain).rectTransform.TopLeft(19, 47, w - 38, 24);
            }
            if (mine)
                Ribbon(t, w);
            else
                Kit.Label(t, (index + 1).ToString(), 31, Color.white.WithAlpha(0.45f), TextAlignmentOptions.MidlineRight, Kit.Face.Title, Kit.Look.Plain).rectTransform.TopRight(17, 12, 60, 40);

            if (empty)
            {
                // 가운데: 마름모 + 「친구가 들어오면 이 자리가 바뀐다」
                var plus = Kit.Diamond(t, "Invite", Kit.Cyan.WithAlpha(0.15f), 46);
                plus.rectTransform.At(0.5f, 1, 0, -300, 46, 46);
                var rim = Ui.Rect(plus.transform, "Rim").gameObject.AddComponent<Image>();
                rim.sprite = KitArt.Outline(46, 46, 1, 2);
                rim.color = Kit.Cyan.WithAlpha(0.7f);
                rim.raycastTarget = false;
                rim.rectTransform.Fill();
                Kit.Label(t, "+", 34, Kit.Cyan, TextAlignmentOptions.Center, Kit.Face.Bold, Kit.Look.Plain).rectTransform.At(0.5f, 1, 0, -300, 60, 60);
                var invite = Kit.Label(t, L.T("plaza.invite"), 18, Kit.Dim, TextAlignmentOptions.Top, look: Kit.Look.Shadow);
                invite.textWrappingMode = TextWrappingModes.Normal;
                invite.lineSpacing = 8;
                invite.rectTransform.At(0.5f, 1, 0, -372, w - 40, 60);
                StateBand(t, w, L.T("plaza.aiSeat"), State.Ai);
            }
            else
            {
                SetupCard.Foot(t, job, info.Deck, w, StateH + 4);
                if (mine)
                    JobDiamonds(t, w, job, roster, index);
                bool ready = info.Ready;
                if (ready)
                    StateBand(t, w, L.T("plaza.readyMark"), State.Ready);
                else
                    StateBand(t, w, L.T(mine ? "plaza.readyHint" : "plaza.waiting"), State.Waiting);
            }

            var edge = Ui.Rect(root, "Edge").gameObject.AddComponent<Image>();
            edge.sprite = KitArt.Outline(Mathf.RoundToInt(w), Mathf.RoundToInt(SeatH), 1, mine ? 2 : 1);
            edge.color = mine ? Ui.Hex("#DFF6FF") : Color.white.WithAlpha(empty ? 0.22f : 0.32f);
            edge.raycastTarget = false;
            edge.rectTransform.Fill();

            if (mine && !locked)
            {
                Swap(root, true, () => actions.ChangeJob(-1));
                Swap(root, false, () => actions.ChangeJob(1));
            }
            else if (mine && !iAmHost)
            {
                // 준비하면 직업이 잠긴다: 누르면 준비 취소
                var hit = root.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
            }
            return root;
        }

        private enum State { Ready, Waiting, Ai }

        /// <summary>카드 아래를 가로지르는 띠: 준비 완료는 하늘색 READY, 준비 중은 남색, 빈자리는 옅은 어둠.</summary>
        private static void StateBand(Transform parent, float w, string text, State state)
        {
            Image band;
            if (state == State.Ready)
                band = Kit.Fade(parent, "State", Kit.Sky, (0, 0), (0.2f, 0.92f), (0.8f, 0.92f), (1, 0));
            else if (state == State.Waiting)
                band = Kit.Fade(parent, "State", Kit.Navy, (0, 0), (0.25f, 0.92f), (0.75f, 0.92f), (1, 0));
            else
                band = Kit.Fade(parent, "State", Kit.Night, (0, 0.5f), (1, 0.5f));
            band.rectTransform.BottomLeft(0, 0, w, StateH);
            if (state == State.Ready)
            {
                // READY(Cinzel) + 준비 완료(굵게)를 가운데에 나란히
                var ink = Ui.Hex("#0F2638");
                var mark = Kit.Label(band.transform, "READY", 17, ink, face: Kit.Face.Title, look: Kit.Look.Plain, spacing: 25);
                var label = Kit.Label(band.transform, text, 21, ink, face: Kit.Face.Bold, look: Kit.Look.Plain);
                float mw = Kit.Width(mark), lw = Kit.Width(label), x = (w - mw - 14 - lw) / 2;
                mark.rectTransform.TopLeft(x, 0, mw + 4, StateH);
                label.rectTransform.TopLeft(x + mw + 14, 0, lw + 4, StateH);
            }
            else
                Kit.Fit(Kit.Label(band.transform, text, 19, Kit.Dim, TextAlignmentOptions.Center, look: Kit.Look.Plain), 14).rectTransform.Fill();
        }

        /// <summary>내 카드 Lv 줄 오른쪽 마름모 넷 = 전사 · 수호자 · 마법사 · 사제. 하늘색이 나, 금 테두리는 다른 사람이 고른 직업.</summary>
        private static void JobDiamonds(Transform parent, float w, Job mineJob, PlayerInfo[] roster, int myIndex)
        {
            var jobs = PlayerProfile.Jobs;
            for (int i = 0; i < jobs.Length; i++)
            {
                bool on = jobs[i] == mineJob;
                bool taken = roster.Where((r, s) => s != myIndex && r != null && !r.IsAi).Any(r => r.Job == jobs[i]);
                var d = Kit.Diamond(parent, "Job" + i, on ? Kit.Cyan : taken ? Kit.Gold.WithAlpha(0.45f) : Ui.Hex("#080E1A").WithAlpha(0.75f), 20);
                d.rectTransform.anchorMin = d.rectTransform.anchorMax = new Vector2(0, 0);
                d.rectTransform.anchoredPosition = new Vector2(w - 32 - (jobs.Length - 1 - i) * 30, StateH + 4 + 196);
                var rim = Ui.Rect(d.transform, "Rim").gameObject.AddComponent<Image>();
                rim.sprite = KitArt.Outline(20, 20, 1, 2);
                rim.color = on ? Color.white : taken ? Kit.Gold : Color.white.WithAlpha(0.35f);
                rim.raycastTarget = false;
                rim.rectTransform.Fill();
            }
        }

        /// <summary>내 카드 양옆 꺾쇠 (직업 바꾸기).</summary>
        private static void Swap(RectTransform card, bool left, Action run)
        {
            var tab = Ui.Rect(card, left ? "SwapLeft" : "SwapRight").gameObject.AddComponent<Image>();
            tab.color = Kit.Night.WithAlpha(0.6f);
            var r = tab.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(left ? 0 : 1, 1);
            r.pivot = new Vector2(left ? 0 : 1, 0.5f);
            r.anchoredPosition = new Vector2(0, -330);
            r.sizeDelta = new Vector2(41, 77);
            var label = Kit.Label(tab.transform, left ? "‹" : "›", 44, Color.white, TextAlignmentOptions.Center, Kit.Face.Bold, Kit.Look.Plain);
            label.rectTransform.Fill();
            label.rectTransform.offsetMin = new Vector2(0, 4);
            var press = tab.gameObject.AddComponent<KitPress>();
            press.Label = label;
            press.Rest = Color.white;
            press.Hover = Kit.Cyan;
            press.Run = run;
        }

        /// <summary>작은 표 (HOST는 금색 채움, AI는 하늘색 테두리).</summary>
        private static void Tag(Transform parent, string text, float x, float y, Color color, bool outline)
        {
            var label = Kit.Label(parent, text, 13, outline ? color : Kit.Ink, TextAlignmentOptions.Center, Kit.Face.Title, Kit.Look.Plain, spacing: 20);
            float width = Kit.Width(label) + 22;
            var plate = Ui.Rect(parent, "Tag:" + text).gameObject.AddComponent<Image>();
            plate.raycastTarget = false;
            if (outline)
            {
                plate.sprite = KitArt.Outline(Mathf.RoundToInt(width), 24, 1, 1);
                plate.color = color.WithAlpha(0.6f);
            }
            else
                plate.color = color;
            plate.rectTransform.TopLeft(x, y, width, 24);
            label.transform.SetParent(plate.transform, false);
            label.rectTransform.Fill();
        }

        /// <summary>내 자리 오른쪽 위 금색 YOU 표.</summary>
        private static void Ribbon(Transform parent, float w)
        {
            var pill = Ui.Rect(parent, "You").gameObject.AddComponent<Image>();
            pill.sprite = KitArt.Draw("hexpill", 128, 100, pen => pen.Fill(1f, 8, 0, 92, 0, 100, 50, 92, 100, 8, 100, 0, 50));
            pill.color = Ui.Hex("#E9C47A");
            pill.raycastTarget = false;
            pill.rectTransform.TopRight(14, 19, 86, 24);
            Kit.Label(pill.transform, "YOU", 14, Kit.Ink, TextAlignmentOptions.Center, Kit.Face.Title, Kit.Look.Plain, spacing: 25).rectTransform.Fill();
        }

        /// <summary>참가자의 오른쪽 위 띠: 결정할 것이 없으니 밀랍색 대신 남색, 하늘색 마름모 셋이 차례로 깜박인다.</summary>
        private static void WaitBand(Transform layer, string text, MonoBehaviour host)
        {
            const int w = 600, h = 74;
            var band = Ui.Rect(layer, "WaitBand").gameObject.AddComponent<Image>();
            band.sprite = KitArt.Chevron(w, h, 30, (0, 0.95f), (1, 0.8f));
            band.color = Kit.Navy;
            band.raycastTarget = false;
            band.rectTransform.TopRight(0, 31, w, h);
            Kit.Fade(band.transform, "Top", Kit.Cyan, (0, 0.7f), (1, 0.1f)).rectTransform.TopLeft(30, 0, w - 30, 1);
            var label = Kit.Fit(Kit.Label(band.transform, text, 24, Kit.Text), 16);
            label.rectTransform.TopLeft(72, 0, w - 200, h);
            var dots = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                dots[i] = Kit.Diamond(band.transform, "Dot" + i, Kit.Cyan, 8);
                dots[i].rectTransform.At(1, 0.5f, -96 + i * 18, 0, 8, 8);
            }
            host.StartCoroutine(Blink(dots));
        }

        private static IEnumerator Blink(Image[] dots)
        {
            float time = 0;
            while (dots[0] != null)
            {
                time += Time.unscaledDeltaTime;
                for (int i = 0; i < dots.Length; i++)
                    if (dots[i] != null)
                        dots[i].color = Kit.Cyan.WithAlpha(0.25f + 0.75f * Mathf.Clamp01(Mathf.Sin(time * 3f - i * 0.7f) * 0.5f + 0.5f));
                yield return null;
            }
        }

        /// <summary>의뢰 줄 오른쪽의 방 표: ROOM 주소(호스트) 또는 「누구의 방」(참가자).</summary>
        private static float Ticket(Transform layer, string address, string note)
        {
            var row = Ui.Rect(layer, "Ticket");
            var roomLabel = Kit.Label(row, "ROOM", 13, Kit.Gold, face: Kit.Face.Title, look: Kit.Look.Plain, spacing: 30);
            var addr = address != null ? Kit.Label(row, address, 24, Color.white, face: Kit.Face.Title, look: Kit.Look.Plain, spacing: 4) : null;
            var hint = note != null ? Kit.Label(row, note, 17, address != null ? Kit.Dim : Color.white, look: Kit.Look.Plain) : null;
            float pad = 36, gap = 17;
            float width = pad + Kit.Width(roomLabel) + gap + (addr != null ? Kit.Width(addr) + gap : 0) + (hint != null ? Kit.Width(hint) : 0) + 26;
            const float h = 48;
            var plate = row.gameObject.AddComponent<Image>();
            plate.sprite = KitArt.Chevron(Mathf.RoundToInt(width), (int)h, 17, (0, 0.95f), (1, 0.7f));
            plate.color = Kit.Navy;
            plate.raycastTarget = false;
            row.TopRight(72, 152, width, h);
            Kit.Fade(row, "Top", Kit.Cyan, (0, 0.5f), (1, 0.1f)).rectTransform.TopLeft(17, 0, width - 17, 1);
            float x = pad;
            roomLabel.rectTransform.TopLeft(x, 0, Kit.Width(roomLabel) + 4, h);
            x += Kit.Width(roomLabel) + gap;
            if (addr != null)
            {
                addr.rectTransform.TopLeft(x, 0, Kit.Width(addr) + 4, h);
                x += Kit.Width(addr) + gap;
            }
            if (hint != null)
                hint.rectTransform.TopLeft(x, 0, Kit.Width(hint) + 4, h);
            return width;
        }

        private static IEnumerator Appear(RectTransform rect, float delay)
        {
            var group = rect.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0;
            var end = rect.anchoredPosition;
            rect.anchoredPosition = end + new Vector2(0, -40);
            yield return new WaitForSecondsRealtime(delay);
            yield return Anim.Tween(0.32f, t =>
            {
                if (rect == null)
                    return;
                float k = Anim.Ease(t);
                group.alpha = k;
                rect.anchoredPosition = end + new Vector2(0, -40 * (1 - k));
            });
        }
    }
}
