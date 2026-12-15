// Offline-only wrapper; project MIT. Calls the unchanged fixed ymfm registers.
#include "ymfm_opn.h"
#include "ymfm_opn.cpp" // expose template definitions in this verification-only TU
#include <iostream>
static void row(char kind, uint32_t input, int64_t value) { std::cout << kind << ' ' << input << ' ' << value << '\n'; }
int main() {
    ymfm::opn_registers regs;
    regs.reset();
    uint32_t ch=0,mask=0;
    auto write=[&](uint32_t address,uint32_t value) { regs.write(address,value,ch,mask); };
    auto step=[&](uint32_t packed,uint32_t dt,uint32_t multiple) {
        write(0xa4,packed>>8); write(0xa0,packed&255); write(0x30,(dt<<4)|multiple);
        ymfm::opdata_cache cache; regs.cache_operator_data(0,0,cache); return cache.phase_step;
    };
    for(uint32_t k=0;k<32;k++) for(uint32_t dt=0;dt<8;dt++) row('D',k*8+dt,ymfm::detune_adjustment(dt,k));
    for(uint32_t p=0;p<16384;p++) row('K',p,(((p>>10)&15)<<1)|((0xfe80>>((p>>7)&15))&1));
    for(uint32_t p=0;p<16384;p++) for(uint32_t dt=0;dt<8;dt++) row('S',p*8+dt,step(p,dt,1));
    uint32_t boundary[]={0,1,2,127,128,255,256,511,512,617,809,1021,1023,1024,1535,2046,2047};
    uint32_t index=0;
    for(uint32_t block=0;block<8;block++) for(auto f:boundary) for(uint32_t dt=0;dt<8;dt++) for(uint32_t mul=0;mul<16;mul++)
        row('M',index++,step((block<<11)|f,dt,mul));
    regs.reset();
    uint32_t freq[]={8809,9001,9213,8571};
    uint32_t low[]={0xa9,0xaa,0xa8,0xa2}, offsets[]={2,10,6,14};
    for(int slot=0;slot<4;slot++) { write(low[slot]|4,freq[slot]>>8); write(low[slot],freq[slot]&255); write(0x30+offsets[slot],1); }
    write(0x27,0x40);
    for(int slot=0;slot<4;slot++) { ymfm::opdata_cache cache; regs.cache_operator_data(2,offsets[slot],cache); row('C',slot,cache.phase_step); }
    uint32_t starts[]={0,1,1048575,4294967295u,4294967290u};
    regs.reset(); uint32_t increment=step(8809,0,1); index=0;
    for(auto start:starts) { uint32_t phase=start; for(int i=0;i<4096;i++) { phase+=increment; row('T',index++,phase); } }
}
