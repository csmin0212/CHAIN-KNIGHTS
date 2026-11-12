namespace ChainKnights.Core.Net
{
    /// <summary>
    /// 광장 서버와 클라이언트가 맞춰야 하는 약속 번호. 패킷(packet.json)이나 협력 메시지 모양을 바꾸면 하나 올린다.
    /// 서버(Server/biz/dispatcher.cpp의 ProtocolVersion)와 같은 값이어야 붙는다. 다르면 서버가 거절하고 화면에 알린다.
    /// </summary>
    public static class NetVersion
    {
        public const int Protocol = 3;
    }
}
