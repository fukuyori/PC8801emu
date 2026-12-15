// PC8801emu offline audio-reference smoke test; MIT licensed project code.
// ymfm remains under the BSD-3-Clause license in vendor/ymfm/LICENSE.
#include "ymfm_opn.h"

#include <array>
#include <cstdint>
#include <iostream>

namespace {

constexpr uint32_t clock_hz = 3993600;
using block = std::array<ymfm::ym2203::output_data, 4096>;

void write(ymfm::ym2203 &chip, uint8_t reg, uint8_t value)
{
    chip.write_address(reg);
    chip.write_data(value);
}

bool reset_and_ssg()
{
    // These tests do not enable timers or inspect BUSY. Their host callbacks
    // are intentionally not implemented here; the event runner must add them.
    ymfm::ymfm_interface interface;
    ymfm::ym2203 chip(interface);
    chip.set_fidelity(ymfm::OPN_FIDELITY_MAX);
    chip.reset();
    if (chip.sample_rate(clock_hz) != clock_hz / 4)
        return false;

    block samples;
    chip.generate(samples.data(), 64);
    for (size_t n = 0; n < 64; ++n)
        for (int output = 0; output < ymfm::ym2203::OUTPUTS; ++output)
            if (samples[n].data[output] != 0)
                return false;

    write(chip, 0x00, 32);
    write(chip, 0x01, 0);
    write(chip, 0x07, 0x3e);
    write(chip, 0x08, 15);
    chip.generate(samples.data(), static_cast<uint32_t>(samples.size()));
    bool saw_low = false;
    bool saw_high = false;
    for (auto const &sample : samples)
    {
        if (sample.data[0] != 0 || sample.data[2] != 0 || sample.data[3] != 0)
            return false;
        saw_low |= sample.data[1] == 0;
        saw_high |= sample.data[1] == 16382;
        if (sample.data[1] != 0 && sample.data[1] != 16382)
            return false;
    }
    return saw_low && saw_high;
}

bool fm_tone()
{
    ymfm::ymfm_interface interface;
    ymfm::ym2203 chip(interface);
    chip.set_fidelity(ymfm::OPN_FIDELITY_MAX);
    chip.reset();
    // Algorithm 7 routes logical operator 1 directly to the output.
    write(chip, 0x30, 1);
    write(chip, 0x40, 0);
    write(chip, 0x50, 31);
    write(chip, 0x60, 0);
    write(chip, 0x70, 0);
    write(chip, 0x80, 15);
    write(chip, 0x90, 0);
    write(chip, 0xa4, 0x22);
    write(chip, 0xa0, 0x69);
    write(chip, 0xb0, 7);
    write(chip, 0x28, 0x10);
    block samples;
    chip.generate(samples.data(), static_cast<uint32_t>(samples.size()));
    bool saw_signal = false;
    for (auto const &sample : samples)
    {
        saw_signal |= sample.data[0] != 0;
        if (sample.data[1] != 0 || sample.data[2] != 0 || sample.data[3] != 0)
            return false;
    }
    return saw_signal;
}

} // namespace

int main()
{
    if (!reset_and_ssg() || !fm_tone())
    {
        std::cerr << "ymfm reference smoke test failed\n";
        return 1;
    }
    std::cout << "{\"reset_silent\":true,\"ssg_tone\":true,\"fm_tone\":true,\"sample_rate\":998400}\n";
    return 0;
}
