using System;
using System.Collections.Generic;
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
        private bool plazaJoinTab;

        private bool InCoop => coop != null;

        /// <summary>이 자리가 이번 턴 선택을 마쳤는지. 내 것은 세션이, 남의 것은 호스트가 알려 준 표가 안다.</summary>
        private bool Ready(int index) => session.HasSubmitted(index) || (coop != null && coop.Submitted[index]);

        // 호스트는 출발이 곧 준비라 늘 준비 상태로 보낸다
        private PlayerInfo MyInfo() => new PlayerInfo { Name = profile.Name, Job = myJob, Deck = profile.BattleDeck(myJob), Ready = coop != null && coop.IsHost };

        // ───────────────────────── 광장 화면 ─────────────────────────

        /// <summary>파티 모집을 어디서 열었는지 (광장 게시판이면 광장, 접수대면 접수대). 나가기는 거기로 돌아간다.</summary>
        private Action plazaBack;

        private void ShowPlazaFrom(Action back)
        {
            plazaBack = back;
            ShowPlaza();
        }

        private void ShowPlaza()
        {
            ClearScreens();
            ApplyBackground(Art.Get("Backgrounds/bg_guild_desk") != null ? "Backgrounds/bg_guild_desk" : "Backgrounds/bg_title");
            Sound.Music("bgm_guild");
            plazaOpen = true;
            // 광장에는 방을 연 사람만 「파티 모집 중」으로 보인다 (게시판에서 그 사람의 방에 들어간다)
            SendPlazaStatus(coop != null && coop.IsHost ? 1 : 0);
            BuildPlaza(animate: true);
        }

        /// <summary>같은 화면을 다시 그린다 (자리 · 준비가 바뀔 때). 화면 전환 연출 없이 내용만.</summary>
        private void RefreshPlaza()
        {
            if (!plazaOpen)
                return;
            Ui.Clear(overlayLayer);
            BuildPlaza(animate: false);
        }

        private void BuildPlaza(bool animate)
        {
            if (coop == null)
            {
                PartyScreen.BuildEntry(overlayLayer, new PartyScreen.EntryView
                {
                    Profile = profile,
                    Job = myJob,
                    JoinTab = plazaJoinTab,
                    Address = joinAddress,
                    Status = plazaStatus,
                    // 스팀이 켜져 있으면 방은 스팀 로비, 아니면 광장 서버 중계, 그것도 없으면 주소 (Docs/설계_스팀_온라인.md 1장)
                    Recent = SteamOnline || PlazaOnline ? null : RecentRooms(),
                    Rooms = SteamOnline ? SteamRoomChips() : PlazaOnline ? OpenRooms().Select(r => (r.id, r.name, RoomCode.Encode(r.id))).ToList() : null,
                    Relay = SteamOnline || PlazaOnline || Web.WebBridge.IsWeb, // 웹은 IP로 못 받는다: 늘 방 코드 화면
                    Code = SteamOnline ? SteamNextCode() : PlazaOnline ? RoomCode.Encode(plazaMyId) : null,
                }, new PartyScreen.EntryActions
                {
                    Host = HostRoom,
                    Join = JoinRoom,
                    JoinRoomOf = JoinRoomOf,
                    Back = () => { LeaveCoop(); (plazaBack ?? ShowDesk)(); },
                    TabChanged = join => plazaJoinTab = join,
                    AddressChanged = value => joinAddress = value,
                    Blocked = () => settingsOpen,
                });
                return;
            }

            string problem = null;
            if (coop.IsHost && !coop.Room.CanStart(out var reason))
            {
                // 누가 준비 중인지 이름으로 (그 밖의 이유는 문구 그대로)
                var waiting = coop.Roster.FirstOrDefault(r => r != null && !r.IsAi && !r.Ready);
                problem = reason == "plaza.needReady" && waiting != null ? L.F("plaza.notReadyWho", waiting.Name) : L.T(reason);
            }
            PartyScreen.BuildRoom(overlayLayer, new PartyScreen.RoomView
            {
                IsHost = coop.IsHost,
                MySeat = coop.Seat,
                Roster = coop.Roster,
                Quest = QuestCatalog.Get(coop.QuestId) ?? CurrentQuest,
                // 광장 중계로 연 방(포트를 열지 않음)은 주소 대신 방 코드
                Address = !coop.IsHost ? coop.HostAddress : coop.Server == null ? null : PartyScreen.PreferredAddresses().FirstOrDefault() ?? coop.HostAddress,
                Code = SteamLobby.Current != 0 ? SteamLobby.CurrentCode
                    : coop.Link is RelayLink relay ? RoomCode.Encode(relay.PeerId) : coop.IsHost && coop.Server == null ? RoomCode.Encode(plazaMyId) : null,
                Problem = problem,
                Animate = animate,
            }, new PartyScreen.RoomActions
            {
                ChangeJob = ChangePartyJob,
                ToggleReady = ToggleReady,
                ChangeQuest = () => OpenQuestCounter(true),
                Go = StartCoopFromHost,
                Leave = () => { LeaveCoop(); ShowPlaza(); },
                Invite = SteamLobby.Current != 0 ? InviteSteamFriends : (Action)null,
                Blocked = () => settingsOpen,
            }, this);
        }

        /// <summary>
        /// 내 직업을 옆으로 바꾼다. 다른 사람이 이미 고른 직업은 건너뛴다 (한 직업에 한 사람).
        /// 참가자는 준비하면 잠기고, 호스트는 출발이 곧 준비라 언제든 바꾼다.
        /// </summary>
        private void ChangePartyJob(int step)
        {
            if (coop == null || coop.Seat < 0 || (!coop.IsHost && coop.Me.Ready))
                return;
            var others = coop.Roster.Where((r, i) => i != coop.Seat && r != null && !r.IsAi).Select(r => r.Job).ToList();
            int at = Array.IndexOf(Jobs, myJob);
            for (int n = 1; n < Jobs.Length; n++)
            {
                var next = Jobs[((at + step * n) % Jobs.Length + Jobs.Length) % Jobs.Length];
                if (others.Contains(next))
                    continue;
                myJob = next;
                profile.MainJob = next;
                ProfileStore.Save(profile);
                coop.Me = MyInfo();
                coop.SendUpdate();
                Sound.Play("sfx_card_flip", "sfx_button", 0.4f);
                RefreshPlaza();
                return;
            }
        }

        /// <summary>호스트가 정해 준 내 자리의 직업이 내가 고른 것과 다르면 (이미 누가 고른 직업이었다) 따르고, 그 직업의 내 덱을 보낸다.</summary>
        private void FollowSeatJob()
        {
            if (coop == null || coop.Seat < 0 || coop.Roster[coop.Seat] == null)
                return;
            var seatJob = coop.Roster[coop.Seat].Job;
            if (seatJob == myJob)
                return;
            myJob = seatJob;
            coop.Me = MyInfo();
            coop.SendUpdate();
        }

        // ───────────────────────── 최근에 들어간 방 ─────────────────────────

        private const string RecentKey = "plaza.recent";

        /// <summary>최근에 들어간 방 셋 (주소, 호스트 이름). 페스티벌에서 노트북마다 다시 치지 않게.</summary>
        private static List<(string address, string name)> RecentRooms()
        {
            var list = new List<(string, string)>();
            foreach (var entry in PlayerPrefs.GetString(RecentKey, "").Split(';'))
            {
                var parts = entry.Split('|');
                // 예전 판이 중계 방의 호스트 이름을 주소 자리에 적어 둔 것은 건너뛴다 (주소는 . 이나 : 가 있다)
                if (parts.Length == 2 && parts[0].Length > 0 && (parts[0].Contains(".") || parts[0].Contains(":")))
                    list.Add((parts[0], parts[1]));
            }
            return list;
        }

        private static void RememberRoom(string address, string hostName)
        {
            if (string.IsNullOrWhiteSpace(address))
                return;
            address = address.Trim();
            var list = RecentRooms().Where(r => r.address != address).ToList();
            list.Insert(0, (address, (hostName ?? "").Replace("|", " ").Replace(";", " ")));
            PlayerPrefs.SetString(RecentKey, string.Join(";", list.Take(3).Select(r => r.address + "|" + r.name)));
            PlayerPrefs.Save();
        }

        // ───────────────────────── 연결 ─────────────────────────

        private void HostRoom()
        {
            if (coop != null)
                return;
            if (SteamOnline)
            {
                HostSteamRoom();
                return;
            }
            // 체험 모드 협동은 처음 하는 둘이라 턴 시간을 넉넉히 (설정이 더 길면 그것)
            var client = CoopClient.Host(Coop.DefaultPort, CurrentQuest.Id, festival ? Math.Max(40, GameSettings.PlanSeconds) : GameSettings.PlanSeconds,
                job => DeckRules.Validate(profile, profile.DeckFor(job)) == null ? profile.BattleDeck(job) : StarterDecks.For(job),
                job => CardText.JobName(job), out string error,
                // 광장 서버에 붙어 있으면 참가는 서버 중계로 온다: 포트를 열지 않아 방화벽 허용 창이 뜨지 않는다
                // 웹 빌드는 포트를 열 수 없다: 늘 광장 서버 중계로만
                listen: !PlazaOnline && !Web.WebBridge.IsWeb);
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

        /// <summary>광장 게시판에서 고른 방에 들어간다. 주소 없이 광장 서버가 중계한다.</summary>
        private void JoinRoomOf(int hostUserId, string hostName)
        {
            if (coop != null)
                return;
            if (SteamOnline)
            {
                JoinSteamRoomAt(hostUserId);
                return;
            }
            if (!PlazaOnline)
            {
                plazaStatus = L.T("plaza.needPlaza");
                RefreshPlaza();
                return;
            }
            plazaStatus = null;
            coop = CoopClient.JoinRelay(new RelayLink(hostUserId, SendRelay), hostName);
            coop.Me = MyInfo();
            coop.SendHello();
            Sound.Play("sfx_stamp", "sfx_button");
            ShowPlaza();
        }

        private void JoinRoom()
        {
            if (coop != null)
                return;
            if (SteamOnline)
            {
                JoinSteamByCode();
                return;
            }
            // 광장 서버에 붙어 있으면 방은 서버가 중계한다: 방 코드(4글자)로 찾는다. 빈칸이면 열린 방이 하나일 때 그리로
            if (PlazaOnline)
            {
                string typed = (joinAddress ?? "").Trim().ToUpperInvariant();
                if (typed.Length == 0)
                {
                    JoinOpenRoomOrAsk();
                    return;
                }
                if (RoomCode.TryDecode(typed, out int hostId))
                {
                    var room = OpenRooms().FirstOrDefault(r => r.id == hostId);
                    if (room.name != null)
                    {
                        JoinRoomOf(room.id, room.name);
                        return;
                    }
                }
                plazaStatus = L.F("plaza.codeNotFound", typed);
                Sound.Play("sfx_defeat", "sfx_button", 0.3f);
                RefreshPlaza();
                return;
            }
            if (Web.WebBridge.IsWeb)
            {
                // 웹 빌드는 주소로 직접 붙을 수 없다 (브라우저는 소켓을 못 연다): 광장 서버가 있어야 방에 들어간다
                plazaStatus = L.T("plaza.needPlaza");
                RefreshPlaza();
                return;
            }
            var client = CoopClient.Join(joinAddress, out string error, 4000);
            if (client == null)
            {
                plazaStatus = L.F("plaza.joinFailed", error);
                Sound.Play("sfx_defeat", "sfx_button", 0.3f);
                RefreshPlaza();
                return;
            }
            plazaStatus = null;
            coop = client;
            coop.Me = MyInfo();
            coop.SendHello();
            ShowPlaza();
        }

        /// <summary>광장에 열린 방이 하나면 바로 들어가고, 없거나 여럿이면 그렇게 알린다.</summary>
        private void JoinOpenRoomOrAsk()
        {
            var rooms = OpenRooms();
            if (rooms.Count == 1)
            {
                JoinRoomOf(rooms[0].id, rooms[0].name);
                return;
            }
            plazaStatus = L.T(rooms.Count == 0 ? "plaza.noRoomYet" : "plaza.pickRoom");
            Sound.Play("sfx_defeat", "sfx_button", 0.3f);
            RefreshPlaza();
        }

        private void ToggleReady()
        {
            // 호스트는 준비 단계가 없다 (출발이 곧 준비)
            if (coop == null || coop.IsHost)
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
            bool ready = !coop.Me.Ready;
            coop.Me = MyInfo();
            coop.Me.Ready = ready;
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
            // 전투가 시작되면 스팀 방 목록에서 빠진다
            SteamLobby.SetJoinable(false);
        }

        private void LeaveCoop()
        {
            coop?.Close();
            coop = null;
            SteamLobby.Leave();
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
            LeaveCoop();
            LeavePlaza();
            SteamNet.Shutdown();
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
                    else if (m[0] == "coop.jobTaken")
                    {
                        // 그사이 누가 그 직업을 골랐다: 돌아온 자리 정보를 따른다
                        Toast(text);
                        FollowSeatJob();
                        RefreshPlaza();
                    }
                    else
                        Toast(text);
                    break;
                }
                case Coop.Roster:
                    coop.QuestId = m[0];
                    coop.PlanSeconds = Coop.ReadDouble(m, 1, coop.PlanSeconds);
                    coop.ReadRoster(m, 2);
                    FollowSeatJob();
                    // 최근 방은 주소로 들어간 것만 (중계로 들어간 방은 주소가 아니라 이름이라 다시 쓸 수 없다)
                    if (!coop.IsHost && coop.Seat >= 0 && coop.Roster[0] != null && !(coop.Link is RelayLink))
                        RememberRoom(coop.HostAddress, coop.Roster[0].Name);
                    RefreshPlaza();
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
