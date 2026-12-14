using System;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Client.Menu;
using ChainKnights.Client.Net;
using ChainKnights.Client.UI;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Net;
using ChainKnights.Core.Net.Packets;
using ChainKnights.Core.Text;
using UnityEngine;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 광장 동기화: 전용 서버(Server/)에 붙어 다른 사람의 입장·이동·채팅·상태를 받고 내 것을 보낸다.
    /// 서버가 없거나 끊기면 광장은 혼자 모드로 계속 돈다. 연결은 화면을 오가도 유지된다.
    /// </summary>
    public sealed partial class BattleScreen
    {
        private sealed class PlazaPeer
        {
            public int Id;
            public string Name;
            public Job Job;
            public Vector2 Pos;
            public int Facing;
            public bool Moving, Running;
            public int State; // 0 광장 1 파티 2 전투
            public int Level = 1;
            public int Map; // TownData.Maps 순서. 같은 맵의 사람만 세운다.
            public LobbyActor Actor;
        }

        private PlazaLink plaza;
        // 서버 시계 (시간대를 모두 같게): 붙을 때 받은 유닉스 초와 그때의 내 시계
        private bool plazaClockKnown;
        private double plazaClockAtConnect, plazaClockLocalAt;
        // 서버에 마지막으로 알린 상태 · 대표 · 이름 (바뀌면 다시 알린다)
        private int plazaSentState = -1;
        private Job plazaSentJob = Job.None;
        private string plazaSentName;
        private float plazaTimeCheckAt;
        private bool plazaHelloSent;
        private int plazaMyId = -1;
        private float plazaMoveSentAt;
        private bool plazaWasMoving, plazaWasRunning;
        private float plazaRetryAt;
        private float plazaPingAt;
        // 서버와 빌드가 달라 거절됐다 (다시 시도하지 않는다). 서버 쪽 번호
        private int plazaVersionMismatch;
        private bool plazaLostTold; // 끊김 알림을 이미 띄웠는지 (재시도마다 또 띄우지 않게)
        private bool plazaWasOnline; // 이번 실행에서 서버에 붙은 적이 있는지. 없으면 끊김을 알리지 않는다 (서버 없이 혼자 노는 게 기본)
        private string plazaLastError;
        private readonly Dictionary<int, PlazaPeer> plazaPeers = new Dictionary<int, PlazaPeer>();

        private bool PlazaOnline => plaza != null && plaza.Connected && plazaMyId >= 0;

        /// <summary>LAN에서 서버를 찾는 중이면 그 작업. 끝나면 PumpPlaza가 결과로 붙는다.</summary>
        private System.Threading.Tasks.Task<string> plazaDiscovery;

        /// <summary>주소가 어디서 왔는지: -server 인자나 server.txt면 explicit (그대로 붙는다), 아니면 LAN에서 먼저 찾아본다.</summary>
        private static string PlazaAddress(out bool explicitAddress)
        {
            explicitAddress = true;
#if UNITY_WEBGL && !UNITY_EDITOR
            // 웹 빌드: 주소창 ?server= > 빌드에 박힌 Net/plaza_web (wss://...) > 설정. LAN 찾기(UDP)는 브라우저에서 못 한다
            string fromUrl = Web.WebBridge.Query("server").Trim();
            if (fromUrl.Length > 0)
                return fromUrl;
            var webBaked = Resources.Load<TextAsset>("Net/plaza_web");
            if (webBaked != null)
            {
                foreach (var raw in webBaked.text.Split('\n'))
                {
                    string line = raw.Trim();
                    if (line.Length > 0 && !line.StartsWith("#"))
                        return line;
                }
            }
            return GameSettings.ServerAddress;
#else
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-server");
            if (at >= 0 && at + 1 < args.Length)
                return args[at + 1];
            // 실행 파일 옆 server.txt 한 줄(주소:포트)이 있으면 그것 — 노트북에 zip만 풀고 더블클릭해도 서버에 붙게
            try
            {
                string beside = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.dataPath) ?? "", "server.txt");
                if (System.IO.File.Exists(beside))
                {
                    string line = System.IO.File.ReadAllText(beside).Trim();
                    if (line.Length > 0 && !line.StartsWith("#"))
                        return line;
                }
            }
            catch (Exception) { }
            // 빌드에 박힌 바깥 광장 서버 (스팀판). 주석(#)만 있으면 없는 것
            var baked = Resources.Load<TextAsset>("Net/plaza");
            if (baked != null)
            {
                foreach (var raw in baked.text.Split('\n'))
                {
                    string line = raw.Trim();
                    if (line.Length > 0 && !line.StartsWith("#"))
                        return line;
                }
            }
            explicitAddress = false;
            return GameSettings.ServerAddress;
