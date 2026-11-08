using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace ChainKnights.Client.Net
{
    /// <summary>
    /// 같은 LAN의 광장 서버 찾기. UDP 8089로 "CHAINKNIGHTS?"를 뿌리면 서버 PC의 Tools/Festival/beacon.py가
    /// "CHAINKNIGHTS plaza 주소:포트"로 답한다. -server 인자도 server.txt도 없을 때만 쓴다.
    /// 답이 내 질문에 대한 응답이라 노트북 쪽 방화벽을 열 필요가 없다.
    /// </summary>
    public static class PlazaDiscovery
    {
        public const int Port = 8089;
        private const string Query = "CHAINKNIGHTS?";
        private const string ReplyHead = "CHAINKNIGHTS plaza ";

        public static Task<string> FindAsync(int timeoutMs = 2500)
        {
            return Task.Run(() =>
            {
                try
                {
                    using (var udp = new UdpClient(AddressFamily.InterNetwork))
                    {
                        udp.EnableBroadcast = true;
                        udp.Client.ReceiveTimeout = timeoutMs;
                        udp.Client.Bind(new IPEndPoint(IPAddress.Any, 0));
                        var query = Encoding.ASCII.GetBytes(Query);
                        foreach (var target in BroadcastTargets())
                        {
                            try { udp.Send(query, query.Length, new IPEndPoint(target, Port)); }
                            catch (SocketException) { }
                        }
                        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
                        while (DateTime.UtcNow < deadline)
                        {
                            var from = new IPEndPoint(IPAddress.Any, 0);
                            byte[] data;
                            try { data = udp.Receive(ref from); }
                            catch (SocketException) { break; }
                            string text = Encoding.ASCII.GetString(data).Trim();
                            if (!text.StartsWith(ReplyHead, StringComparison.Ordinal))
                                continue;
                            string address = text.Substring(ReplyHead.Length).Trim();
                            // 서버가 주소를 비워 보냈으면 답한 쪽의 IP를 쓴다
                            if (address.StartsWith(":") || address.StartsWith("0.0.0.0"))
                                address = from.Address + address.Substring(address.IndexOf(':'));
                            return address;
                        }
                    }
                }
                catch (Exception) { }
                return null;
            });
        }

        /// <summary>255.255.255.255와 어댑터마다의 브로드캐스트 주소 (와이파이 · 유선이 같이 있어도 다 닿게).</summary>
        private static IEnumerable<IPAddress> BroadcastTargets()
        {
            yield return IPAddress.Broadcast;
            NetworkInterface[] interfaces;
            try { interfaces = NetworkInterface.GetAllNetworkInterfaces(); }
            catch (Exception) { yield break; }
            foreach (var ni in interfaces)
            {
                if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    continue;
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork || ua.IPv4Mask == null)
                        continue;
                    var ip = ua.Address.GetAddressBytes();
                    var mask = ua.IPv4Mask.GetAddressBytes();
                    var broadcast = new byte[4];
                    for (int i = 0; i < 4; i++)
                        broadcast[i] = (byte)(ip[i] | ~mask[i]);
                    yield return new IPAddress(broadcast);
                }
            }
        }
    }
}
