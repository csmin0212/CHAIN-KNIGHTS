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

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 스팀으로 여는 협력 방 (Docs/설계_스팀_온라인.md). 스팀이 켜져 있으면 방 열기 · 참가가 모두 스팀 로비 + P2P로 간다.
    /// 광장 서버는 그대로 광장 · 채팅만 맡는다. 스팀이 꺼져 있으면 이 파일의 길은 쓰이지 않는다.
    /// </summary>
    public sealed partial class BattleScreen
    {
        private bool SteamOnline => SteamNet.Ready;
        /// <summary>참가 탭의 「열린 방」 (스팀 로비 목록). 방 칩의 번호는 이 목록의 순번.</summary>
        private List<SteamLobby.Room> steamRooms = new List<SteamLobby.Room>();
        private float steamListAt = -99;
        private bool steamListing, steamBusy;
        /// <summary>방을 열면 쓸 코드 (입장 화면에 미리 보여 준다).</summary>
        private string steamNextCode;
        /// <summary>스팀 초대로 켜졌거나 초대를 받았는데 아직 못 들어간 로비.</summary>
        private ulong steamPendingLobby;

        private void InitSteam()
        {
            SteamNet.Init();
            if (!SteamNet.Ready)
            {
                Debug.Log("[steam] off: " + SteamNet.InitError);
                return;
            }
            SteamNet.AcceptFrom = AcceptSteamSession;
            SteamNet.SessionFailed += id => coop?.SteamPeerLeft(id);
            SteamLobby.MemberLeft += id => coop?.SteamPeerLeft(id);
            SteamNet.LobbyJoinRequested += id => steamPendingLobby = id;
            steamPendingLobby = SteamNet.LaunchLobby();
        }

        /// <summary>
        /// P2P 세션 요청: 참가자는 호스트만. 호스트는 스팀 방을 열어 둔 동안 받는다 — 로비 명단이 첫 메시지보다 늦게 갱신될 수 있어
        /// 명단으로 거르면 갓 들어온 사람의 hello가 버려진다. 자리가 없으면 방(CoopRoom)이 거절하고 연결을 닫는다.
        /// </summary>
        private bool AcceptSteamSession(ulong from)
        {
            if (coop == null)
                return false;
            return coop.KnowsSteamPeer(from) || (coop.IsHost && SteamLobby.Current != 0);
        }

        /// <summary>매 프레임 (TickCoop 앞): 스팀 콜백, 들어온 협력 메시지, 참가 탭의 방 목록, 받은 초대.</summary>
        private void TickSteam()
        {
            SteamNet.Tick();
            if (!SteamOnline)
                return;
            SteamNet.Pump((from, payload) => coop?.RouteSteam(from, payload));
            if (plazaOpen && coop == null && plazaJoinTab && !steamListing && Time.unscaledTime - steamListAt > 5f)
                RefreshSteamRooms();
            // 초대는 전투 · 대화 · 다른 방이 아닐 때 받는다 (그 사이에는 기다렸다가)
            if (steamPendingLobby != 0 && coop == null && session == null && !steamBusy && !tutorialActive && !settingsOpen)
            {
                ulong lobby = steamPendingLobby;
                steamPendingLobby = 0;
                plazaJoinTab = true;
                if (!plazaOpen)
                    ShowPlazaFrom(ShowHome);
                JoinSteamLobby(lobby);
            }
        }

        private void RefreshSteamRooms()
        {
            steamListing = true;
            steamListAt = Time.unscaledTime;
            SteamLobby.List(null, rooms =>
            {
                steamListing = false;
                steamRooms = rooms;
                if (plazaOpen && coop == null)
                    RefreshPlaza();
            });
        }

        private List<(int id, string name, string code)> SteamRoomChips() =>
            steamRooms.Select((r, i) => (i, string.IsNullOrEmpty(r.Host) ? "?" : r.Host, r.Code)).ToList();

        private string SteamNextCode() => steamNextCode ??= SteamLobby.NewCode();

        private void HostSteamRoom()
        {
            if (coop != null || steamBusy)
                return;
            var client = CoopClient.Host(Coop.DefaultPort, CurrentQuest.Id, festival ? Math.Max(40, GameSettings.PlanSeconds) : GameSettings.PlanSeconds,
                job => DeckRules.Validate(profile, profile.DeckFor(job)) == null ? profile.BattleDeck(job) : StarterDecks.For(job),
                job => CardText.JobName(job), out string error, listen: false);
            if (client == null)
            {
                Toast(L.F("plaza.hostFailed", error));
                return;
            }
            steamBusy = true;
            plazaStatus = L.T("steam.opening");
            RefreshPlaza();
            string code = SteamNextCode();
            SteamLobby.Create(code, profile.Name, CurrentQuest.Id, (lobby, why) =>
            {
                steamBusy = false;
                if (lobby == 0)
                {
                    plazaStatus = null;
                    Toast(L.F("plaza.hostFailed", why));
                    RefreshPlaza();
                    return;
                }
                steamNextCode = null;
                plazaStatus = null;
                coop = client;
                coop.Me = MyInfo();
                coop.QuestId = CurrentQuest.Id;
                coop.SendHello();
                Sound.Play("sfx_stamp", "sfx_button");
                ShowPlaza();
            });
        }

        /// <summary>코드 입력 칸의 「참가」: 빈칸이면 열린 방이 하나일 때 그리로, 아니면 그 코드의 로비를 찾는다.</summary>
        private void JoinSteamByCode()
        {
            if (coop != null || steamBusy)
                return;
            string typed = (joinAddress ?? "").Trim().ToUpperInvariant();
            if (typed.Length == 0)
            {
                if (steamRooms.Count == 1)
                {
                    JoinSteamLobby(steamRooms[0].Id);
                    return;
                }
                plazaStatus = L.T(steamRooms.Count == 0 ? "plaza.noRoomYet" : "plaza.pickRoom");
                Sound.Play("sfx_defeat", "sfx_button", 0.3f);
                RefreshPlaza();
                return;
            }
            steamBusy = true;
            plazaStatus = L.T("steam.finding");
            RefreshPlaza();
            SteamLobby.List(typed, rooms =>
            {
                steamBusy = false;
                if (rooms.Count == 0)
                {
                    plazaStatus = L.F("plaza.codeNotFound", typed);
                    Sound.Play("sfx_defeat", "sfx_button", 0.3f);
                    RefreshPlaza();
                    return;
                }
                JoinSteamLobby(rooms[0].Id);
            });
        }

        /// <summary>「열린 방」 칩: 목록 순번으로.</summary>
        private void JoinSteamRoomAt(int index)
        {
            if (index >= 0 && index < steamRooms.Count)
                JoinSteamLobby(steamRooms[index].Id);
        }

        private void JoinSteamLobby(ulong lobbyId)
        {
            if (coop != null || steamBusy)
                return;
            steamBusy = true;
            plazaStatus = L.T("steam.joining");
            RefreshPlaza();
            SteamLobby.Join(lobbyId, (owner, hostName, why) =>
            {
                steamBusy = false;
                if (owner == 0)
                {
                    plazaStatus = L.F("plaza.joinFailed", why == "version" ? L.T("steam.otherVersion") : why);
                    Sound.Play("sfx_defeat", "sfx_button", 0.3f);
                    RefreshPlaza();
                    return;
                }
                if (owner == SteamNet.MyId)
                {
                    // 내 로비에 다시 들어온 셈: 그냥 나온다
                    SteamLobby.Leave();
                    plazaStatus = null;
                    RefreshPlaza();
                    return;
                }
                plazaStatus = null;
                coop = CoopClient.JoinSteam(owner, hostName);
                coop.Me = MyInfo();
                coop.SendHello();
                Sound.Play("sfx_stamp", "sfx_button");
                ShowPlaza();
            });
        }

        private void InviteSteamFriends()
        {
            if (!SteamLobby.Invite())
                Toast(L.T("steam.inviteFailed"));
        }
    }
}
