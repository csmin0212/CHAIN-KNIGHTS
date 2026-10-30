#include "bootstraper.h"
#include <atomic>
#include <csignal>
#include <cstdlib>
#include <iostream>

std::atomic<bool> g_stop_flag{false};

void signal_handler([[ maybe_unused ]] int signal)
{
    g_stop_flag = true;
    g_stop_flag.notify_all();
}

/// 사용: ./bin/gameserver [포트]   (기본 8080)
int main(int argc, char** argv)
{
    std::signal(SIGINT, signal_handler);
    std::signal(SIGTERM, signal_handler);
    std::signal(SIGPIPE, SIG_IGN);

    int port = 8080;
    if (argc > 1)
        port = std::atoi(argv[1]);
    std::cout << "CHAIN KNIGHTS server (plaza) starting on port " << port << std::endl;

    Bootstraper bootstraper;
    if (bootstraper.run(port) == false)
        return 1;

    while (g_stop_flag == false) g_stop_flag.wait(false);
    bootstraper.stop();

    return 0;
}
