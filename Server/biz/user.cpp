#include "user.h"
#include "session.h"
#include <vector>

namespace
{
    std::int64_t now_ms()
    {
        return std::chrono::duration_cast<std::chrono::milliseconds>(std::chrono::steady_clock::now().time_since_epoch()).count();
    }
}

User::User(std::shared_ptr<Session> session, userid_t user_id)
    : session_(std::move(session)), user_id_(user_id)
{
    touch();
}

void User::touch()
{
    last_seen_ms_ = now_ms();
}

std::int64_t User::idle_ms() const
{
    return now_ms() - last_seen_ms_.load();
}

/// 채팅: 1초에 2줄, 10초에 8줄까지.
bool User::allow_chat()
{
    auto now = now_ms();
    while (!chat_times_.empty() && now - chat_times_.front() > 10000)
        chat_times_.pop_front();
    int last_second = 0;
    for (auto t : chat_times_)
        if (now - t <= 1000)
            ++last_second;
    if (last_second >= 2 || chat_times_.size() >= 8)
        return false;
    chat_times_.push_back(now);
    return true;
}

/// 협력 중계: 1초에 120개까지 (전투 한 턴은 몇 개뿐이다. 넘는 건 고장이거나 일부러 보낸 것).
bool User::allow_relay()
{
    auto now = now_ms();
    if (now - relay_window_start_ms_ > 1000)
    {
        relay_window_start_ms_ = now;
        relay_count_ = 0;
    }
    return ++relay_count_ <= 120;
}

User::userid_t User::get_user_id() const
{
    return user_id_;
}

void User::set_username(std::string str)
{
    username_ = std::move(str);
}

const std::string& User::get_username() const
{
    return username_;
}

bool User::is_connected() const
{
    return connected_;
}

bool User::disconnect()
{
    if (connected_.exchange(false) == false)
        return false;
    set_login(false);
    session_->close();
    return true;
}

bool User::send(const std::vector<std::byte>& data)
{
    return session_->send(data);
}

bool User::is_login() const
{
    return logined_;
}

void User::set_login(bool state)
{
    logined_ = state;
}

User::PosInfo User::get_pos() const
{
    return pos_;
}

void User::set_pos(float x, float y, std::int8_t facing, std::int8_t map)
{
    pos_ = { x, y, facing, map };
}
