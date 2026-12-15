// MIT offline wrapper; unchanged fixed ymfm performs all SSG operations.
#include "ymfm_ssg.h"
#include <iostream>
#include <stdexcept>

static uint32_t word(std::vector<uint8_t> const &d, unsigned n) {
    return uint32_t(d[n]) | uint32_t(d[n+1])<<8 | uint32_t(d[n+2])<<16 | uint32_t(d[n+3])<<24;
}
int main() {
    ymfm::ymfm_interface host;
    ymfm::ssg_engine engine(host);
    for (unsigned shape=0;shape<16;shape++) {
        auto setup=[&]() { engine.reset(); engine.write(7,63); engine.write(11,3); engine.write(13,shape);
            for(unsigned ch=0;ch<3;ch++)engine.write(8+ch,16); };
        setup();
        for(unsigned t=0;t<2048;t++) {
            if(t==55)engine.write(13,shape); // Same-value shape write still retriggers.
            if(t==143)engine.write(13,shape|0xf0);
            if(t==256)engine.write(11,0);
            if(t==320)engine.write(9,15);
            if(t==352)engine.write(10,0);
            if(t==384){engine.write(9,16);engine.write(10,16);}
            if(t==512){engine.write(11,255);engine.write(12,255);}
            if(t==1024){engine.write(11,1);engine.write(12,0);}
            if(t==1500)setup();
            engine.clock();
            ymfm::ssg_engine::output_data output;
            engine.output(output);
            std::vector<uint8_t> d; ymfm::ymfm_saved_state save(d,true); engine.save_restore(save);
            // Public serialization order: 16 regs, 3 u32 tone counts, 3 u32
            // tone states, envelope count/state, noise count/state = 56 bytes.
            if(d.size()!=56)throw std::runtime_error("SSG save format changed");
            std::cout<<shape<<' '<<t<<' '<<word(d,40)<<' '<<word(d,44);
            for(unsigned ch=0;ch<3;ch++)std::cout<<' '<<output.data[ch];
            std::cout<<'\n';
        }
    }
}
