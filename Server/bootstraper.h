#ifndef __BOOTSTRAPER_H__
#define __BOOTSTRAPER_H__

#include <thread>
#include <memory>
#include <stop_token>
#include <string>
#include <vector>
#include <cstddef>

class Reactor;
class Acceptor;
class World;
class Dispatcher;
class Session;

class Bootstraper
{
public:
    Bootstraper();
    ~Bootstraper();
    bool run(int port = 8080);
    void stop();

private:
    bool initialize_network(int port);
    void initialize_game();

    void accept_work(std::stop_token token);
    void reactor_work(std::stop_token token);
    /// 5초마다: 오래 아무것도 안 보낸 사람을 끊는다 (선이 조용히 죽은 노트북 · 붙기만 하고 말이 없는 연결).
    void sweep_work(std::stop_token token);
    void on_disconnect(const std::shared_ptr<Session>& session);
    /// 패킷 틀(헤더 id + size + 본문)을 잘라 디스패처로. 쓴 바이트 수, 틀이 깨졌으면 -1.
    std::ptrdiff_t parse_packets(const std::shared_ptr<Session>& session, const std::vector<std::byte>& buffer);
    /// 웹소켓 손 맞춤 직후: 프록시가 넘긴 진짜 IP로 한 IP 제한을 센다. 넘으면 false.
    bool accept_websocket(const std::shared_ptr<Session>& session, const std::string& forwarded_ip);

private:
    std::shared_ptr<Reactor> reactor_;
    std::unique_ptr<Acceptor> acceptor_;
    std::jthread accept_thread_, reactor_thread_, dispatcher_thread_, sweep_thread_;
    int max_per_ip_ = 8;
    int idle_seconds_ = 45;

    std::shared_ptr<World> world_;
    std::shared_ptr<Dispatcher> dispatcher_;
};

#endif // __BOOTSTRAPER_H__