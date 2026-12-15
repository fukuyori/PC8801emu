// Verification-only MIT wrapper. Fixed, unmodified ymfm is included directly.
// Uses public save_restore; no private/protected access overrides.
#include "ymfm_opn.cpp"
#include <iostream>
#include <stdexcept>
#include <vector>
struct Host : ymfm::ymfm_interface {
    uint64_t now=100, busy=0;
    void ymfm_set_busy_end(uint32_t clocks) override { busy=now+clocks; }
    bool ymfm_is_busy() override { return now<busy; }
    uint8_t ymfm_external_read(ymfm::access_class, uint32_t) override { return 255; }
};
static uint32_t u32(const std::vector<uint8_t>& b,size_t p) {
    return uint32_t(b.at(p))|(uint32_t(b.at(p+1))<<8)|(uint32_t(b.at(p+2))<<16)|(uint32_t(b.at(p+3))<<24);
}
static void put(std::vector<uint8_t>& b,size_t p,uint32_t v,size_t n) {
    for(size_t i=0;i<n;i++) b.at(p+i)=uint8_t(v>>(8*i));
}
template<class Device> static std::vector<uint8_t> save(Device& dev) {
    std::vector<uint8_t> b; ymfm::ymfm_saved_state s(b,true); dev.save_restore(s); return b;
}
static void row(char tag,uint32_t i,int64_t value) { std::cout<<tag<<' '<<i<<' '<<value<<'\n'; }
int main() {
  try {
    const uint32_t counters[]={0,1,2,0x12345678,0xffffffff}; uint32_t sequence=0;
    for(uint32_t prescale:{6u,3u,2u}) for(uint32_t counter:counters) {
      Host host; ymfm::ym2203 chip(host); chip.reset();
      chip.write_address(prescale==2?0x2f:0x2d); if(prescale==3) chip.write_address(0x2e);
      chip.write_address(7); chip.write_data(0xc0);
      chip.write_address(0xe); chip.write_data(0xa5); chip.write_address(0x30); chip.write_data(0x37);
      chip.write_address(0xe);
      auto before=save(chip);
      // Fixed public save layout: address1 + last-FM4 + engine405 + SSG56 + resampler16.
      if(before.size()!=482 || before[0]!=0xe || before[10]!=prescale)
          throw std::runtime_error("Unexpected fixed YM2203 save layout");
      put(before,1,0x87654321,4); put(before,5,counter,4);
      before[11]=1; before[15]=0x5a; // engine IRQ mask/total-clocks are retained too.
      for(uint32_t r=0;r<256;r++) before[16+r]=uint8_t(r^0x5a);
      for(uint32_t c=0;c<3;c++) for(uint32_t f=0;f<3;f++) put(before,272+c*6+f*2,0x1234+c*16+f,2);
      for(uint32_t op=0;op<12;op++) {
          size_t p=290+op*10; put(before,p,0x12345678+op,4); put(before,p+4,123+op,2);
          before[p+6]=1;before[p+7]=1;before[p+8]=1;before[p+9]=1;
      }
      for(size_t p=466;p<482;p++) before[p]=uint8_t(p);
      ymfm::ymfm_saved_state restore(before,false); chip.save_restore(restore);
      chip.reset(); auto after=save(chip);
      if(after.size()!=482 || after[0]!=0xe || u32(after,1)!=0x87654321 || u32(after,5)!=counter
         || after[10]!=prescale || after[11]!=1 || after[15]!=0x5a
         || !std::equal(after.begin()+466,after.end(),before.begin()+466))
          throw std::runtime_error("Warm retained-field mismatch");
      // Independently confirm engine/operator/channel serialization through public APIs.
      Host engine_host; ymfm::fm_engine_base<ymfm::opn_registers> engine(engine_host);
      auto engine_state=save(engine); if(engine_state.size()!=405) throw std::runtime_error("Engine save size changed");
      std::copy(after.begin()+5,after.begin()+410,engine_state.begin());
      ymfm::ymfm_saved_state restore_engine(engine_state,false); engine.save_restore(restore_engine);
      row('A',sequence,after[0]); row('P',sequence,after[10]); row('E',sequence,u32(after,5));
      row('N',sequence,host.now);row('B',sequence,host.busy);row('S',sequence,chip.read_status());
      row('R',sequence,chip.read_data());row('F',sequence,engine.sample_rate(144));row('G',sequence,chip.ssg_effective_clock(144));
      host.now=host.busy;row('Z',sequence,chip.read_status());
      for(uint32_t r=0;r<16;r++) row('I',sequence*16+r,after[410+r]);
      for(uint32_t r=0;r<256;r++) row('D',sequence*256+r,after[16+r]);
      for(uint32_t ch=0;ch<3;ch++) {
          auto state=save(*engine.debug_channel(ch));
          if(state.size()!=6) throw std::runtime_error("Channel save size changed");
          for(uint32_t f=0;f<3;f++) row('H',sequence*9+ch*3+f,int16_t(state[f*2]|(state[f*2+1]<<8)));
      }
      const uint32_t mapping[]={0,6,3,9};
      for(uint32_t ch=0;ch<3;ch++) for(uint32_t slot=0;slot<4;slot++) {
          auto state=save(*engine.debug_operator(mapping[slot]+ch));
          if(state.size()!=10) throw std::runtime_error("Operator save size changed");
          uint32_t index=sequence*72+(ch*4+slot)*6;
          row('O',index,u32(state,0));row('O',index+1,state[4]|(state[5]<<8));
          for(uint32_t f=0;f<4;f++) row('O',index+2+f,state[6+f]);
      }
      sequence++;
    }
    std::cout<<"OPN oracle complete\n";
    return 0;
  } catch(const std::exception& e) { std::cerr<<e.what()<<'\n';return 1; }
}
