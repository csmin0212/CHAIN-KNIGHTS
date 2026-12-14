#if UNITY_WEBGL
using System;
using System.Collections.Generic;
using ChainKnights.Core.Net;

namespace ChainKnights.Client.Net
{
    /// <summary>
    /// 웹 빌드용 빈 스팀. 브라우저에는 스팀이 없어 Ready는 늘 false이고, 게임은 광장 서버 중계(웹소켓)로만 협동한다.
    /// 모양은 SteamNet.cs와 같다 (데스크톱 빌드는 진짜를 쓴다).
    /// </summary>
    public static class SteamNet
    {
        public const uint ReleaseAppId = 0;

        public static bool Ready => false;
        public static ulong MyId => 0;
        public static string PersonaName => null;
        public static string InitError => "web";

#pragma warning disable 0067 // 웹에선 일어나지 않는 이벤트
        public static event Action<ulong> LobbyJoinRequested;
        public static event Action<ulong> SessionFailed;
#pragma warning restore 0067
        public static Func<ulong, bool> AcceptFrom;

        public static void Init() { }
        public static ulong LaunchLobby() => 0;
        public static void Tick() { }
        public static void Shutdown() { }
        public static string NameOf(ulong steamId) => steamId.ToString();
        public static bool Send(ulong to, string payload) => false;
        public static void Pump(Action<ulong, string> onMessage) { }
        public static void CloseSession(ulong with) { }
    }

    public static class SteamLobby
    {
        public const int MaxMembers = 4;

        public struct Room
        {
            public ulong Id;
            public string Code;
            public string Host;
            public string Quest;
            public int Members;
        }

        public static ulong Current => 0;
        public static string CurrentCode => null;
        public static bool IsOwner => false;
        public static ulong Owner => 0;

#pragma warning disable 0067
        public static event Action<ulong> MemberLeft;
#pragma warning restore 0067

        private static readonly Random random = new Random();

        public static string NewCode()
        {
            var chars = new char[RoomCode.Length];
            for (int i = 0; i < chars.Length; i++)
                chars[i] = RoomCode.Alphabet[random.Next(RoomCode.Alphabet.Length)];
            return new string(chars);
        }

        public static void Create(string code, string hostName, string questId, Action<ulong, string> done) => done?.Invoke(0, "web");
        public static void SetQuest(string questId) { }
        public static void SetJoinable(bool joinable) { }
        public static void List(string code, Action<List<Room>> done) => done?.Invoke(new List<Room>());
        public static void Join(ulong lobbyId, Action<ulong, string, string> done) => done?.Invoke(0, null, "web");
        public static bool IsMember(ulong steamId) => false;
        public static bool Invite() => false;
        public static void Leave() { }
    }
}
#endif
