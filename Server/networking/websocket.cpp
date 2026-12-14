#include "websocket.h"
#include <algorithm>
#include <array>
#include <cctype>
#include <cstring>
#include <sstream>

namespace
{
    const char* const kGuid = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";

    std::uint32_t rol(std::uint32_t v, int bits) { return (v << bits) | (v >> (32 - bits)); }

    std::array<std::uint8_t, 20> sha1(const std::string& input)
    {
        std::uint32_t h0 = 0x67452301, h1 = 0xEFCDAB89, h2 = 0x98BADCFE, h3 = 0x10325476, h4 = 0xC3D2E1F0;
        std::vector<std::uint8_t> msg(input.begin(), input.end());
        std::uint64_t bit_len = static_cast<std::uint64_t>(msg.size()) * 8;
        msg.push_back(0x80);
        while (msg.size() % 64 != 56)
            msg.push_back(0);
        for (int i = 7; i >= 0; --i)
            msg.push_back(static_cast<std::uint8_t>(bit_len >> (i * 8)));

        for (std::size_t chunk = 0; chunk < msg.size(); chunk += 64)
        {
            std::uint32_t w[80];
            for (int i = 0; i < 16; ++i)
                w[i] = (std::uint32_t(msg[chunk + i * 4]) << 24) | (std::uint32_t(msg[chunk + i * 4 + 1]) << 16)
                     | (std::uint32_t(msg[chunk + i * 4 + 2]) << 8) | std::uint32_t(msg[chunk + i * 4 + 3]);
            for (int i = 16; i < 80; ++i)
                w[i] = rol(w[i - 3] ^ w[i - 8] ^ w[i - 14] ^ w[i - 16], 1);

            std::uint32_t a = h0, b = h1, c = h2, d = h3, e = h4;
            for (int i = 0; i < 80; ++i)
            {
                std::uint32_t f, k;
                if (i < 20)      { f = (b & c) | (~b & d);           k = 0x5A827999; }
                else if (i < 40) { f = b ^ c ^ d;                    k = 0x6ED9EBA1; }
                else if (i < 60) { f = (b & c) | (b & d) | (c & d);  k = 0x8F1BBCDC; }
                else             { f = b ^ c ^ d;                    k = 0xCA62C1D6; }
                std::uint32_t temp = rol(a, 5) + f + e + k + w[i];
                e = d; d = c; c = rol(b, 30); b = a; a = temp;
            }
            h0 += a; h1 += b; h2 += c; h3 += d; h4 += e;
        }

        std::array<std::uint8_t, 20> out{};
        std::uint32_t hs[5] = { h0, h1, h2, h3, h4 };
        for (int i = 0; i < 5; ++i)
            for (int j = 0; j < 4; ++j)
                out[i * 4 + j] = static_cast<std::uint8_t>(hs[i] >> (24 - j * 8));
        return out;
    }

    std::string base64(const std::uint8_t* data, std::size_t len)
    {
        static const char* table = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";
        std::string out;
        for (std::size_t i = 0; i < len; i += 3)
        {
            std::uint32_t n = std::uint32_t(data[i]) << 16;
            if (i + 1 < len) n |= std::uint32_t(data[i + 1]) << 8;
            if (i + 2 < len) n |= std::uint32_t(data[i + 2]);
            out += table[(n >> 18) & 63];
            out += table[(n >> 12) & 63];
            out += i + 1 < len ? table[(n >> 6) & 63] : '=';
            out += i + 2 < len ? table[n & 63] : '=';
        }
        return out;
    }

    std::string lower(std::string s)
    {
        std::transform(s.begin(), s.end(), s.begin(), [](unsigned char c) { return static_cast<char>(std::tolower(c)); });
        return s;
    }

    std::string trim(const std::string& s)
    {
        std::size_t b = s.find_first_not_of(" \t\r\n");
        if (b == std::string::npos)
            return "";
        std::size_t e = s.find_last_not_of(" \t\r\n");
        return s.substr(b, e - b + 1);
    }
}

namespace ws
{
    std::string sha1_base64(const std::string& text)
    {
        auto digest = sha1(text);
        return base64(digest.data(), digest.size());
    }

    std::size_t find_request_end(const std::vector<std::byte>& buffer)
    {
        const char* data = reinterpret_cast<const char*>(buffer.data());
        for (std::size_t i = 3; i < buffer.size(); ++i)
            if (data[i - 3] == '\r' && data[i - 2] == '\n' && data[i - 1] == '\r' && data[i] == '\n')
                return i + 1;
        return 0;
    }

