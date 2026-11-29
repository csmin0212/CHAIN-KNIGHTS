#include "dispatcher.h"
#include "world.h"
#include "packet.h"
#include "packets_generated.h"
#include <chrono>
#include <memory>
#include <span>
#include <iostream>

namespace
{
    constexpr std::size_t MaxNameBytes = 32;
    // 클라이언트(Core/Net/NetVersion.cs)와 같은 약속 번호. 패킷 모양을 바꾸면 둘 다 올린다.
    constexpr std::int16_t ProtocolVersion = 4;
    constexpr std::size_t MaxChatBytes = 256;
    constexpr float WorldWidth = 4096.0f; // 가장 큰 맵(들판 2880×1620)까지 넉넉히
    constexpr float WorldHeight = 4096.0f;

    bool inside_world(float x, float y)
    {
        return x >= 0.0f && x <= WorldWidth && y >= 0.0f && y <= WorldHeight;
    }
}

Dispatcher::Dispatcher(std::shared_ptr<World> world)
    : world_(std::move(world))
{
    init_handlers();
}

void Dispatcher::add_packet(std::shared_ptr<User> user, std::vector<std::byte> packet)
{
    std::lock_guard<std::mutex> lock(mutex_);
    packet_queue_.push({ user, std::move(packet) });
    cv_.notify_one();
}

void Dispatcher::run(std::stop_token token)
{
    while (!token.stop_requested())
    {
        std::unique_lock<std::mutex> lock(mutex_);
        if (cv_.wait(lock, token, [this]() { return !packet_queue_.empty(); }) == false)
            break;

        if (token.stop_requested())
            break;

        auto [user, packet] = packet_queue_.front();
        packet_queue_.pop();
        lock.unlock();

        const auto* header = reinterpret_cast<const PacketHeader*>(packet.data());
        std::span<const std::byte> payload(packet.data() + sizeof(PacketHeader), header->packet_size - sizeof(PacketHeader));

        auto func_iter = dispatch_list_.find(header->packet_id);
        if (func_iter == dispatch_list_.end())
        {
            std::cout << "[DISPATCH] unknown packet " << header->packet_id << " from user " << user->get_user_id() << std::endl;
            continue;
        }

        Error result = Error::None;
        try
        {
            result = std::invoke(func_iter->second, user, payload);
        }
        catch (const std::exception& e)
        {
            std::cout << "[DISPATCH] handler threw. id " << header->packet_id
                      << " user " << user->get_user_id() << " : " << e.what() << std::endl;
            handle_disconnect(user, {});
            continue;
        }

        if (result != Error::None)
        {
            std::cout << "[DISPATCH] handler error. id " << header->packet_id
                      << " user " << user->get_user_id() << " : " << static_cast<int>(result) << std::endl;
            handle_disconnect(user, {});
            continue;
        }
    }
}

void Dispatcher::init_handlers()
{
    register_handler<Packet::C2S_Connect>([this](auto user, const auto& packet) { return handle_connect(user, packet); });
    register_handler<Packet::C2S_Disconnect>([this](auto user, const auto& packet) { return handle_disconnect(user, packet); });
    register_handler<Packet::C2S_SetPosition>([this](auto user, const auto& packet) { return handle_set_position(user, packet); });
    register_handler<Packet::C2S_Move>([this](auto user, const auto& packet) { return handle_move(user, packet); });
    register_handler<Packet::C2S_Chat>([this](auto user, const auto& packet) { return handle_chat(user, packet); });
    register_handler<Packet::C2S_CoopRelay>([this](auto user, const auto& packet) { return handle_coop_relay(user, packet); });
    register_handler<Packet::C2S_Status>([this](auto user, const auto& packet) { return handle_status(user, packet); });
    register_handler<Packet::C2S_Ping>([this](auto user, const auto& packet) { return handle_ping(user, packet); });
}

void Dispatcher::send_error(std::shared_ptr<User> user, std::int16_t code, const std::string& message)
{
    Packet::S2C_Error error;
    error.code = code;
    error.message = message;
    user->send(error);
}

// ───────────────────────── 광장 ─────────────────────────

