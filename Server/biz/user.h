#ifndef __USER_H__
#define __USER_H__

#include <memory>
#include <vector>
#include <concepts>
#include <string>
#include <atomic>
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

    // 광장 기본 위치: 나침반 한가운데 (월드 2560×1440, 원점 왼쪽 아래)
    PosInfo pos_{ 1280.0f, 560.0f, 0, 0 };
};

#endif // __USER_H__
