// PC8801emu offline reference event renderer; MIT licensed project code.
// Third-party ymfm remains under vendor/ymfm/LICENSE (BSD-3-Clause).
#include "ymfm_opn.h"

#include <array>
#include <cstdint>
#include <iostream>
#include <limits>
#include <stdexcept>
#include <string>
#include <vector>
#ifdef _WIN32
#include <fcntl.h>
#include <io.h>
#endif

namespace {

constexpr uint64_t never = std::numeric_limits<uint64_t>::max();

class host : public ymfm::ymfm_interface
{
public:
    uint64_t now = 0;
    std::array<uint64_t, 2> deadlines{{never, never}};
    uint64_t busy_until = 0;

    void advance(uint64_t until)
    {
        if (until < now)
            throw std::runtime_error("backwards host time");
        while (true)
        {
            unsigned timer = deadlines[0] <= deadlines[1] ? 0 : 1;
            uint64_t due = deadlines[timer];
            if (due == never || due > until)
                break;
            now = due;
            // Remove the old deadline before calling the engine: expiry may
            // immediately schedule the next period through ymfm_set_timer.
            deadlines[timer] = never;
            std::cerr << "{\"type\":\"timer_expire\",\"t\":" << now
                      << ",\"timer\":" << timer << "}\n";
            m_engine->engine_timer_expired(timer);
        }
        now = until;
    }

    void ymfm_sync_mode_write(uint8_t value) override
    {
        // The loop has already dispatched all device deadlines at now before
        // explicit writes. No deferred host scheduling or empty callback.
        m_engine->engine_mode_write(value);
    }

    void ymfm_sync_check_interrupts() override
    {
        m_engine->engine_check_interrupts();
    }

    void ymfm_set_timer(uint32_t timer, int32_t duration) override
    {
        if (timer >= deadlines.size() || duration == 0)
            throw std::runtime_error("invalid reference timer notification");
        if (duration < 0)
        {
            deadlines[timer] = never;
            std::cerr << "{\"type\":\"timer_cancel\",\"t\":" << now
                      << ",\"timer\":" << timer << "}\n";
        }
        else
        {
            deadlines[timer] = now + uint32_t(duration);
            std::cerr << "{\"type\":\"timer_set\",\"t\":" << now
                      << ",\"timer\":" << timer << ",\"deadline\":"
                      << deadlines[timer] << "}\n";
        }
    }

    void ymfm_set_busy_end(uint32_t clocks) override
    {
        busy_until = now + clocks;
        std::cerr << "{\"type\":\"busy_end\",\"t\":" << now
                  << ",\"deadline\":" << busy_until << "}\n";
    }

    bool ymfm_is_busy() override { return now < busy_until; }

    void ymfm_update_irq(bool asserted) override
    {
        std::cerr << "{\"type\":\"irq\",\"t\":" << now
                  << ",\"asserted\":" << (asserted ? "true" : "false") << "}\n";
    }

    uint8_t ymfm_external_read(ymfm::access_class type, uint32_t address) override
    {
        // Artificial cases have fixed-zero external inputs, never real devices.
        std::cerr << "{\"type\":\"external_read\",\"t\":" << now
                  << ",\"access\":" << unsigned(type) << ",\"address\":"
                  << address << ",\"value\":0}\n";
        return 0;
    }

    void ymfm_external_write(ymfm::access_class type, uint32_t address, uint8_t value) override
    {
        std::cerr << "{\"type\":\"external_write\",\"t\":" << now
                  << ",\"access\":" << unsigned(type) << ",\"address\":"
                  << address << ",\"value\":" << unsigned(value) << "}\n";
    }
};

struct event
{
    uint64_t time;
    char operation;
    uint32_t first;
    uint32_t second;
};

void write_sample(ymfm::ym2203::output_data const &sample)
{
    // Explicit little-endian int32, independent of host endianness and CRT mode.
    std::array<char, 16> bytes;
    for (unsigned output = 0; output < 4; ++output)
    {
        uint32_t value = static_cast<uint32_t>(sample.data[output]);
        for (unsigned byte = 0; byte < 4; ++byte)
            bytes[4 * output + byte] = static_cast<char>((value >> (8 * byte)) & 255);
    }
    std::cout.write(bytes.data(), bytes.size());
}

int render()
{
    std::string magic;
    uint64_t clock, duration, step, count;
    if (!(std::cin >> magic >> clock >> duration >> step >> count)
        || magic != "YMFM_RENDER_V1" || clock != 3993600 || step != 4
        || duration == 0 || duration % step != 0 || duration / step > 10000000
        || count > 100000)
        throw std::runtime_error("invalid renderer header");
    std::vector<event> events;
    events.reserve(static_cast<size_t>(count));
    uint64_t previous = 0;
    for (uint64_t n = 0; n < count; ++n)
    {
        uint64_t time, first, second;
        char operation;
        if (!(std::cin >> time >> operation >> first >> second)
            || (operation != 'W' && operation != 'R') || time < previous
            || time >= duration || time % step != 0 || first > 255 || second > 255
            || (operation == 'R' && (second & ~first) != 0))
            throw std::runtime_error("invalid renderer event");
        events.push_back({time, operation, uint32_t(first), uint32_t(second)});
        previous = time;
    }
    std::string extra;
    if (std::cin >> extra)
        throw std::runtime_error("unexpected trailing renderer input");

    host interface;
    ymfm::ym2203 chip(interface);
    chip.set_fidelity(ymfm::OPN_FIDELITY_MAX);
    chip.reset();
    if (chip.sample_rate(uint32_t(clock)) != clock / step)
        throw std::runtime_error("unexpected reference sample rate");
    size_t next = 0;
    for (uint64_t time = 0; time < duration; time += step)
    {
        interface.advance(time);
        while (next < events.size() && events[next].time == time)
        {
            event const &e = events[next++];
            if (e.operation == 'W')
            {
                std::cerr << "{\"type\":\"write_register\",\"t\":" << time
                          << ",\"register\":" << e.first << ",\"value\":" << e.second << "}\n";
                chip.write_address(uint8_t(e.first));
                chip.write_data(uint8_t(e.second));
            }
            else
            {
                uint8_t value = chip.read_status();
                std::cerr << "{\"type\":\"read_status\",\"t\":" << time
                          << ",\"value\":" << unsigned(value) << ",\"mask\":"
                          << e.first << ",\"expected\":" << e.second << "}\n";
            }
        }
        ymfm::ym2203::output_data sample;
        chip.generate(&sample, 1);
        write_sample(sample);
    }
    // Output covers [0,duration). Do not emit timer events at duration itself.
    interface.advance(duration - 1);
    std::cout.flush();
    if (!std::cout || !std::cerr)
        throw std::runtime_error("reference output write failed");
    return 0;
}

} // namespace

int main()
{
#ifdef _WIN32
    if (_setmode(_fileno(stdout), _O_BINARY) == -1
        || _setmode(_fileno(stderr), _O_BINARY) == -1)
        return 2;
#endif
    std::ios::sync_with_stdio(false);
    try
    {
        return render();
    }
    catch (std::exception const &error)
    {
        std::cerr << "reference render error: " << error.what() << '\n';
        return 1;
    }
}
