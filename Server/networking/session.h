#ifndef __SESSION_H__
#define __SESSION_H__

#include <memory>
#include <vector>
#include <cstddef>
#include <atomic>

class Reactor;
class Socket;

class Session : public std::enable_shared_from_this<Session>
{
public:
    // 접속 방식: 첫 바이트를 보고 정한다. "GET "이면 브라우저 웹소켓 (networking/websocket.h)
    enum class Transport : int { Unknown, Raw, WsHandshake, WebSocket };

    Session(std::weak_ptr<Reactor> reactor, std::shared_ptr<Socket> sock);

    std::shared_ptr<Socket> get_sock() const;
    std::vector<std::byte>& get_recv_buffer();
    std::vector<std::byte>& get_send_buffer();

    // 게임 패킷을 보낸다. 웹소켓이면 바이너리 프레임에 싣는다.
    bool send(const std::vector<std::byte>& data);
    // 틀 없이 그대로 (웹소켓 손 맞춤 응답 · pong)
    bool send_raw(const std::vector<std::byte>& data);

    Transport get_transport() const { return transport_.load(); }
    void set_transport(Transport t) { transport_.store(t); }
    // 웹소켓 프레임을 푼 본문 (게임 패킷 바이트). 리액터 스레드만 만진다.
    std::vector<std::byte>& get_plain_buffer() { return plain_buffer; }
    void consume_recv_buffer(size_t bytes);
    void consume_send_buffer(size_t bytes);

    bool close();

private:
    std::weak_ptr<Reactor> reactor_;
    std::shared_ptr<Socket> sock_;
    std::vector<std::byte> recv_buffer;
    std::vector<std::byte> send_buffer;
    std::vector<std::byte> plain_buffer;
    std::atomic<Transport> transport_{ Transport::Unknown };
};

#endif // __SESSION_H__