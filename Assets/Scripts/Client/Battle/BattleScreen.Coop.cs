using System;
using System.Linq;
using ChainKnights.Client.Menu;
using ChainKnights.Client.Net;
using ChainKnights.Client.UI;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Net;
using ChainKnights.Core.Profile;
using ChainKnights.Core.Text;
using UnityEngine;
using UnityEngine.UI;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 광장(4인 협력): 방 열기·참가 → 로비(의뢰·자리·준비) → 전투. 호스트가 판정하고 모두가 같은 BattleSession을 돌린다.
    /// 전투 화면은 혼자 출격과 같은 코드를 쓰고, 여기서는 "내 선택을 호스트에 보내고, 공개는 호스트가 정한다"만 다르다.
    /// </summary>
    public sealed partial class BattleScreen
    {
        private CoopClient coop;
        private bool coopClockRunning, coopTimeoutSent;
        private bool plazaOpen;
        private string joinAddress = "";
        private string plazaStatus;
        private string plazaRegion;

        private bool InCoop => coop != null;

        /// <summary>이 자리가 이번 턴 선택을 마쳤는지. 내 것은 세션이, 남의 것은 호스트가 알려 준 표가 안다.</summary>
        private bool Ready(int index) => session.HasSubmitted(index) || (coop != null && coop.Submitted[index]);

        private PlayerInfo MyInfo() => new PlayerInfo { Name = profile.Name, Job = myJob, Deck = profile.BattleDeck(myJob) };

        // ───────────────────────── 광장 화면 ─────────────────────────

        private void ShowPlaza()
        {
            ClearScreens();
            ApplyBackground(Art.Get("Backgrounds/bg_guild_desk") != null ? "Backgrounds/bg_guild_desk" : "Backgrounds/bg_title");
            Sound.Music("bgm_lobby");
            plazaOpen = true;
            SendPlazaStatus(1);
            Ui.Backdrop(overlayLayer, 0.6f);
            Ui.Header(overlayLayer, L.T("plaza.title"), L.T("plaza.subtitle"), L.T("ui.back"), () => { LeaveCoop(); ShowHome(); });
            if (coop == null)
                BuildPlazaEntry();
            else
                BuildPlazaRoom();
        }

        /// <summary>아직 연결 전: 왼쪽에 내 아서, 오른쪽에 「방 열기」와 「참가하기」 두 장.</summary>
        private void BuildPlazaEntry()
        {
            var figure = Ui.Figure(overlayLayer, myJob, 700, 820, out var figureImage);
            figure.BottomLeft(60, 0, 700, 820);
            figureImage.AddShadow(0.5f, 6);
            var myTag = Ui.Plate(overlayLayer, "MyTag", 0.92f, 5, Ui.Ink, Ui.Gold.WithAlpha(0.8f));
            myTag.rectTransform.BottomLeft(260, 62, 300, 44);
            myTag.raycastTarget = false;
            Ui.Label(myTag.transform, $"{profile.Name} · {CardText.JobName(myJob)}", Ui.Body, Ui.GoldHi, TextAnchor.MiddleCenter, bold: true);

            // 방 열기
            var hostPanel = Ui.Frame(overlayLayer, "Host");
            ((RectTransform)hostPanel.transform.parent).TopLeft(860, 150, 500, 600);
            PanelTitle(hostPanel.transform, L.T("plaza.hostTitle"), $"TCP {Coop.DefaultPort}", 484);
            var hostDesc = Ui.Label(hostPanel.transform, L.T("plaza.hostDesc"), Ui.Body, Ui.Text, TextAnchor.UpperLeft);
            hostDesc.rectTransform.TopLeft(20, 72, 460, 70);
            hostDesc.lineSpacing = 1.3f;
            Ui.Section(hostPanel.transform, L.T("plaza.myAddress"), 20, 160, 460);
            var addresses = TcpHost.LocalAddresses();
            for (int i = 0; i < addresses.Count && i < 3; i++)
            {
                var address = Ui.Heading(hostPanel.transform, addresses[i], Ui.H2, Ui.GoldHi, TextAnchor.UpperLeft);
                address.rectTransform.TopLeft(24, 190 + i * 42, 440, 40);
            }
            var lan = Ui.Label(hostPanel.transform, L.F("plaza.lan", Coop.DefaultPort), Ui.Caption, Ui.Dim, TextAnchor.UpperLeft);
            lan.rectTransform.TopLeft(20, 330, 460, 60);
            lan.lineSpacing = 1.3f;
            var open = Ui.PrimaryButton(hostPanel.transform, L.T("plaza.open"), Ui.Body, HostRoom, out _);
            ((RectTransform)open.transform).BottomRight(20, 20, 220, 50);

            // 참가하기
            var joinPanel = Ui.Frame(overlayLayer, "Join");
            ((RectTransform)joinPanel.transform.parent).TopLeft(1380, 150, 500, 600);
            PanelTitle(joinPanel.transform, L.T("plaza.joinTitle"), "", 484);
            var joinDesc = Ui.Label(joinPanel.transform, L.F("plaza.joinDesc", Coop.DefaultPort), Ui.Body, Ui.Text, TextAnchor.UpperLeft);
            joinDesc.rectTransform.TopLeft(20, 72, 460, 70);
            joinDesc.lineSpacing = 1.3f;
            var fieldBox = Ui.Box(joinPanel.transform, "Field", Ui.Ink.WithAlpha(0.8f), 6);
            fieldBox.rectTransform.TopLeft(20, 170, 460, 52);
            var fieldLine = Ui.Box(fieldBox.transform, "Line", Ui.Gold.WithAlpha(0.7f), 1);
            fieldLine.rectTransform.Fill(0, 0, 1, 0);
            fieldLine.rectTransform.offsetMax = new Vector2(0, 2);
            fieldLine.raycastTarget = false;
            var input = fieldBox.gameObject.AddComponent<InputField>();
            var text = Ui.Label(fieldBox.transform, "", Ui.H3, Ui.Text, TextAnchor.MiddleLeft, bold: true);
            text.rectTransform.Inset(14, 0, 14, 0);
            text.supportRichText = false;
            var placeholder = Ui.Label(fieldBox.transform, "192.168.0.12", Ui.H3, Ui.Dim.WithAlpha(0.5f), TextAnchor.MiddleLeft);
            placeholder.rectTransform.Inset(14, 0, 14, 0);
            input.textComponent = text;
            input.placeholder = placeholder;
            input.characterLimit = 48;
            input.text = joinAddress;
            input.caretColor = Ui.GoldHi;
            input.selectionColor = Ui.Gold.WithAlpha(0.5f);
            input.onValueChanged.AddListener(value => joinAddress = value);
            input.onSubmit.AddListener(_ => JoinRoom());
            var status = Ui.Label(joinPanel.transform, plazaStatus ?? "", Ui.Small, Ui.Danger, TextAnchor.UpperLeft);
            status.rectTransform.TopLeft(20, 234, 460, 48);
            var join = Ui.PrimaryButton(joinPanel.transform, L.T("plaza.join"), Ui.Body, JoinRoom, out _);
            ((RectTransform)join.transform).BottomRight(20, 20, 220, 50);
        }

        /// <summary>방 안: 왼쪽 의뢰 게시판(호스트만 고른다), 가운데 내 아서, 오른쪽 자리 넷과 내 조작.</summary>
        private void BuildPlazaRoom()
        {
            bool host = coop.IsHost;
            var roster = coop.Roster;
            var current = QuestCatalog.Get(coop.QuestId) ?? CurrentQuest;

            // 위: 방 주소 / 들어온 방
            string hostName = roster[0] != null ? roster[0].Name : "…";
            var addressPlate = Ui.Plate(overlayLayer, "Address", 0.92f, 6, Ui.Ink, Ui.Gold.WithAlpha(0.8f));
            addressPlate.rectTransform.At(0.5f, 1, 0, -134, 980, 44);
            addressPlate.raycastTarget = false;
            Ui.Label(addressPlate.transform, host ? L.F("plaza.address", coop.HostAddress) : coop.Seat < 0 ? L.T("plaza.connecting") : L.F("plaza.connected", hostName),
                Ui.Body, Ui.GoldHi, TextAnchor.MiddleCenter, bold: true);

            // 왼쪽: 의뢰 게시판
            var board = Ui.Frame(overlayLayer, "Board");
            ((RectTransform)board.transform.parent).TopLeft(24, 164, 600, 820);
            PanelTitle(board.transform, L.T("plaza.board"), host ? L.T("plaza.youPick") : L.T("plaza.hostPicks"), 584);
            if (host)
            {
                if (plazaRegion == null)
                    plazaRegion = current.Kind == QuestKind.Normal ? current.RegionId : current.Kind == QuestKind.Dungeon ? "dungeon" : "raid";
                var tabs = QuestCatalog.Regions.Select(r => (r.Id, r.Name.Split(' ')[0])).ToList();
                tabs.Add(("dungeon", L.T("battle.quest.dungeons")));
                tabs.Add(("raid", L.T("battle.quest.raids")));
                float tabX = 16;
                foreach (var (id, label) in tabs)
                {
                    string captured = id;
                    float width = label.Length * 13 + 26;
                    var tab = Ui.Chip(board.transform, label, plazaRegion == id, () => { plazaRegion = captured; ShowPlaza(); }, width, 34);
                    ((RectTransform)tab.transform).TopLeft(tabX, 68, width, 34);
                    tabX += width + 6;
                }
                var list = plazaRegion == "dungeon" ? QuestCatalog.Dungeons
                    : plazaRegion == "raid" ? QuestCatalog.Raids
                    : QuestCatalog.Regions.First(r => r.Id == plazaRegion).Quests;
                for (int i = 0; i < list.Count; i++)
                {
                    var q = list[i];
                    bool unlocked = QuestCatalog.IsUnlocked(q, profile.ClearedQuests);
                    var row = QuestRow(board.transform, q, unlocked, current == q, () =>
                    {
                        if (!unlocked)
                        {
                            Toast(L.F("battle.quest.needFirst", QuestCatalog.Get(q.Requires)?.Name));
                            return;
                        }
                        quest = q;
                        coop.QuestId = q.Id;
                        coop.Room.SetQuest(q.Id);
                        ShowPlaza();
                    });
                    row.TopLeft(16, 114 + i * 68, 552, 60);
                }
                QuestForm(board.transform, 16, 120 + list.Count * 68 + 8, 552, current);
            }
            else
                QuestForm(board.transform, 16, 76, 552, current);

            // 가운데: 내 아서
            var figure = Ui.Figure(overlayLayer, myJob, 560, 700, out var figureImage);
            figure.At(0.5f, 0, 0, 390, 560, 700);
            figureImage.AddShadow(0.5f, 6);
            var myTag = Ui.Plate(overlayLayer, "MyTag", 0.92f, 5, Ui.Ink, Ui.Gold.WithAlpha(0.8f));
            myTag.rectTransform.At(0.5f, 0, host ? -110 : 0, 62, 300, 44);
            myTag.raycastTarget = false;
            Ui.Label(myTag.transform, L.F("plaza.myJob", CardText.JobName(myJob)), Ui.Body, Ui.GoldHi, TextAnchor.MiddleCenter, bold: true);

            // 오른쪽: 자리 넷 + 내 조작
            var partyPanel = Ui.Frame(overlayLayer, "Party");
            ((RectTransform)partyPanel.transform.parent).TopRight(24, 164, 600, 820);
            int humans = roster.Count(r => r != null && !r.IsAi);
            PanelTitle(partyPanel.transform, L.T("plaza.party"), L.F("plaza.humans", humans, BattleRules.MaxArthurs - humans), 584);
            for (int i = 0; i < BattleRules.MaxArthurs; i++)
                SeatCard(partyPanel.transform, i, roster[i]).TopLeft(16, 72 + i * 134, 552, 124);

            float controlsY = 72 + BattleRules.MaxArthurs * 134 + 6;
            bool ready = coop.Me.Ready;
            float chipX = 16;
            foreach (var job in Jobs)
            {
                var captured = job;
                var chip = Ui.Chip(partyPanel.transform, CardText.JobName(job), job == myJob, () =>
                {
                    if (ready)
                        return;
                    myJob = captured;
                    profile.MainJob = captured;
                    ProfileStore.Save(profile);
                    coop.Me = MyInfo();
                    coop.SendUpdate();
                    ShowPlaza();
                }, 128, 36);
                ((RectTransform)chip.transform).TopLeft(chipX, controlsY, 128, 36);
                chipX += 134;
            }
            var readyButton = Ui.PrimaryButton(partyPanel.transform, L.T(ready ? "plaza.unready" : "plaza.ready"), Ui.Body, ToggleReady, out var readyLabel);
            ((RectTransform)readyButton.transform).TopLeft(16, controlsY + 50, 270, 48);
            if (ready)
                readyLabel.color = Ui.Ink;
            var leave = Ui.FrameButton(partyPanel.transform, L.T("plaza.leave"), Ui.Body, () => { LeaveCoop(); ShowPlaza(); }, out var leaveLabel);
            leaveLabel.color = Ui.Danger;
            ((RectTransform)leave.transform).TopLeft(298, controlsY + 50, 270, 48);

            string note = host
                ? (coop.Room.CanStart(out var reason) ? "" : L.T(reason))
                : ready ? L.T("plaza.waitHost") : "";
            var noteLabel = Ui.Label(partyPanel.transform, note, Ui.Small, Ui.Dim, TextAnchor.MiddleLeft);
            noteLabel.rectTransform.TopLeft(20, controlsY + 108, 540, 24);

            if (host)
            {
                var go = Ui.RoundButton(overlayLayer, L.T("plaza.go"), 36, Ui.Wax, StartCoopFromHost, out _);
                ((RectTransform)go.transform).At(0.5f, 0, 222, 118, 150, 150);
            }
        }

        /// <summary>자리 한 칸: 초상 · 이름 · 직업 · 호스트/나 표시 · 준비 도장. 빈자리는 AI가 채운다고 적는다.</summary>
        private RectTransform SeatCard(Transform parent, int seat, PlayerInfo info)
        {
            bool mine = seat == coop.Seat;
            var rootRect = Ui.Rect(parent, "Seat" + seat);
            var card = Ui.Plate(rootRect, "Card", info != null ? 0.95f : 0.6f, 6, mine ? Ui.Panel2 : (Color?)null, mine ? Ui.Gold : (Color?)null);
            card.rectTransform.Fill();
            card.raycastTarget = false;
            if (info == null)
            {
                var hole = Ui.Box(card.transform, "Hole", Ui.Ink.WithAlpha(0.6f), 5);
                hole.rectTransform.TopLeft(14, 14, 96, 96);
                hole.raycastTarget = false;
                Ui.Label(hole.transform, (seat + 1).ToString(), Ui.H1, Ui.Dim.WithAlpha(0.4f), TextAnchor.MiddleCenter, bold: true);
                var empty = Ui.Heading(card.transform, L.T("plaza.seatEmpty"), Ui.H3, Ui.Dim, TextAnchor.UpperLeft);
                empty.rectTransform.TopLeft(128, 26, 300, 30);
                var ai = Ui.Label(card.transform, L.T("plaza.seatAi"), Ui.Caption, Ui.Dim.WithAlpha(0.8f), TextAnchor.UpperLeft);
                ai.rectTransform.TopLeft(128, 60, 380, 20);
                return rootRect;
            }

            var portrait = Ui.Portrait(card.transform, info.Job, 96, 5);
            portrait.rectTransform.TopLeft(14, 14, 96, 96);
            var name = Ui.Heading(card.transform, info.Name, Ui.H3, mine ? Ui.GoldHi : Ui.Text, TextAnchor.UpperLeft);
            name.rectTransform.TopLeft(128, 18, 280, 30);
            var job = Ui.Label(card.transform, $"{CardText.JobName(info.Job)} · {JobRole(info.Job)}", Ui.Caption, Ui.Dim, TextAnchor.UpperLeft);
            job.rectTransform.TopLeft(128, 52, 300, 18);
            string stats = Coop.ValidateDeck(info.Deck) == null
                ? L.F("battle.party.stats", ArthurStats.MaxHp(info.Job, info.Deck), ArthurStats.Defense(info.Job, info.Deck)).TrimEnd(' ', '·')
                : L.T("coop.badDeck");
            var statsLabel = Ui.Label(card.transform, stats, Ui.Caption, Ui.Text, TextAnchor.UpperLeft);
            statsLabel.rectTransform.TopLeft(128, 76, 300, 18);

            float tagX = 552 - 16;
            if (seat == 0)
            {
                var tag = Ui.Pill(card.transform, L.T("plaza.host"), Ui.Caption, out var pill);
                pill.color = Ui.Gold.WithAlpha(0.9f);
                tag.color = Ui.Ink;
                pill.rectTransform.TopLeft(tagX - 72, 14, 72, 22);
                tagX -= 78;
            }
            if (mine)
            {
                var tag = Ui.Pill(card.transform, L.T("plaza.you"), Ui.Caption, out var pill);
                pill.color = Ui.Good.WithAlpha(0.9f);
                tag.color = Ui.Ink;
                pill.rectTransform.TopLeft(tagX - 48, 14, 48, 22);
            }

            if (info.Ready)
            {
                var seal = Ui.Icon(card.transform, "UI/ui_ready_check", 44);
                if (seal != null)
                    seal.rectTransform.TopRight(18, 44, 44, 44);
                var readyLabel = Ui.Label(card.transform, L.T("plaza.readyMark"), Ui.Caption, Ui.Good, TextAnchor.MiddleRight, bold: true);
                readyLabel.rectTransform.TopRight(16, 92, 160, 18);
            }
            else
            {
                var waiting = Ui.Label(card.transform, L.T("plaza.notReady"), Ui.Caption, Ui.Dim, TextAnchor.MiddleRight);
                waiting.rectTransform.TopRight(16, 92, 160, 18);
            }
            return rootRect;
        }

        // ───────────────────────── 연결 ─────────────────────────

        private void HostRoom()
        {
            if (coop != null)
                return;
            var client = CoopClient.Host(Coop.DefaultPort, CurrentQuest.Id, GameSettings.PlanSeconds,
                job => DeckRules.Validate(profile, profile.DeckFor(job)) == null ? profile.BattleDeck(job) : StarterDecks.For(job),
                job => CardText.JobName(job), out string error);
            if (client == null)
            {
                Toast(L.F("plaza.hostFailed", error));
                return;
            }
            coop = client;
            coop.Me = MyInfo();
            coop.QuestId = CurrentQuest.Id;
            coop.SendHello();
            Sound.Play("sfx_stamp", "sfx_button");
            ShowPlaza();
        }

        private void JoinRoom()
        {
            if (coop != null)
                return;
            var client = CoopClient.Join(joinAddress, out string error);
            if (client == null)
            {
                plazaStatus = L.F("plaza.joinFailed", error);
                Toast(plazaStatus);
                ShowPlaza();
                return;
            }
            plazaStatus = null;
            coop = client;
            coop.Me = MyInfo();
            coop.SendHello();
            ShowPlaza();
        }

        private void ToggleReady()
        {
            if (coop == null)
                return;
            if (!coop.Me.Ready)
            {
                string problem = DeckRules.Validate(profile, profile.DeckFor(myJob));
                if (problem != null)
                {
                    Toast(L.F("plaza.deckProblem", problem));
                    return;
                }
            }
            coop.Me = MyInfo();
            coop.Me.Ready = !coop.Me.Ready;
            coop.SendUpdate();
            Sound.Play("sfx_stamp", "sfx_button");
        }

        private void StartCoopFromHost()
        {
            if (coop == null || !coop.IsHost)
                return;
            if (!coop.Room.CanStart(out string reason))
            {
                Toast(L.T(reason));
                return;
            }
            coop.Room.Start(Environment.TickCount);
        }

        private void LeaveCoop()
        {
            coop?.Close();
            coop = null;
            coopClockRunning = false;
        }

        private void HostLost(string key)
        {
            bool inBattle = session != null;
            LeaveCoop();
            Toast(L.T(key));
            if (inBattle || !plazaOpen)
                ShowHome();
            else
                ShowPlaza();
        }

        private void OnApplicationQuit()
        {
            coop?.Close();
            LeavePlaza();
        }

        // ───────────────────────── 매 프레임 ─────────────────────────

        /// <summary>호스트면 방을 돌리고, 호스트가 보낸 메시지를 처리한다. 연출 중에는 다음 메시지를 기다리게 둔다.</summary>
        private void TickCoop()
        {
            if (coop == null)
                return;
            coop.TickHost(Time.unscaledDeltaTime);
            if (coop.Link == null || !coop.Link.Alive)
            {
                HostLost(coop.IsHost ? "coop.lost" : "plaza.hostLeft");
                return;
            }
            if (session != null && resolving)
                return;
            int guard = 0;
            while (coop != null && guard++ < 64 && coop.TryReceive(out var message))
                HandleCoopMessage(message);
        }

        private void HandleCoopMessage(NetMessage m)
        {
            switch (m.Type)
            {
                case Coop.Welcome:
                    coop.Seat = m.Int(0);
                    break;
                case Coop.Reject:
                {
                    string text = L.T(m[0]);
                    if (coop.Seat < 0)
                    {
                        plazaStatus = L.F("plaza.rejected", text);
                        LeaveCoop();
                        ShowPlaza();
                    }
                    else
                        Toast(text);
                    break;
                }
                case Coop.Roster:
                    coop.QuestId = m[0];
                    coop.PlanSeconds = Coop.ReadDouble(m, 1, coop.PlanSeconds);
                    coop.ReadRoster(m, 2);
                    if (plazaOpen)
                        ShowPlaza();
                    break;
                case Coop.Start:
                    coop.QuestId = m[1];
                    coop.PlanSeconds = Coop.ReadDouble(m, 2, coop.PlanSeconds);
                    coop.ReadRoster(m, 3);
                    StartCoopBattle(m.Int(0));
                    break;
                case Coop.Clock:
                    if (session != null && m.Int(0) == session.Turn)
                    {
                        coopClockRunning = true;
                        timeLeft = (float)Coop.ReadDouble(m, 1, PlanSeconds);
                        planElapsed = 0;
                    }
                    break;
                case Coop.Submitted:
                    if (session != null && m.Int(0) == session.Turn && m.Int(1) >= 0 && m.Int(1) < coop.Submitted.Length)
                    {
                        coop.Submitted[m.Int(1)] = true;
                        RefreshView();
                    }
                    break;
                case Coop.Signaled:
                    if (session != null && m.Int(0) == session.Turn && session.Phase == BattlePhase.Planning)
                        ApplySignal(m.Int(1), (SignalKind)m.Int(2), m.Int(3, -1) >= 0 ? (Element?)(Element)m.Int(3) : null, m.Int(4, -1));
                    break;
                case Coop.Resolve:
                    if (session != null && m.Int(0) == session.Turn && session.Phase == BattlePhase.Planning)
                        ApplyResolve(m);
                    break;
                case Coop.Left:
                {
                    int seat = m.Int(0);
                    if (seat >= 0 && seat < coop.Roster.Length && coop.Roster[seat] != null)
                        coop.Roster[seat].IsAi = true;
                    Toast(L.F("plaza.left", m[1]));
                    if (session != null)
                        Log($"<color=#7A6A50>{L.F("plaza.left", m[1])}</color>");
                    break;
                }
                case Coop.Closed:
                    HostLost("plaza.hostLeft");
                    break;
            }
        }

        private void StartCoopBattle(int seed)
        {
            if (coop.Seat < 0 || coop.Roster[coop.Seat] == null)
                return;
            quest = QuestCatalog.Get(coop.QuestId) ?? CurrentQuest;
            setupRegion = null;
            Me = coop.Seat;
            myJob = coop.Roster[Me].Job;
            var setup = Coop.BuildSetup(seed, quest.Id, coop.Roster, job => CardText.JobName(job));
            LaunchBattle(setup);
        }

        /// <summary>호스트가 공개한 모두의 카드를 내 세션에 넣고 처리한다. 지문이 다르면 알린다 (결과가 어긋날 수 있다).</summary>
        private void ApplyResolve(NetMessage m)
        {
            if (session.Fingerprint() != m.Int(1))
            {
                Debug.LogWarning($"Coop desync at turn {session.Turn}: mine {session.Fingerprint()} host {m.Int(1)}");
                Toast(L.F("coop.desync", session.Turn));
            }
            for (int i = 0; i < BattleRules.MaxArthurs && i < session.Arthurs.Count; i++)
            {
                if (session.Arthurs[i].IsAlive)
                    session.Submit(i, Coop.DecodePlays(m[2 + i]));
            }
            ResolveNow();
        }

        private void SendSubmitToHost()
        {
            if (coop == null || session == null)
                return;
            string plays = session.Submissions.TryGetValue(Me, out var mine) ? Coop.EncodePlays(mine) : "";
            coop.Send(new NetMessage(Coop.Submit, session.Turn.ToString(), plays));
        }
    }
}
