#if !UNITY_WEBGL
// 웹 빌드에는 스팀이 없다: 같은 모양의 빈 껍데기는 SteamStubs.WebGL.cs
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Steamworks;
using UnityEngine;

namespace ChainKnights.Client.Net
{
    /// <summary>
    /// 스팀 연결 하나 (Docs/설계_스팀_온라인.md). 켜기 · 매 프레임 콜백 · 끄기와, 협력 메시지를 SteamID로 주고받는 일.
    /// 스팀이 꺼져 있거나 -nosteam이면 Ready가 false이고, 게임은 광장 중계 · 직접 TCP로 돈다.
    /// </summary>
    public static class SteamNet
    {
        /// <summary>정식 AppID를 받으면 여기에. 0이면 스팀 밖에서 켜도 다시 켜지 않는다 (개발 · LAN 시연).</summary>
        public const uint ReleaseAppId = 0;
        /// <summary>협력 메시지 채널.</summary>
        private const int Channel = 0;

        public static bool Ready { get; private set; }
        public static ulong MyId { get; private set; }
        public static string PersonaName { get; private set; }
        /// <summary>켜지 못한 까닭 (로그용).</summary>
        public static string InitError { get; private set; }

        /// <summary>스팀 초대(게임 안에서 수락)로 들어가려는 로비.</summary>
        public static event Action<ulong> LobbyJoinRequested;
        /// <summary>상대와의 P2P 세션이 깨졌다 (SteamID).</summary>
        public static event Action<ulong> SessionFailed;
        /// <summary>세션 요청을 받아도 되는 사람인지 (호스트: 내 로비 사람, 참가자: 호스트). 없으면 거절.</summary>
        public static Func<ulong, bool> AcceptFrom;

        private static Callback<SteamNetworkingMessagesSessionRequest_t> sessionRequest;
        private static Callback<SteamNetworkingMessagesSessionFailed_t> sessionFailed;
        private static Callback<GameLobbyJoinRequested_t> joinRequested;
        private static readonly IntPtr[] incoming = new IntPtr[32];
        private static bool tried;

        /// <summary>게임을 켤 때 한 번. 실패해도 예외 없이 Ready=false.</summary>
        public static void Init()
        {
            if (tried)
                return;
            tried = true;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-nosteam") >= 0)
            {
                InitError = "-nosteam";
                return;
            }
            try
            {
                if (!Packsize.Test() || !DllCheck.Test())
                {
                    InitError = "steam_api dll mismatch";
                    return;
                }
                if (ReleaseAppId != 0 && !Application.isEditor && SteamAPI.RestartAppIfNecessary(new AppId_t(ReleaseAppId)))
                {
                    Application.Quit();
                    return;
                }
                var result = SteamAPI.InitEx(out string message);
                if (result != ESteamAPIInitResult.k_ESteamAPIInitResult_OK)
                {
                    InitError = $"{result} {message}";
                    return;
                }
            }
            catch (Exception e)
            {
                // dll이 없거나 (스팀 없는 PC) 플랫폼이 다르다
                InitError = e.GetType().Name + ": " + e.Message;
                return;
            }

            Ready = true;
            MyId = SteamUser.GetSteamID().m_SteamID;
            PersonaName = SteamFriends.GetPersonaName();
            sessionRequest = Callback<SteamNetworkingMessagesSessionRequest_t>.Create(OnSessionRequest);
            sessionFailed = Callback<SteamNetworkingMessagesSessionFailed_t>.Create(OnSessionFailed);
            joinRequested = Callback<GameLobbyJoinRequested_t>.Create(r => LobbyJoinRequested?.Invoke(r.m_steamIDLobby.m_SteamID));
            // 중계망 접속을 미리 (처음 보내는 메시지가 몇 초 늦지 않게)
            SteamNetworkingUtils.InitRelayNetworkAccess();
            Debug.Log($"[steam] ready as {PersonaName} ({MyId})");
        }

        /// <summary>게임을 꺼진 채로 초대받아 켜졌을 때 (+connect_lobby id).</summary>
        public static ulong LaunchLobby()
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "+connect_lobby");
            return at >= 0 && at + 1 < args.Length && ulong.TryParse(args[at + 1], out ulong id) ? id : 0;
        }

        public static void Tick()
        {
            if (Ready)
                SteamAPI.RunCallbacks();
        }

        public static void Shutdown()
        {
            if (!Ready)
                return;
            Ready = false;
            SteamAPI.Shutdown();
        }

        public static string NameOf(ulong steamId) => Ready ? SteamFriends.GetFriendPersonaName(new CSteamID(steamId)) : steamId.ToString();

        // ───────────── 협력 메시지 ─────────────

        public static bool Send(ulong to, string payload)
        {
            if (!Ready)
                return false;
            var bytes = Encoding.UTF8.GetBytes(payload);
            var identity = Identity(to);
            var handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            try
            {
                var result = SteamNetworkingMessages.SendMessageToUser(ref identity, handle.AddrOfPinnedObject(), (uint)bytes.Length,
                    Constants.k_nSteamNetworkingSend_ReliableNoNagle, Channel);
                return result == EResult.k_EResultOK;
            }
            finally
            {
                handle.Free();
            }
        }

        /// <summary>들어온 협력 메시지를 모두 꺼내 (보낸 사람, 본문)으로 넘긴다.</summary>
        public static void Pump(Action<ulong, string> onMessage)
        {
            if (!Ready)
                return;
            int guard = 0;
            while (guard++ < 16)
            {
                int count = SteamNetworkingMessages.ReceiveMessagesOnChannel(Channel, incoming, incoming.Length);
                if (count <= 0)
                    return;
                for (int i = 0; i < count; i++)
                {
                    try
                    {
                        var message = Marshal.PtrToStructure<SteamNetworkingMessage_t>(incoming[i]);
                        var body = new byte[message.m_cbSize];
                        Marshal.Copy(message.m_pData, body, 0, message.m_cbSize);
                        ulong from = message.m_identityPeer.GetSteamID().m_SteamID;
                        onMessage?.Invoke(from, Encoding.UTF8.GetString(body));
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning("[steam] bad message: " + e.Message);
                    }
                    finally
                    {
                        SteamNetworkingMessage_t.Release(incoming[i]);
                    }
                }
            }
        }

        public static void CloseSession(ulong with)
        {
            if (!Ready)
                return;
            var identity = Identity(with);
            SteamNetworkingMessages.CloseSessionWithUser(ref identity);
        }

        private static SteamNetworkingIdentity Identity(ulong steamId)
        {
            var identity = new SteamNetworkingIdentity();
            identity.SetSteamID64(steamId);
            return identity;
        }

        private static void OnSessionRequest(SteamNetworkingMessagesSessionRequest_t request)
        {
            var identity = request.m_identityRemote;
            ulong from = identity.GetSteamID().m_SteamID;
            if (AcceptFrom != null && AcceptFrom(from))
                SteamNetworkingMessages.AcceptSessionWithUser(ref identity);
            else
                Debug.Log($"[steam] ignored session from {from}");
        }

        private static void OnSessionFailed(SteamNetworkingMessagesSessionFailed_t failed)
        {
            ulong who = failed.m_info.m_identityRemote.GetSteamID().m_SteamID;
            Debug.Log($"[steam] session failed with {who}: {failed.m_info.m_eEndReason}");
            SessionFailed?.Invoke(who);
        }
    }
}
#endif