    Handshake accept(const std::vector<std::byte>& buffer, std::size_t request_end)
    {
        Handshake result;
        std::string request(reinterpret_cast<const char*>(buffer.data()), request_end);
        std::istringstream lines(request);
        std::string line, key, upgrade;
        std::getline(lines, line); // GET /path HTTP/1.1
        while (std::getline(lines, line))
        {
            std::size_t colon = line.find(':');
            if (colon == std::string::npos)
                continue;
            std::string name = lower(trim(line.substr(0, colon)));
            std::string value = trim(line.substr(colon + 1));
            if (name == "sec-websocket-key")
                key = value;
            else if (name == "upgrade")
                upgrade = lower(value);
            else if (name == "x-forwarded-for")
                result.forwarded_ip = trim(value.substr(0, value.find(',')));
            else if (name == "x-real-ip" && result.forwarded_ip.empty())
                result.forwarded_ip = value;
        }

        if (key.empty() || upgrade != "websocket")
        {
            // 브라우저로 주소를 그냥 열었을 때 · 상태 확인용
            const char* body = "CHAIN KNIGHTS plaza\n";
            result.response = std::string("HTTP/1.1 400 Bad Request\r\nContent-Type: text/plain\r\nConnection: close\r\nContent-Length: ")
                + std::to_string(std::strlen(body)) + "\r\n\r\n" + body;
            return result;
        }

        result.ok = true;
        result.response = "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: "
            + sha1_base64(key + kGuid) + "\r\n\r\n";
        return result;
    }

    Status decode(const std::vector<std::byte>& buffer, std::size_t& consumed,
                  std::vector<std::byte>& plain, std::vector<std::byte>& pong, std::size_t max_payload)
    {
        consumed = 0;
        const auto* data = reinterpret_cast<const std::uint8_t*>(buffer.data());
        std::size_t size = buffer.size();
        while (size - consumed >= 2)
        {
            std::size_t at = consumed;
            std::uint8_t b0 = data[at], b1 = data[at + 1];
            std::uint8_t opcode = b0 & 0x0F;
            bool masked = (b1 & 0x80) != 0;
            std::uint64_t len = b1 & 0x7F;
            at += 2;
            if (len == 126)
            {
                if (size - at < 2) break;
                len = (std::uint64_t(data[at]) << 8) | data[at + 1];
                at += 2;
            }
            else if (len == 127)
            {
                if (size - at < 8) break;
                len = 0;
                for (int i = 0; i < 8; ++i)
                    len = (len << 8) | data[at + i];
                at += 8;
            }
            if (!masked || len > max_payload)
                return Status::Error; // 브라우저가 보내는 프레임은 늘 마스크가 있다
            if (size - at < 4) break;
            std::uint8_t mask[4] = { data[at], data[at + 1], data[at + 2], data[at + 3] };
            at += 4;
            if (size - at < len) break;

            std::vector<std::byte> payload(static_cast<std::size_t>(len));
            for (std::size_t i = 0; i < len; ++i)
                payload[i] = static_cast<std::byte>(data[at + i] ^ mask[i % 4]);
            at += static_cast<std::size_t>(len);
            consumed = at;

            switch (opcode)
            {
            case 0x0: // 이어지는 조각
            case 0x1: // 텍스트 (쓰지 않지만 막지 않는다)
            case 0x2: // 바이너리
                plain.insert(plain.end(), payload.begin(), payload.end());
                if (plain.size() > max_payload * 4)
                    return Status::Error;
                break;
            case 0x8:
                return Status::Close;
            case 0x9:
            {
                auto reply = frame(payload, 0xA);
                pong.insert(pong.end(), reply.begin(), reply.end());
                break;
            }
            default: // 0xA pong 등
                break;
            }
        }
        return Status::Ok;
    }

    std::vector<std::byte> frame(const std::vector<std::byte>& payload, std::uint8_t opcode)
    {
        std::vector<std::byte> out;
        out.reserve(payload.size() + 10);
        out.push_back(static_cast<std::byte>(0x80 | opcode));
        std::size_t len = payload.size();
        if (len < 126)
            out.push_back(static_cast<std::byte>(len));
        else if (len <= 0xFFFF)
        {
            out.push_back(static_cast<std::byte>(126));
            out.push_back(static_cast<std::byte>((len >> 8) & 0xFF));
            out.push_back(static_cast<std::byte>(len & 0xFF));
        }
        else
        {
            out.push_back(static_cast<std::byte>(127));
            for (int i = 7; i >= 0; --i)
                out.push_back(static_cast<std::byte>((static_cast<std::uint64_t>(len) >> (i * 8)) & 0xFF));
        }
        out.insert(out.end(), payload.begin(), payload.end());
        return out;
    }
}
