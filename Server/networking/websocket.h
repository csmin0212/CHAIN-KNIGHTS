#ifndef __WEBSOCKET_H__
#define __WEBSOCKET_H__

// 브라우저(웹 빌드)용 웹소켓 (RFC 6455). 같은 포트에서 첫 바이트가 "GET "이면 웹소켓으로 본다.
// 게임 패킷 틀(헤더 id + size + 본문)은 그대로 두고, 웹소켓 바이너리 메시지에 실어 나른다.

#include <cstddef>
#include <cstdint>
#include <string>
#include <vector>

namespace ws
{
    // 손 맞춤 요청(HTTP)의 끝 "\r\n\r\n" 뒤 위치. 아직 다 안 왔으면 0.
    std::size_t find_request_end(const std::vector<std::byte>& buffer);

    struct Handshake
    {
        bool ok = false;
        std::string response;      // 보낼 HTTP 응답 (101 또는 400)
        std::string forwarded_ip;  // 앞단 프록시(Caddy 등)가 넘긴 진짜 IP. 없으면 빈 문자열
    };

    // 요청 머리(request_end 바이트)를 읽어 응답을 만든다.
    Handshake accept(const std::vector<std::byte>& buffer, std::size_t request_end);

    enum class Status { Ok, Close, Error };

    // 받은 바이트에서 완성된 프레임을 풀어 plain에 본문을 붙인다. consumed는 쓴 바이트 수.
    // ping이 오면 pong에 보낼 프레임을 붙인다.
    Status decode(const std::vector<std::byte>& buffer, std::size_t& consumed,
                  std::vector<std::byte>& plain, std::vector<std::byte>& pong, std::size_t max_payload);

    // 서버 → 브라우저 바이너리 프레임 (마스크 없음)
    std::vector<std::byte> frame(const std::vector<std::byte>& payload, std::uint8_t opcode = 0x2);

    // 테스트용
    std::string sha1_base64(const std::string& text);
}

#endif // __WEBSOCKET_H__
