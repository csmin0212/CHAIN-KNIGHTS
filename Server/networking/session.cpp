#include "session.h"
#include "reactor.h"
#include "websocket.h"
#include <memory>

Session::Session(std::weak_ptr<Reactor> reactor, std::shared_ptr<Socket> sock)
    : reactor_(reactor), sock_(sock)
{

}

std::shared_ptr<Socket> Session::get_sock() const
{
    return sock_;
}

std::vector<std::byte>& Session::get_recv_buffer()
{
    return recv_buffer;
}

std::vector<std::byte>& Session::get_send_buffer()
{
    return send_buffer;
}

bool Session::send(const std::vector<std::byte>& data)
{
    Transport t = transport_.load();
    if (t == Transport::Unknown || t == Transport::WsHandshake)
        return false; // 첫 바이트가 오기 전 · 웹소켓 손 맞춤 중에는 남의 소식(broadcast)을 보내지 않는다. 입장 응답이 전부를 다시 준다
    if (t == Transport::WebSocket)
        return send_raw(ws::frame(data));
    return send_raw(data);
}

bool Session::send_raw(const std::vector<std::byte>& data)
{
    if (auto reactor = reactor_.lock())
    {
        return reactor->send(shared_from_this(), data);
    }
    return false;
}

void Session::consume_recv_buffer(size_t bytes)
{
    recv_buffer.erase(
        recv_buffer.begin(), 
        recv_buffer.begin() + std::min(bytes, recv_buffer.size())
    );
}

void Session::consume_send_buffer(size_t bytes)
{
    send_buffer.erase(
        send_buffer.begin(), 
        send_buffer.begin() + std::min(bytes, send_buffer.size())
    );
}

bool Session::close()
{
    if (auto reactor = reactor_.lock())
        return reactor->remove(shared_from_this());
    return false;
}