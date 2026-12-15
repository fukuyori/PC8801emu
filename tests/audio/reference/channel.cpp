// Offline-only MIT wrapper; routing is computed by the unchanged fixed ymfm.
#include "ymfm_opn.cpp"
#include <iostream>
static uint32_t index=0;
static void row(char kind,uint32_t input,int64_t value){std::cout<<kind<<' '<<input<<' '<<value<<'\n';}
static uint32_t physical(uint32_t slot,uint32_t ch=0){static uint32_t map[]={0,6,3,9};return map[slot]+ch;}
static void inject(ymfm::fm_operator<ymfm::opn_registers>* op,uint32_t phase,uint16_t eg){
 std::vector<uint8_t> data;ymfm::ymfm_saved_state save(data,true);op->save_restore(save);
 if(data.size()!=10)throw std::runtime_error("Unexpected fixed operator save layout");
 for(uint32_t n=0;n<4;n++)data[n]=phase>>(8*n);data[4]=eg;data[5]=eg>>8;
 ymfm::ymfm_saved_state restore(data,false);op->save_restore(restore);
}
static void all_outputs(ymfm::fm_engine_base<ymfm::opn_registers>& engine){
 uint32_t shifts[]={0,1,2,7,15,31},clips[]={0,1,32767};
 for(auto shift:shifts)for(auto clip:clips){ymfm::fm_engine_base<ymfm::opn_registers>::output_data out;out.clear();engine.debug_channel(0)->output_4op(out,shift,clip);row('R',index++,out.data[0]);}
}
int main(){
 ymfm::ymfm_interface intf;ymfm::fm_engine_base<ymfm::opn_registers> engine(intf);engine.reset();
 uint32_t offsets[]={0,8,4,12};uint32_t egs[3][4]={{0,0,0,0},{0,7,127,511},{0,0,897,0}};
 uint32_t tls[3][4]={{0,0,0,0},{32,24,16,0},{0,1,0,16}};
 for(uint32_t algorithm=0;algorithm<4;algorithm++)for(uint32_t patch=0;patch<3;patch++){
  engine.write(0xb0,algorithm);
  for(uint32_t slot=0;slot<4;slot++){engine.write(0x40+offsets[slot],tls[patch][slot]);engine.debug_operator(physical(slot))->prepare();}
  for(uint32_t phase=0;phase<1024;phase++){
   uint32_t phases[]={phase,phase*3+37,phase*5+253,phase*7+511};
   for(uint32_t slot=0;slot<4;slot++)inject(engine.debug_operator(physical(slot)),(phases[slot]<<10)|(slot*257),egs[patch][slot]);
   all_outputs(engine);
  }
 }
 uint32_t boundaries[][4]={{0,0,767,0},{767,0,767,0},{1023,1023,1023,1023},{0x3fffff,0,0x3fffff,0},{0,767,767,0},{256,512,768,0}};
 for(uint32_t algorithm=0;algorithm<4;algorithm++){
  engine.write(0xb0,algorithm);
  for(uint32_t slot=0;slot<4;slot++){engine.write(0x40+offsets[slot],0);engine.debug_operator(physical(slot))->prepare();}
  for(auto& phases:boundaries){for(uint32_t slot=0;slot<4;slot++)inject(engine.debug_operator(physical(slot)),(phases[slot]<<10)|(slot*257),0);all_outputs(engine);}
 }
 // Real clock/EG/phase connections with algorithm changes and nontrivial signed modulation.
 uint32_t sequence=0;
 for(uint32_t algorithm=0;algorithm<4;algorithm++){
  ymfm::ymfm_interface ti;ymfm::fm_engine_base<ymfm::opn_registers> chip(ti);chip.reset();chip.write(0xa4,34);chip.write(0xa0,105);chip.write(0xb0,algorithm);
  for(uint32_t slot=0;slot<4;slot++){uint32_t off=offsets[slot];chip.write(0x30+off,slot+1);chip.write(0x40+off,slot*8);chip.write(0x50+off,31);chip.write(0x60+off,slot*7);chip.write(0x70+off,slot*3);chip.write(0x80+off,31);}
  chip.write(0x28,240);
  for(uint32_t tick=0;tick<4096;tick++){
   if(tick==768)chip.write(0x28,0);if(tick==1024)chip.write(0x28,240);if(tick==2048)chip.write(0xb0,(algorithm+1)%4);
   if(tick==3072){chip.write(0xa4,35);chip.write(0xa0,41);}
   uint32_t counter=chip.clock(7);ymfm::fm_engine_base<ymfm::opn_registers>::output_data out;out.clear();chip.debug_channel(0)->output_4op(out,0,32767);row('T',sequence,out.data[0]);row('C',sequence,counter);
   for(uint32_t slot=0;slot<4;slot++){auto op=chip.debug_operator(physical(slot));row('A',sequence*4+slot,op->debug_eg_attenuation());row('S',sequence*4+slot,op->debug_eg_state());row('P',sequence*4+slot,op->phase());}sequence++;
  }
 }
 // 2485 additions are appended after the original 450992 rows.
 {
  ymfm::ymfm_interface ei;ymfm::fm_engine_base<ymfm::opn_registers> extended(ei);extended.reset();
  for(uint32_t ch=0;ch<3;ch++)for(uint32_t algorithm=0;algorithm<8;algorithm++)for(uint32_t patch=0;patch<3;patch++){
   extended.write(0xb0+ch,algorithm);
   for(uint32_t slot=0;slot<4;slot++){extended.write(0x40+offsets[slot]+ch,tls[patch][slot]);extended.debug_operator(physical(slot,ch))->prepare();}
   uint32_t count=ch==0?1024:256;
   for(uint32_t n=0;n<count;n++){
    uint32_t phase=n*(ch==0?1:4),phases[]={phase+ch*17,phase*3+37+ch*47,phase*5+253+ch*73,phase*7+511+ch*97};
    for(uint32_t slot=0;slot<4;slot++)inject(extended.debug_operator(physical(slot,ch)),(phases[slot]<<10)|((ch*4+slot)*73),egs[patch][slot]);
    uint32_t shifts[]={0,1,2,7,15,31},clips[]={0,1,32767};
    for(auto shift:shifts)for(auto clip:clips){ymfm::fm_engine_base<ymfm::opn_registers>::output_data out;out.clear();extended.debug_channel(ch)->output_4op(out,shift,clip);row('R',index++,out.data[0]);}
   }
  }
  for(uint32_t ch=0;ch<3;ch++)for(uint32_t algorithm=0;algorithm<8;algorithm++){
   extended.write(0xb0+ch,algorithm);
   for(uint32_t slot=0;slot<4;slot++){extended.write(0x40+offsets[slot]+ch,0);extended.debug_operator(physical(slot,ch))->prepare();}
   for(auto& phases:boundaries){
    for(uint32_t slot=0;slot<4;slot++)inject(extended.debug_operator(physical(slot,ch)),(phases[slot]<<10)|(slot*257),0);
    uint32_t shifts[]={0,1,2,7,15,31},clips[]={0,1,32767};
    for(auto shift:shifts)for(auto clip:clips){ymfm::fm_engine_base<ymfm::opn_registers>::output_data out;out.clear();extended.debug_channel(ch)->output_4op(out,shift,clip);row('R',index++,out.data[0]);}
   }
  }
 }
 for(uint32_t algorithm=4;algorithm<8;algorithm++){
  ymfm::ymfm_interface ti;ymfm::fm_engine_base<ymfm::opn_registers> chip(ti);chip.reset();chip.write(0xa4,34);chip.write(0xa0,105);chip.write(0xb0,algorithm);
  for(uint32_t slot=0;slot<4;slot++){uint32_t off=offsets[slot];chip.write(0x30+off,slot+1);chip.write(0x40+off,slot*8);chip.write(0x50+off,31);chip.write(0x60+off,slot*7);chip.write(0x70+off,slot*3);chip.write(0x80+off,31);}
  chip.write(0x28,240);
  for(uint32_t tick=0;tick<4096;tick++){
   if(tick==768)chip.write(0x28,0);if(tick==1024)chip.write(0x28,240);if(tick==2048)chip.write(0xb0,(algorithm+1)%8);
   if(tick==3072){chip.write(0xa4,35);chip.write(0xa0,41);}
   uint32_t counter=chip.clock(7);ymfm::fm_engine_base<ymfm::opn_registers>::output_data out;out.clear();chip.debug_channel(0)->output_4op(out,0,32767);row('T',sequence,out.data[0]);row('C',sequence,counter);
   for(uint32_t slot=0;slot<4;slot++){auto op=chip.debug_operator(physical(slot));row('A',sequence*4+slot,op->debug_eg_attenuation());row('S',sequence*4+slot,op->debug_eg_state());row('P',sequence*4+slot,op->phase());}sequence++;
  }
 }

 uint32_t clipindex=0;int values[]={-40000,-32769,-32768,-32767,-3,-2,-1,0,1,2,3,32766,32767,32768,40000};
 for(int clip:{0,1,32767})for(int value:values)row('B',clipindex++,ymfm::clamp(value,-clip-1,clip));

}
