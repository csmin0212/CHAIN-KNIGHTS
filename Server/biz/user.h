#ifndef __USER_H__
#define __USER_H__

#include <memory>
#include <vector>
#include <concepts>
#include <string>
#include <atomic>
#include <chrono>
#include <deque>
#include "packet.h"

class Session;

/// 접속한 플레이어 한 명. 광장 위치·직업·상태(광장/파티/전투)를 들고 있다.
class User
{
public:
    using userid_t = std::uint32_t;

    enum class State : std::int8_t
    {
        Plaza = 0,
        Party = 1,
        Battle = 2,
    };

public:
    User(std::shared_ptr<Session> session, userid_t user_id);

    userid_t get_user_id() const;
    void set_username(std::string str);
    const std::string& get_username() const;

    bool is_connected() const;
    bool disconnect();

    template <PacketType T>
    bool send(const T& packet)
    {
        return send(packet.serialize());
    }

    bool send(const std::vector<std::byte>& data);

    bool is_login() const;
    void set_login(bool state);

    std::int8_t get_job() const { return job_; }
    void set_job(std::int8_t job) { job_ = job; }

    std::int16_t get_level() const { return level_; }
    void set_level(std::int16_t level) { level_ = level; }

    State get_state() const { return state_; }
    void set_state(State state) { state_ = state; }

    /// 접속한 곳 (IPv4 점 표기). 한 IP의 동시 접속 수를 셀 때 쓴다.
    const std::string& get_remote_ip() const { return remote_ip_; }
    void set_remote_ip(std::string ip) { remote_ip_ = std::move(ip); }

    /// 마지막으로 무엇이든 받은 때 (리액터 스레드가 쓰고 청소 스레드가 읽는다).
    void touch();
    std::int64_t idle_ms() const;

    /// 도배 막기: 정한 만큼까지만 허락한다. 넘으면 false (그 패킷은 버린다). 디스패처 스레드에서만 부른다.
    bool allow_chat();
    bool allow_relay();

public:
    struct PosInfo
    {
        float x;
        float y;
        std::int8_t facing;
        std::int8_t map; // 0 광장, 1 성문 밖 들판 (Core.Town.TownData.Maps 순서)
    };
    PosInfo get_pos() const;
    void set_pos(float x, float y, std::int8_t facing, std::int8_t map);

private:
    std::shared_ptr<Session> session_;
    std::atomic<bool> connected_{ true };
    userid_t user_id_;
    std::string username_;
    bool logined_{ false };
    std::int8_t job_{ 1 };
    std::int16_t level_{ 1 };
    State state_{ State::Plaza };
    std::string remote_ip_;
    std::atomic<std::int64_t> last_seen_ms_{ 0 };
    std::deque<std::int64_t> chat_times_;
    std::int64_t relay_window_start_ms_{ 0 };
    int relay_count_{ 0 };

    // 광장 기본 위치: 나침반 한가운데 (월드 2560×1440, 원점 왼쪽 아래)
    PosInfo pos_{ 1280.0f, 560.0f, 0, 0 };
};

#endif // __USER_H__