#endif
        }

        /// <summary>광장에 들어올 때: 아직 연결이 없으면 설정의 주소로 붙는다 (뒤에서, 화면은 멈추지 않는다).</summary>
        private void ConnectPlaza()
        {
            if (plaza != null && (plaza.State == PlazaLink.LinkState.Connecting || plaza.Connected))
                return;
            if (plazaDiscovery != null && !plazaDiscovery.IsCompleted)
                return;
            string address = PlazaAddress(out bool explicitAddress);
            if (string.IsNullOrWhiteSpace(address) || address == "-")
                return;
            if (!explicitAddress)
            {
                // 주소를 정해 주지 않았다: 같은 LAN에서 서버 PC를 찾아본다 (2.5초). 못 찾으면 설정의 주소로.
                plazaDiscovery = PlazaDiscovery.FindAsync();
                RefreshLobbyStatus();
                return;
            }
            StartPlazaLink(address);
        }

        private void StartPlazaLink(string address)
        {
            plaza = PlazaLink.Connect(address);
            plazaHelloSent = false;
            plazaMyId = -1;
            plazaPeers.Clear();
            RefreshLobbyStatus();
        }

        private void LeavePlaza()
        {
            if (plaza != null)
            {
                if (plaza.Connected)
                    plaza.Send(new C2S_Disconnect().Serialize());
                plaza.Close();
            }
            plaza = null;
            plazaMyId = -1;
            plazaPeers.Clear();
        }

        /// <summary>매 프레임: 연결 완료 처리, 들어온 패킷 적용, 끊김 감지.</summary>
        private void PumpPlaza()
        {
            if (plazaDiscovery != null && plazaDiscovery.IsCompleted)
            {
                string found = plazaDiscovery.Status == System.Threading.Tasks.TaskStatus.RanToCompletion ? plazaDiscovery.Result : null;
                plazaDiscovery = null;
                if (found != null)
                    Debug.Log("[plaza] found on LAN: " + found);
                StartPlazaLink(found ?? GameSettings.ServerAddress);
            }
            if (plaza == null)
            {
                // 끊긴 뒤 광장에 있으면 10초마다 다시 시도
                if (lobbyActive && Time.unscaledTime > plazaRetryAt && plazaRetryAt > 0)
                {
                    plazaRetryAt = 0;
                    ConnectPlaza();
                }
                return;
            }
            if (plaza.State == PlazaLink.LinkState.Failed)
            {
                string reason = plaza.Error;
                plazaLastError = reason;
                bool wasOnline = plazaMyId >= 0;
                plaza = null;
                plazaMyId = -1;
                foreach (var peer in plazaPeers.Values.ToList())
                    RemovePlazaPeer(peer.Id);
                plazaPeers.Clear();
                plazaRetryAt = Time.unscaledTime + 10;
                coop?.RelayAllDropped();
                if (lobbyActive)
                {
                    // 붙었다가 끊긴 때만, 한 번만 알린다. 처음부터 서버가 없으면 조용히 오프라인. 10초마다 조용히 다시 붙고, 붙으면 그때 알린다
                    if (!plazaLostTold && plazaWasOnline && !festival)
                        AddLobbyChat(L.F("lobby.sysLost", ChatSafe(reason)));
                    plazaLostTold = true;
                    RefreshLobbyPlayers();
                }
                if (wasOnline && !festival)
                    Toast(L.T("lobby.lost"));
                return;
            }
            if (!plaza.Connected)
                return;
            if (!plazaHelloSent)
            {
                plazaHelloSent = true;
                plazaSentJob = myJob;
                plazaSentName = MyPlazaName();
                plaza.Send(new C2S_Connect { username = plazaSentName, job = (sbyte)myJob, level = (short)profile.AdventurerLevel, map = (sbyte)TownMapIndex, version = (short)NetVersion.Protocol }.Serialize());
                plazaPingAt = Time.unscaledTime + 10;
            }
            // 살아 있다는 신호: 서버는 45초 동안 아무것도 안 오면 끊는다 (가만히 서 있어도 끊기지 않게 10초마다)
            if (Time.unscaledTime > plazaPingAt)
            {
                plazaPingAt = Time.unscaledTime + 10;
                plaza.Send(new C2S_Ping().Serialize());
            }
            int guard = 0;
            while (plaza != null && guard++ < 128 && plaza.TryReceive(out uint id, out byte[] payload))
                HandlePlazaPacket(id, payload);
        }

        /// <summary>
        /// 서버와 빌드가 다르다: 연결을 끊고 다시 붙지 않는다. 광장 대화창과 알림에 서버 · 이 PC 번호를 남긴다.
        /// (축제 당일 옛 빌드 노트북이 섞였을 때 조용히 안 보이는 대신 바로 알 수 있게)
        /// </summary>
        private void PlazaVersionMismatch(int server)
        {
            plazaVersionMismatch = server <= 0 ? -1 : server;
            Debug.LogWarning($"[plaza] version mismatch: server {server} client {NetVersion.Protocol}");
            try { plaza?.Close(); } catch (System.Exception) { }
            plaza = null;
            plazaMyId = -1;
            foreach (var peer in plazaPeers.Values.ToList())
                RemovePlazaPeer(peer.Id);
            plazaPeers.Clear();
            plazaRetryAt = 0;
            string text = L.F("plaza.versionMismatch", server <= 0 ? "?" : server.ToString(), NetVersion.Protocol);
            if (lobbyActive)
            {
                AddLobbyChat(text);
                RefreshLobbyPlayers();
            }
            Toast(text);
        }

        private void HandlePlazaPacket(uint id, byte[] payload)
        {
            switch ((PacketId)id)
            {
                case PacketId.Connect:
                {
                    var p = S2C_Connect.Deserialize(payload);
                    if (!p.is_other_user && p.version != NetVersion.Protocol)
                    {
                        PlazaVersionMismatch(p.version);
                        break;
                    }
                    if (!p.is_other_user)
                    {
                        plazaMyId = p.userid;
                        if (p.clock > 0)
                        {
                            plazaClockKnown = true;
                            plazaClockAtConnect = p.clock;
                            plazaClockLocalAt = Time.realtimeSinceStartupAsDouble;
                        }
                        plazaLastError = null;
                        plazaWasOnline = true;
                        RefreshLobbyStatus();
                        if (lobbyActive)
                        {
                            AddLobbyChat(L.F("lobby.sysOnline", ChatSafe(plaza.Address)));
                            plazaLostTold = false;
                            // 내 자리를 서버에 알린다 (돌아온 위치·맵)
                            SendPlazaPosition();
                        }
                        // 지금 상태를 알린다: 파티 모집 화면에서 방을 연 채로 붙었으면 「방 있음」 (안 그러면 남의 「열린 방」에 안 뜬다)
                        SendPlazaStatus(coop != null && coop.IsHost ? 1 : session != null ? 2 : 0);
                        if (plazaOpen && coop == null)
                            RefreshPlaza();
                        break;
                    }
                    if (!plazaPeers.TryGetValue(p.userid, out var peer))
                    {
                        peer = new PlazaPeer { Id = p.userid };
                        plazaPeers[p.userid] = peer;
                        if (lobbyActive)
                            AddLobbyChat(L.F("lobby.sysJoin", ChatSafe(p.username)));
                    }
                    peer.Name = p.username;
                    peer.Job = (Job)p.job;
                    peer.Level = p.level;
                    peer.Pos = new Vector2(p.x, p.y);
                    peer.Facing = p.facing;
                    peer.State = p.state;
                    peer.Map = p.map;
                    if (lobbyActive)
                    {
                        SyncPeerActor(peer);
                        RefreshLobbyPlayers();
                    }
                    break;
                }
                case PacketId.CoopRelay:
                {
                    var p = S2C_CoopRelay.Deserialize(payload);
                    coop?.RouteRelay(p.from, p.payload, SendRelay);
                    break;
                }
                case PacketId.Disconnect:
                {
                    var p = S2C_Disconnect.Deserialize(payload);
                    coop?.RelayPeerLeft(p.userid);
                    bool hadRoom = plazaPeers.TryGetValue(p.userid, out var peer) && peer.State == 1;
                    if (peer != null && lobbyActive)
                        AddLobbyChat(L.F("lobby.sysLeave", ChatSafe(peer.Name)));
                    RemovePlazaPeer(p.userid);
                    if (lobbyActive)
                        RefreshLobbyPlayers();
                    if (hadRoom && plazaOpen && coop == null)
                        RefreshPlaza();
                    break;
                }
                case PacketId.SetPosition:
                {
                    var p = S2C_SetPosition.Deserialize(payload);
                    if (plazaPeers.TryGetValue(p.userid, out var peer))
                    {
                        peer.Pos = new Vector2(p.x, p.y);
                        peer.Facing = p.facing;
                        peer.Moving = false;
                        bool mapChanged = peer.Map != p.map;
                        peer.Map = p.map;
                        if (peer.Actor != null)
                        {
                            peer.Actor.Pos = peer.Pos;
                            peer.Actor.Target = peer.Pos;
                            peer.Actor.Facing = p.facing;
                        }
                        if (mapChanged && lobbyActive)
                        {
                            SyncPeerActor(peer);
                            RefreshLobbyPlayers();
                        }
                    }
                    break;
                }
                case PacketId.Move:
                {
                    var p = S2C_Move.Deserialize(payload);
                    if (plazaPeers.TryGetValue(p.userid, out var peer))
                    {
                        peer.Pos = new Vector2(p.x, p.y);
                        peer.Facing = p.facing;
                        peer.Moving = p.moving;
                        peer.Running = Mathf.Abs(p.vx) > WalkSpeed + 1;
                        if (peer.Map != p.map)
                        {
                            peer.Map = p.map;
                            if (lobbyActive)
                            {
                                SyncPeerActor(peer);
                                RefreshLobbyPlayers();
                            }
                        }
                        if (peer.Actor != null)
                        {
                            peer.Actor.Target = peer.Pos;
                            peer.Actor.Facing = p.facing;
                            peer.Actor.Moving = p.moving;
                            peer.Actor.Running = peer.Running;
                        }
                    }
                    break;
                }
                case PacketId.Chat:
                {
                    var p = S2C_Chat.Deserialize(payload);
                    bool mine = p.userid == plazaMyId;
                    if (lobbyActive)
                    {
                        AddLobbyChat($"<color=#F4D67B><b>{ChatSafe(p.username)}</b></color>: {ChatSafe(p.message)}");
                        var actor = mine ? lobbyMe : (plazaPeers.TryGetValue(p.userid, out var peer) ? peer.Actor : null);
                        if (actor != null)
                            LobbySay(actor, p.message);
                        if (!mine)
                            Sound.Play("sfx_memo", "sfx_button", 0.4f);
                    }
                    break;
                }
                case PacketId.Status:
                {
                    var p = S2C_Status.Deserialize(payload);
                    if (plazaPeers.TryGetValue(p.userid, out var peer))
                    {
                        bool roomChanged = (peer.State == 1) != (p.state == 1);
                        peer.State = p.state;
                        // 대표나 이름이 바뀌었으면 그 사람의 도트와 이름표를 다시 세운다
                        var job = p.job >= 1 ? (Job)p.job : peer.Job;
                        string name = string.IsNullOrEmpty(p.username) ? peer.Name : p.username;
                        if (job != peer.Job || name != peer.Name)
                        {
                            peer.Job = job;
                            peer.Name = name;
                            if (peer.Actor != null)
                            {
                                peer.Pos = peer.Actor.Pos;
                                DestroyLobbyActor(peer.Actor);
                                peer.Actor = null;
                            }
                            if (lobbyActive)
                                SyncPeerActor(peer);
                        }
                        if (lobbyActive)
                            RefreshLobbyPlayers();
                        // 파티 모집 화면을 보고 있으면 「열린 방」을 바로 다시 그린다 (상대가 나중에 방을 열어도 뜨게)
                        if (roomChanged && plazaOpen && coop == null)
                            RefreshPlaza();
                    }
                    break;
                }
                case PacketId.Ping:
                {
                    // 서버 시계로 시간대를 다시 맞춘다 (오래 켜 둔 PC의 시계가 밀려도 모두 같은 낮 · 저녁 · 밤)
                    var p = S2C_Ping.Deserialize(payload);
                    plazaClockAtConnect = p.clock;
                    plazaClockLocalAt = Time.realtimeSinceStartupAsDouble;
                    break;
                }
                case PacketId.Error:
                {
                    var p = S2C_Error.Deserialize(payload);
                    if (p.code == 3)
                    {
                        // 채팅을 너무 빨리 쳤다: 서버가 그 줄을 버렸다
                        AddLobbyChat($"<color=#9A9AA6>{L.T("lobby.chatSlow")}</color>");
                        break;
                    }
                    if (p.code == 2 && p.message.StartsWith("version:"))
                    {
                        int.TryParse(p.message.Substring(8), out int server);
                        PlazaVersionMismatch(server);
                        break;
                    }
                    Toast($"{L.T("lobby.serverError")} · {p.message}");
                    break;
                }
            }
        }

        /// <summary>같은 맵이면 세우고, 다른 맵으로 갔으면 치운다.</summary>
        private void SyncPeerActor(PlazaPeer peer)
        {
            if (peer.Map == TownMapIndex)
                EnsurePeerActor(peer);
            else if (peer.Actor != null)
            {
                DestroyLobbyActor(peer.Actor);
                peer.Actor = null;
            }
        }

        /// <summary>내 자리와 맵을 서버에 알린다 (들어올 때, 맵을 옮길 때).</summary>
        private void SendPlazaPosition()
        {
            if (PlazaOnline)
                plaza.Send(new C2S_SetPosition { x = lobbyPos.x, y = lobbyPos.y, facing = (sbyte)lobbyFacing, map = (sbyte)TownMapIndex }.Serialize());
        }

        private void EnsurePeerActor(PlazaPeer peer)
        {
            if (peer.Actor != null || lobbyWorld == null || peer.Map != TownMapIndex)
                return;
            peer.Actor = AddLobbyActor(peer.Name, L.F("lobby.tag", CardText.JobName(peer.Job), peer.Level), peer.Job, peer.Pos);
            peer.Actor.PeerId = peer.Id;
            peer.Actor.Target = peer.Pos;
            peer.Actor.Facing = peer.Facing;
        }

        private void RemovePlazaPeer(int id)
        {
            if (!plazaPeers.TryGetValue(id, out var peer))
                return;
            if (peer.Actor != null)
            {
                DestroyLobbyActor(peer.Actor);
                peer.Actor = null;
            }
            plazaPeers.Remove(id);
        }

        /// <summary>광장을 다시 그릴 때: 알고 있는 사람들을 다시 세운다.</summary>
        private void RebuildPlazaActors()
        {
            foreach (var peer in plazaPeers.Values)
            {
                peer.Actor = null;
                EnsurePeerActor(peer);
            }
        }

        private int PlazaStateOf(LobbyActor actor)
        {
            if (actor.PeerId >= 0 && plazaPeers.TryGetValue(actor.PeerId, out var peer))
                return peer.State;
            return 0;
        }

        /// <summary>내 상태 (0 광장, 1 파티, 2 전투)를 서버에 알린다.</summary>
        /// <summary>협력 메시지를 광장 서버를 거쳐 상대(광장 userid)에게.</summary>
        private void SendRelay(int targetUserId, string payload)
        {
            if (PlazaOnline)
                plaza.Send(new C2S_CoopRelay { target = targetUserId, payload = payload }.Serialize());
        }

        /// <summary>광장에 방을 연 사람들 (상태 1). 게시판 참가 탭에 나온다.</summary>
        private List<(int id, string name)> OpenRooms()
        {
            return plazaPeers.Values.Where(p => p.State == 1 && p.Id != plazaMyId).OrderBy(p => p.Name).Select(p => (p.Id, p.Name)).ToList();
        }

        private void SendPlazaStatus(int state)
        {
            if (!PlazaOnline)
                return;
            plazaSentState = state;
            plazaSentJob = myJob;
            plazaSentName = MyPlazaName();
            plaza.Send(new C2S_Status { state = (sbyte)state, job = (sbyte)myJob, username = plazaSentName }.Serialize());
        }

        /// <summary>
        /// 매 프레임 (가볍게): 대표나 이름이 바뀌었으면 서버에 다시 알린다 (여관에서 대표 바꾸기, 파티 자리 직업, 등록 이름 등 어디서 바뀌든).
        /// 그리고 서버 시계로 정한 시간대가 바뀌었으면 지금 맵을 다시 그린다 (대화 · 이동 중이 아닐 때).
        /// </summary>
        private void SyncPlazaIdentity()
        {
            if (!PlazaOnline)
                return;
            if (myJob != plazaSentJob || MyPlazaName() != plazaSentName)
                SendPlazaStatus(plazaSentState < 0 ? 0 : plazaSentState);
            if (lobbyActive && Time.unscaledTime > plazaTimeCheckAt)
            {
                plazaTimeCheckAt = Time.unscaledTime + 2f;
                if (townMap?.Scene != null && CurrentTimeOfDay() != townTime && dialogue == null && !lobbyTraveling && !proseOpen && lobbyMenu == null && townList == null)
                {
                    BuildTownWorld(townMapId, lobbyPos, lobbyFacing);
                    if (lobbyTitle != null)
                        lobbyTitle.text = TownTitle();
                }
            }
        }

        /// <summary>걷는 동안 초당 10번, 멈출 때 한 번.</summary>
        private void SendPlazaMove()
        {
            if (!PlazaOnline || lobbyMe == null)
                return;
            bool moving = lobbyMe.Moving;
            if (!moving && !plazaWasMoving)
                return;
            if (moving && Time.unscaledTime - plazaMoveSentAt < 0.1f && lobbyMe.Running == plazaWasRunning)
                return;
            plazaWasRunning = lobbyMe.Running;
            plazaMoveSentAt = Time.unscaledTime;
            plazaWasMoving = moving;
            plaza.Send(new C2S_Move
            {
                x = lobbyMe.Pos.x, y = lobbyMe.Pos.y,
                vx = moving ? (lobbyMe.Running ? RunSpeed : WalkSpeed) : 0, vy = 0,
                facing = (sbyte)lobbyMe.Facing, moving = moving, map = (sbyte)TownMapIndex,
            }.Serialize());
        }

        /// <summary>다른 사람의 아바타는 받은 자리로 걸어간다 (보간).</summary>
        private void InterpolatePeers(float dt)
        {
            foreach (var actor in lobbyActors)
            {
                if (actor.PeerId < 0)
                    continue;
                var delta = actor.Target - actor.Pos;
                float distance = delta.magnitude;
                if (distance > 1f)
                {
                    float step = Mathf.Min(distance, (actor.Running ? RunSpeed : WalkSpeed) * 1.15f * dt);
                    if (distance > 400) step = distance; // 너무 멀면 순간이동
                    actor.Pos += delta / distance * step;
                    actor.Moving = true;
                    actor.Anim += dt * (actor.Running ? 12 : 8);
                }
                else
                {
                    actor.Pos = actor.Target;
                    if (!actor.Moving)
                        continue;
                    bool stillMoving = plazaPeers.TryGetValue(actor.PeerId, out var peer) && peer.Moving;
                    actor.Moving = stillMoving;
                    if (stillMoving)
                        actor.Anim += dt * 8;
                }
            }
        }
    }
}
