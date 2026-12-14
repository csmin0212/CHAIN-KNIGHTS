#if !UNITY_WEBGL
// 웹 빌드에는 스팀이 없다: 같은 모양의 빈 껍데기는 SteamStubs.WebGL.cs
using System;
using System.Collections.Generic;
using ChainKnights.Core.Net;
using Steamworks;
using UnityEngine;

namespace ChainKnights.Client.Net
{
    /// <summary>
    /// 협력 방 = 스팀 로비 (Docs/설계_스팀_온라인.md 2장). 열기 · 목록 · 코드로 찾기 · 들어가기 · 나가기 · 초대.
    /// 로비 데이터: ck(프로토콜 판) · code(방 코드 4글자) · host(호스트 이름) · quest(의뢰 Id).
    /// 결과는 모두 콜백으로 (스팀 콜백은 SteamNet.Tick 안, 메인 스레드에서 온다).
    /// </summary>
    public static class SteamLobby
    {
        public const int MaxMembers = 4;
        private const string KeyVersion = "ck";
        private const string KeyCode = "code";
        private const string KeyHost = "host";
        private const string KeyQuest = "quest";

        public struct Room
        {
            public ulong Id;
            public string Code;
            public string Host;
            public string Quest;
            public int Members;
        }

        /// <summary>지금 들어가 있는 로비 (없으면 0).</summary>
        public static ulong Current { get; private set; }
        public static string CurrentCode { get; private set; }
        public static bool IsOwner => Current != 0 && SteamNet.Ready && SteamMatchmaking.GetLobbyOwner(new CSteamID(Current)).m_SteamID == SteamNet.MyId;
        public static ulong Owner => Current != 0 && SteamNet.Ready ? SteamMatchmaking.GetLobbyOwner(new CSteamID(Current)).m_SteamID : 0;

        /// <summary>내 로비에서 누가 나갔다 (SteamID).</summary>
        public static event Action<ulong> MemberLeft;

        private static CallResult<LobbyCreated_t> created;
        private static CallResult<LobbyMatchList_t> listed;
        private static CallResult<LobbyEnter_t> entered;
        private static Callback<LobbyChatUpdate_t> chatUpdate;
        private static readonly System.Random random = new System.Random();

        private static void Hook()
        {
            if (chatUpdate != null)
                return;
            created = CallResult<LobbyCreated_t>.Create();
            listed = CallResult<LobbyMatchList_t>.Create();
            entered = CallResult<LobbyEnter_t>.Create();
            chatUpdate = Callback<LobbyChatUpdate_t>.Create(update =>
            {
                const uint gone = (uint)(EChatMemberStateChange.k_EChatMemberStateChangeLeft | EChatMemberStateChange.k_EChatMemberStateChangeDisconnected
                    | EChatMemberStateChange.k_EChatMemberStateChangeKicked | EChatMemberStateChange.k_EChatMemberStateChangeBanned);
                if (update.m_ulSteamIDLobby == Current && (update.m_rgfChatMemberStateChange & gone) != 0)
                    MemberLeft?.Invoke(update.m_ulSteamIDUserChanged);
            });
        }

        /// <summary>새 방 코드 (RoomCode 글자판 4글자, 무작위). 겹치면 찾을 때 먼저 나온 방으로 간다: 33만 가지라 드물다.</summary>
        public static string NewCode()
        {
            var chars = new char[RoomCode.Length];
            for (int i = 0; i < chars.Length; i++)
                chars[i] = RoomCode.Alphabet[random.Next(RoomCode.Alphabet.Length)];
            return new string(chars);
        }

        /// <summary>방을 연다. done(로비 id, 실패 이유) — 실패면 id 0.</summary>
        public static void Create(string code, string hostName, string questId, Action<ulong, string> done)
        {
            if (!SteamNet.Ready)
            {
                done(0, "steam");
                return;
            }
            Hook();
            Leave();
            var call = SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypePublic, MaxMembers);
            created.Set(call, (result, ioFailure) =>
            {
                if (ioFailure || result.m_eResult != EResult.k_EResultOK || result.m_ulSteamIDLobby == 0)
                {
                    done(0, ioFailure ? "io" : result.m_eResult.ToString());
                    return;
                }
                var lobby = new CSteamID(result.m_ulSteamIDLobby);
                SteamMatchmaking.SetLobbyData(lobby, KeyVersion, NetVersion.Protocol.ToString());
                SteamMatchmaking.SetLobbyData(lobby, KeyCode, code);
                SteamMatchmaking.SetLobbyData(lobby, KeyHost, hostName ?? "");
                SteamMatchmaking.SetLobbyData(lobby, KeyQuest, questId ?? "");
                Current = result.m_ulSteamIDLobby;
                CurrentCode = code;
                done(Current, null);
            });
        }