/// 입장: 이름·직업을 받고, 본인에게는 자기 번호와 지금 있는 모든 사람을, 남들에게는 새 사람을 알린다.
Error Dispatcher::handle_connect(std::shared_ptr<User> user, const Packet::C2S_Connect& packet)
{
    if (user->is_login())
        return Error::AlreadyLoggedIn;
    // 빌드가 다른 클라이언트: 광장에 들이지 않고 까닭만 알린다 (연결은 클라이언트가 끊는다. 바로 끊으면 이 알림이 못 갈 수 있다)
    if (packet.version != ProtocolVersion)
    {
        std::cout << "[PLAZA] version mismatch user=" << user->get_user_id() << " client=" << packet.version
                  << " server=" << ProtocolVersion << std::endl;
        send_error(user, 2, "version:" + std::to_string(ProtocolVersion));
        return Error::None;
    }
    if (packet.username.empty() || packet.username.size() > MaxNameBytes)
    {
        send_error(user, 1, "bad name");
        return Error::BadRequest;
    }

    user->set_login(true);
    user->set_username(packet.username);
    user->set_job(packet.job);
    user->set_level(packet.level < 1 ? 1 : packet.level);
    user->set_state(User::State::Plaza);
    {
        auto pos = user->get_pos();
        user->set_pos(pos.x, pos.y, pos.facing, packet.map);
    }

    auto describe = [](const std::shared_ptr<User>& who, bool other)
    {
        Packet::S2C_Connect info;
        info.userid = static_cast<std::int32_t>(who->get_user_id());
        info.username = who->get_username();
        info.job = who->get_job();
        info.level = who->get_level();
        info.is_other_user = other;
        auto pos = who->get_pos();
        info.x = pos.x;
        info.y = pos.y;
        info.facing = pos.facing;
        info.map = pos.map;
        info.state = static_cast<std::int8_t>(who->get_state());
        info.version = ProtocolVersion;
        // 광장의 시간대를 모두 같게: 서버 시계(유닉스 초)를 알려 주면 클라이언트가 같은 낮·저녁·밤을 계산한다
        info.clock = static_cast<std::int32_t>(std::chrono::duration_cast<std::chrono::seconds>(std::chrono::system_clock::now().time_since_epoch()).count());
        return info;
    };

    // 남들에게: 새 사람
    world_->broadcast_except_user(describe(user, true), user);
    // 본인에게: 나 (is_other_user=false) + 이미 있는 사람들
    for (auto& other : world_->get_users())
    {
        if (!other->is_login())
            continue;
        user->send(describe(other, other->get_user_id() != user->get_user_id()));
    }

    std::cout << "[PLAZA] join user=" << user->get_user_id() << " name=" << user->get_username()
              << " job=" << static_cast<int>(user->get_job()) << " online=" << world_->get_users().size() << std::endl;
    return Error::None;
}

Error Dispatcher::handle_disconnect(std::shared_ptr<User> user, [[ maybe_unused ]] const Packet::C2S_Disconnect& packet)
{
    std::cout << "[PLAZA] leave user=" << user->get_user_id() << std::endl;

    user->disconnect();
    if (world_->remove_user(user->get_user_id()) == false)
        return Error::None;

    Packet::S2C_Disconnect leave;
    leave.userid = static_cast<std::int32_t>(user->get_user_id());
    leave.reason = "left";
    world_->broadcast_except_user(leave, user);
    return Error::None;
}

Error Dispatcher::handle_set_position(std::shared_ptr<User> user, const Packet::C2S_SetPosition& packet)
{
    if (!user->is_login())
        return Error::NotLoggedIn;
    if (!inside_world(packet.x, packet.y))
        return Error::None;
    user->set_pos(packet.x, packet.y, packet.facing, packet.map);

    Packet::S2C_SetPosition pos;
    pos.userid = static_cast<std::int32_t>(user->get_user_id());
    pos.x = packet.x;
    pos.y = packet.y;
    pos.facing = packet.facing;
    pos.map = packet.map;
    world_->broadcast_except_user(pos, user);
    return Error::None;
}

