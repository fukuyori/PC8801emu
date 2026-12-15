// Verification-only MIT wrapper calling unchanged fixed ymfm.
#include "ymfm_opn.cpp"
#include <iostream>
static uint32_t sequence=0;
static void row(char kind,uint32_t index,int64_t value){std::cout<<kind<<' '<<index<<' '<<value<<'\n';}
static void set_atten(ymfm::fm_operator<ymfm::opn_registers>* op,uint16_t attenuation){
 std::vector<uint8_t> data;ymfm::ymfm_saved_state save(data,true);op->save_restore(save);
 if(data.size()!=10)throw std::runtime_error("Unexpected fixed save layout");data[4]=attenuation;data[5]=attenuation>>8;
 ymfm::ymfm_saved_state restore(data,false);op->save_restore(restore);
}
static void snapshot(ymfm::fm_engine_base<ymfm::opn_registers>& engine,uint32_t counter){
 auto op=engine.debug_operator(0);std::vector<uint8_t> data;ymfm::ymfm_saved_state save(data,true);op->save_restore(save);
 uint32_t phase=uint32_t(data[0])|(uint32_t(data[1])<<8)|(uint32_t(data[2])<<16)|(uint32_t(data[3])<<24);
 row('A',sequence,op->debug_eg_attenuation());row('S',sequence,op->debug_eg_state());row('P',sequence,phase);row('C',sequence,counter);
 row('O',sequence,op->compute_volume(op->phase(),0));
 // Explicit source-derived intermediate formulas; not private method exposure.
 row('E',sequence,std::min<uint32_t>(op->debug_eg_attenuation()+op->debug_cache().total_level,1023));
 row('Q',sequence,op->debug_eg_attenuation()>0x380);sequence++;
}
int main(){
 ymfm::ymfm_interface intf;ymfm::fm_engine_base<ymfm::opn_registers> engine(intf);engine.reset();auto op=engine.debug_operator(0);
 uint32_t index=0;
 auto config=[&](uint32_t eg,uint32_t tl){engine.write(0x40,tl);op->prepare();set_atten(op,eg);};
 for(uint32_t tl=0;tl<128;tl++){config(0,tl);for(uint32_t phase=0;phase<1024;phase++)row('R',index++,op->compute_volume(phase,0));}
 uint32_t egs[]={0,1,7,8,15,127,511,512,895,896,897,1023},tls[]={0,1,63,126,127};
 for(auto eg:egs)for(auto tl:tls){config(eg,tl);for(uint32_t phase=0;phase<1024;phase++)row('R',index++,op->compute_volume(phase,0));}
 uint32_t phases[]={0,255,256,511,512,767,768,1023};
 for(uint32_t tl=0;tl<128;tl++)for(int delta=-1;delta<=1;delta++){
  uint32_t eg=uint32_t(std::max(0,std::min(1023,1023-int(tl*8)+delta)));config(eg,tl);
  for(auto phase:phases)row('R',index++,op->compute_volume(phase,0));
 }
 uint32_t wraps[]={0,255,256,511,512,767,768,1023,1024,2047,0xffffffffu,0xffffff00u};
 config(0,0);for(auto phase:wraps)row('R',index++,op->compute_volume(phase,0));
 index=0;for(uint32_t eg=0;eg<1024;eg++)for(auto tl:tls){config(eg,tl);row('e',index++,std::min<uint32_t>(op->debug_eg_attenuation()+op->debug_cache().total_level,1023));}
 for(uint32_t eg=0;eg<1024;eg++){config(eg,0);row('q',eg,op->debug_eg_attenuation()>0x380);}
 uint32_t ars[]={0,1,10,20,29,31};
 for(auto ar:ars){
  ymfm::ymfm_interface ti;ymfm::fm_engine_base<ymfm::opn_registers> chip(ti);chip.reset();
  chip.write(0xa4,34);chip.write(0xa0,105);chip.write(0x30,1);chip.write(0x50,ar);chip.write(0x60,31);chip.write(0x70,0);chip.write(0x80,31);chip.write(0x28,16);chip.debug_operator(0)->prepare();snapshot(chip,0);
  for(uint32_t tick=1;tick<=2048;tick++){
   if(tick==128)chip.write(0x40,63);if(tick==256)chip.write(0x40,0);if(tick==384)chip.write(0x28,0);if(tick==512)chip.write(0x28,16);
   if(tick==700)chip.write(0x40,127);if(tick==800)chip.write(0x40,1);if(tick==1000)chip.write(0x30,0x62);
   if(tick==1400){chip.write(0xa4,35);chip.write(0xa0,41);}
   snapshot(chip,chip.clock(7));
  }
 }
}
