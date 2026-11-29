#include "bootstraper.h"
#include "reactor.h"
#include "acceptor.h"
#include "world.h"
#include "packet.h"
#include "dispatcher.h"
#include <stop_token>
#include <iostream>
#include <cstdlib>
#include <arpa/inet.h>
#include <netinet/in.h>
#include <sys/socket.h>

namespace
{
    int env_int(const char* name, int fallback)
    {
        const char* value = std::getenv(name);
        if (value == nullptr || *value == 0)
            return fallback;
        int parsed = std::atoi(value);
        return parsed > 0 ? parsed : fallback;
    }

    std::string peer_ip(int fd)
    {
        sockaddr_in addr{};
        socklen_t len = sizeof(addr);
        if (getpeername(fd, reinterpret_cast<sockaddr*>(&addr), &len) != 0)
            return "?";
        char text[INET_ADDRSTRLEN] = {};
        inet_ntop(AF_INET, &addr.sin_addr, text, sizeof(text));
        return text;
    }
}

Bootstraper::Bootstraper() = default;

Bootstraper::~Bootstraper()
{
    stop();
}

bool Bootstraper::run(int port)
{
    initialize_game();
    return initialize_network(port);
}

void Bootstraper::stop()
{
    dispatcher_thread_.request_stop();
    accept_thread_.request_stop();
    reactor_thread_.request_stop();
    sweep_thread_.request_stop();
    if (sweep_thread_.joinable()) sweep_thread_.join();

    if (accept_thread_.joinable()) accept_thread_.join();
    if (reactor_thread_.joinable()) reactor_thread_.join();
    if (dispatcher_thread_.joinable()) dispatcher_thread_.join();
}

bool Bootstraper::initialize_network(int port)
{
    // 바깥 서버에서 조절: 한 IP 동시 접속 수 (학교 · PC방은 여럿이 한 공인 IP), 무응답 끊김 초
    max_per_ip_ = env_int("PLAZA_MAX_PER_IP", 8);
    idle_seconds_ = env_int("PLAZA_IDLE_SECONDS", 45);
    std::cout << "limits: " << max_per_ip_ << " per IP, idle " << idle_seconds_ << "s" << std::endl;

    reactor_ = std::make_shared<SysPoller>();
    acceptor_ = std::make_unique<Acceptor>();
    if (acceptor_->ready(port, SOMAXCONN) == false)
    {
        std::cout << "Acceptor ready failed: " << std::strerror(errno) << std::endl;
        return false;
    }

    std::cout << "Server opened with port " << port << std::endl;

    accept_thread_ = std::jthread([this](std::stop_token token) {
        accept_work(token);
    });
    reactor_thread_ = std::jthread([this](std::stop_token token) {
        reactor_work(token);
    });
    sweep_thread_ = std::jthread([this](std::stop_token token) {
        sweep_work(token);
    });
    
    return true;
}

void Bootstraper::initialize_game()
{
    world_ = std::make_shared<World>();
    dispatcher_ = std::make_shared<Dispatcher>(world_);
    dispatcher_thread_ = std::jthread([this](std::stop_token token) {
        dispatcher_->run(token);
    });
}

void Bootstraper::accept_work(std::stop_token token)
{
    std::shared_ptr<Socket> sock = acceptor_->get_socket();
    std::stop_callback cb(token, [this]() {
        acceptor_->get_socket()->close();
    });

    while (!token.stop_requested())
    {
        auto client_sock = acceptor_->accept();
        if (client_sock == nullptr)
        {
            if (token.stop_requested())
                break;

            if (errno == EMFILE || errno == ENFILE || errno == ENOBUFS || errno == ENOMEM)
            {
                std::this_thread::sleep_for(std::chrono::microseconds(100));
            }
            continue;
        }
        
        std::string ip = peer_ip(client_sock->get_native_handle());
        int same_ip = 0;
        for (auto& other : world_->get_users())
            if (other->is_connected() && other->get_remote_ip() == ip)
                ++same_ip;
        if (same_ip >= max_per_ip_)
        {
            std::cout << "[CONNECTION] refused " << ip << " (" << same_ip << " already)" << std::endl;
            client_sock->close();
            continue;
        }

        auto session = std::make_shared<Session>(reactor_, client_sock);
        auto user = world_->add_user(session);
        user->set_remote_ip(ip);
        if (reactor_->add(session, Reactor::Event::READ) == false)
        {
            world_->remove_user(user->get_user_id());
            continue;
        }

        std::cout << "[CONNECTION] new user socket : " << session->get_sock()->get_native_handle() << std::endl;
    }
}

void Bootstraper::reactor_work(std::stop_token token)
{
    reactor_->poll(token, [this](
        std::shared_ptr<Session> session,
        std::ptrdiff_t byte_transmit, 
        bool is_write
    ) -> std::ptrdiff_t 
    {
        if (is_write)
        {
            return byte_transmit;
        }

        if (byte_transmit <= 0) // Connection closed
        {
            on_disconnect(session);
            return byte_transmit;
        }

        if (auto user = world_->get_user(session->get_sock()->get_native_handle(), World::raw_type_t))
            user->touch();

        const auto& buffer = session->get_recv_buffer();
        int buffer_index = 0;
        while (buffer.size() - buffer_index >= sizeof(PacketHeader))
        {
            const PacketHeader* header = reinterpret_cast<const PacketHeader*>(buffer.data() + buffer_index);
            if (header->packet_size < sizeof(PacketHeader) || header->packet_size > MAX_PACKET_SIZE)
            {
                on_disconnect(session);
                return -1;
            }

            if (buffer.size() - buffer_index < header->packet_size)
            {
                break;
            }

            dispatcher_->add_packet(
                world_->get_user(session->get_sock()->get_native_handle(), World::raw_type_t),
                std::vector<std::byte>(buffer.begin() + buffer_index, buffer.begin() + buffer_index + header->packet_size)
            );
            buffer_index += header->packet_size;
        }
        
        return buffer_index;
    });
}

void Bootstraper::sweep_work(std::stop_token token)
{
    while (!token.stop_requested())
    {
        for (int i = 0; i < 50 && !token.stop_requested(); ++i)
            std::this_thread::sleep_for(std::chrono::milliseconds(100));
        for (auto& user : world_->get_users())
        {
            if (user->is_connected() && user->idle_ms() > idle_seconds_ * 1000LL)
            {
                std::cout << "[CONNECTION] idle user " << user->get_user_id() << " (" << user->get_remote_ip() << ")" << std::endl;
                // 끊는 일은 디스패처 스레드가 (다른 사람들에게 나갔다고 알린다)
                dispatcher_->add_packet(user, Packet::C2S_Disconnect{}.serialize());
                user->touch();
            }
        }
    }
}

void Bootstraper::on_disconnect(const std::shared_ptr<Session>& session)
{
    auto user = world_->get_user(session->get_sock()->get_native_handle(), World::raw_type_t);
    if (user == nullptr)
        return;
    dispatcher_->add_packet(user, Packet::C2S_Disconnect{}.serialize());
}