        public static void SetQuest(string questId)
        {
            if (Current != 0 && IsOwner)
                SteamMatchmaking.SetLobbyData(new CSteamID(Current), KeyQuest, questId ?? "");
        }

        /// <summary>전투가 시작되면 새 사람을 받지 않는다 (목록에서도 빠진다).</summary>
        public static void SetJoinable(bool joinable)
        {
            if (Current != 0 && IsOwner)
                SteamMatchmaking.SetLobbyJoinable(new CSteamID(Current), joinable);
        }

        /// <summary>열린 방 목록. code를 주면 그 코드의 방만.</summary>
        public static void List(string code, Action<List<Room>> done)
        {
            if (!SteamNet.Ready)
            {
                done(new List<Room>());
                return;
            }
            Hook();
            SteamMatchmaking.AddRequestLobbyListStringFilter(KeyVersion, NetVersion.Protocol.ToString(), ELobbyComparison.k_ELobbyComparisonEqual);
            if (!string.IsNullOrEmpty(code))
                SteamMatchmaking.AddRequestLobbyListStringFilter(KeyCode, code, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListFilterSlotsAvailable(1);
            SteamMatchmaking.AddRequestLobbyListDistanceFilter(ELobbyDistanceFilter.k_ELobbyDistanceFilterWorldwide);
            SteamMatchmaking.AddRequestLobbyListResultCountFilter(20);
            var call = SteamMatchmaking.RequestLobbyList();
            listed.Set(call, (result, ioFailure) =>
            {
                var rooms = new List<Room>();
                if (!ioFailure)
                {
                    for (int i = 0; i < result.m_nLobbiesMatching; i++)
                    {
                        var lobby = SteamMatchmaking.GetLobbyByIndex(i);
                        if (lobby.m_SteamID == Current)
                            continue;
                        rooms.Add(new Room
                        {
                            Id = lobby.m_SteamID,
                            Code = SteamMatchmaking.GetLobbyData(lobby, KeyCode),
                            Host = SteamMatchmaking.GetLobbyData(lobby, KeyHost),
                            Quest = SteamMatchmaking.GetLobbyData(lobby, KeyQuest),
                            Members = SteamMatchmaking.GetNumLobbyMembers(lobby),
                        });
                    }
                }
                done(rooms);
            });
        }

        /// <summary>로비에 들어간다. done(호스트 SteamID, 호스트 이름, 실패 이유).</summary>
        public static void Join(ulong lobbyId, Action<ulong, string, string> done)
        {
            if (!SteamNet.Ready)
            {
                done(0, null, "steam");
                return;
            }
            Hook();
            Leave();
            var call = SteamMatchmaking.JoinLobby(new CSteamID(lobbyId));
            entered.Set(call, (result, ioFailure) =>
            {
                if (ioFailure || result.m_EChatRoomEnterResponse != (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
                {
                    done(0, null, ioFailure ? "io" : ((EChatRoomEnterResponse)result.m_EChatRoomEnterResponse).ToString());
                    return;
                }
                var lobby = new CSteamID(result.m_ulSteamIDLobby);
                // 판이 다른 방 (초대로 들어온 경우 목록 필터를 거치지 않는다)
                if (SteamMatchmaking.GetLobbyData(lobby, KeyVersion) != NetVersion.Protocol.ToString())
                {
                    SteamMatchmaking.LeaveLobby(lobby);
                    done(0, null, "version");
                    return;
                }
                Current = result.m_ulSteamIDLobby;
                CurrentCode = SteamMatchmaking.GetLobbyData(lobby, KeyCode);
                ulong owner = SteamMatchmaking.GetLobbyOwner(lobby).m_SteamID;
                string host = SteamMatchmaking.GetLobbyData(lobby, KeyHost);
                done(owner, string.IsNullOrEmpty(host) ? SteamNet.NameOf(owner) : host, null);
            });
        }

        public static bool IsMember(ulong steamId)
        {
            if (Current == 0 || !SteamNet.Ready)
                return false;
            var lobby = new CSteamID(Current);
            int count = SteamMatchmaking.GetNumLobbyMembers(lobby);
            for (int i = 0; i < count; i++)
                if (SteamMatchmaking.GetLobbyMemberByIndex(lobby, i).m_SteamID == steamId)
                    return true;
            return false;
        }

        /// <summary>스팀 오버레이의 친구 초대 창.</summary>
        public static bool Invite()
        {
            if (Current == 0 || !SteamNet.Ready)
                return false;
            SteamFriends.ActivateGameOverlayInviteDialog(new CSteamID(Current));
            return true;
        }

        public static void Leave()
        {
            if (Current != 0 && SteamNet.Ready)
                SteamMatchmaking.LeaveLobby(new CSteamID(Current));
            Current = 0;
            CurrentCode = null;
        }
    }
}
#endif
