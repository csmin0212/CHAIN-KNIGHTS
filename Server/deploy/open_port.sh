#!/usr/bin/env bash
# install.sh · install_wss.sh가 불러 쓴다: 이 서버 안쪽 방화벽에서 TCP 포트를 연다.
#   ufw를 켜 둔 서버는 ufw로, 오라클 클라우드 우분투처럼 iptables에 REJECT 줄이 박혀 있는 서버는 그 줄 앞에 ACCEPT를 끼운다.
# 클라우드 콘솔의 보안 목록 · 방화벽 규칙은 여기서 못 건드린다. 거기서도 따로 열어야 한다.
open_port() {
    local port="$1"
    if command -v ufw >/dev/null && ufw status | grep -q "Status: active"; then
        ufw allow "${port}/tcp"
        return
    fi
    if command -v iptables >/dev/null && iptables -S INPUT | grep -q -- "-j REJECT"; then
        if ! iptables -C INPUT -p tcp -m state --state NEW --dport "$port" -j ACCEPT 2>/dev/null; then
            local at
            at="$(iptables -L INPUT --line-numbers -n | awk '$2=="REJECT"{print $1; exit}')"
            iptables -I INPUT "$at" -p tcp -m state --state NEW --dport "$port" -j ACCEPT
        fi
        if command -v netfilter-persistent >/dev/null; then
            netfilter-persistent save >/dev/null
        fi
    fi
}