/// 걷기: 보낸 사람 빼고 모두에게. 보낸 사람은 자기 화면에서 이미 움직였다.
Error Dispatcher::handle_move(std::shared_ptr<User> user, const Packet::C2S_Move& packet)
{
    if (!user->is_login())
        return Error::NotLoggedIn;
    if (!inside_world(packet.x, packet.y))
        return Error::None;
    user->set_pos(packet.x, packet.y, packet.facing, packet.map);

    Packet::S2C_Move move;
    move.userid = static_cast<std::int32_t>(user->get_user_id());
    move.x = packet.x;
    move.y = packet.y;
    move.vx = packet.vx;
    move.vy = packet.vy;
    move.facing = packet.facing;
    move.moving = packet.moving;
    move.map = packet.map;
    world_->broadcast_except_user(move, user);
    return Error::None;
}

/// 채팅: 보낸 사람을 포함해 모두에게 (보낸 사람도 서버가 돌려준 것을 보고 표시한다).
Error Dispatcher::handle_chat(std::shared_ptr<User> user, const Packet::C2S_Chat& packet)
{
    if (!user->is_login())
        return Error::NotLoggedIn;
    if (packet.message.empty() || packet.message.size() > MaxChatBytes)
        return Error::None;
    if (!user->allow_chat())
    {
        send_error(user, 3, "slow");
        return Error::None;
    }

    Packet::S2C_Chat chat;
    chat.userid = static_cast<std::int32_t>(user->get_user_id());
    chat.username = user->get_username();
    chat.message = packet.message;
    world_->broadcast(chat);

    std::cout << "[CHAT] user=" << chat.userid << " " << chat.username << ": " << chat.message << std::endl;
    return Error::None;
}

/// 협력 전투 중계: 보낸 사람의 userid를 붙여 상대(target)에게만 그대로 넘긴다. 내용은 서버가 보지 않는다.
/// 상대가 없으면 조용히 버린다 (호스트가 나간 경우는 Disconnect로 따로 알려진다).
Error Dispatcher::handle_coop_relay(std::shared_ptr<User> user, const Packet::C2S_CoopRelay& packet)
{
    if (!user->is_login())
        return Error::NotLoggedIn;
    if (!user->allow_relay())
        return Error::None;
    auto target = world_->get_user(static_cast<User::userid_t>(packet.target));
    if (!target || !target->is_login())
        return Error::None;
    Packet::S2C_CoopRelay relay;
    relay.from = static_cast<std::int32_t>(user->get_user_id());
    relay.payload = packet.payload;
    target->send(relay);
    return Error::None;
}

/// 살아 있다는 신호 (클라이언트가 10초마다). 받은 때는 리액터가 이미 적어 두었다. 서버 시계를 돌려준다.
Error Dispatcher::handle_ping(std::shared_ptr<User> user, [[ maybe_unused ]] const Packet::C2S_Ping& packet)
{
    Packet::S2C_Ping pong;
    pong.clock = static_cast<std::int32_t>(std::chrono::duration_cast<std::chrono::seconds>(std::chrono::system_clock::now().time_since_epoch()).count());
    user->send(pong);
    return Error::None;
}

Error Dispatcher::handle_status(std::shared_ptr<User> user, const Packet::C2S_Status& packet)
{
    if (!user->is_login())
        return Error::NotLoggedIn;
    if (packet.state < 0 || packet.state > 2)
        return Error::None;
    user->set_state(static_cast<User::State>(packet.state));
    // 대표(직업)와 머리 위 이름이 바뀌었으면 함께 (여관에서 대표를 바꾸거나, 등록에서 파티 이름을 적었을 때)
    if (packet.job >= 1 && packet.job <= 4)
        user->set_job(packet.job);
    if (!packet.username.empty() && packet.username.size() <= MaxNameBytes)
        user->set_username(packet.username);

    Packet::S2C_Status status;
    status.userid = static_cast<std::int32_t>(user->get_user_id());
    status.state = packet.state;
    status.job = user->get_job();
    status.username = user->get_username();
    world_->broadcast_except_user(status, user);
    return Error::None;
}
