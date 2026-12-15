// Offline-only MIT wrapper; routing is computed by the unchanged fixed ymfm.
#include "ymfm_opn.cpp"
#include <iostream>
#include <array>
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
static int native_synthetic(){
 uint32_t duration,count;if(!(std::cin>>duration>>count)||duration==0||duration>40000000||duration%4||count>10000)throw std::runtime_error("Invalid native input header");
 struct event{uint32_t time,reg,value;};std::vector<event> events;uint32_t previous=0;
 for(uint32_t n=0;n<count;n++){event e;if(!(std::cin>>e.time>>e.reg>>e.value)||e.time<previous||e.time>=duration||e.time%4||e.reg>255||e.value>255)throw std::runtime_error("Invalid native event");events.push_back(e);previous=e.time;}
 std::string extra;if(std::cin>>extra)throw std::runtime_error("Trailing native input");
 ymfm::ymfm_interface intf;ymfm::ym2203 chip(intf);chip.set_fidelity(ymfm::OPN_FIDELITY_MAX);chip.reset();if(chip.sample_rate(3993600)!=998400)throw std::runtime_error("Native rate mismatch");
 uint32_t next=0;for(uint32_t time=0;time<duration;time+=4){while(next<events.size()&&events[next].time==time){chip.write_address(events[next].reg);chip.write_data(events[next].value);next++;}ymfm::ym2203::output_data sample;chip.generate(&sample,1);if(sample.data[1]||sample.data[2]||sample.data[3])throw std::runtime_error("Unexpected native SSG output");row('N',time,sample.data[0]);}return 0;
}
int main(int argc,char** argv){
 if(argc==2&&std::string(argv[1])=="--native")return native_synthetic();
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

 // 2486: feedback fields are read through the unchanged public save API.
 auto sethistory=[](ymfm::fm_channel<ymfm::opn_registers>* channel,int older,int newer,int in){
  std::vector<uint8_t> data;ymfm::ymfm_saved_state save(data,true);channel->save_restore(save);
  if(data.size()!=6)throw std::runtime_error("Unexpected fixed channel save layout");int values[]={older,newer,in};
  for(int i=0;i<3;i++){data[i*2]=values[i];data[i*2+1]=values[i]>>8;}ymfm::ymfm_saved_state restore(data,false);channel->save_restore(restore);
 };
 auto history=[](ymfm::fm_channel<ymfm::opn_registers>* channel){std::vector<uint8_t> data;ymfm::ymfm_saved_state save(data,true);channel->save_restore(save);if(data.size()!=6)throw std::runtime_error("Bad channel state length");std::array<int,3> result;for(int i=0;i<3;i++){int value=data[i*2]|(int(data[i*2+1])<<8);result[i]=value>=32768?value-65536:value;}return result;};
 {
  ymfm::ymfm_interface fi;ymfm::fm_engine_base<ymfm::opn_registers> feedback(fi);feedback.reset();
  int histories[][3]={{0,0,0},{8168,8168,-25},{-8168,-8167,25},{-25,8168,-8168}};
  for(uint32_t ch=0;ch<3;ch++)for(uint32_t algorithm=0;algorithm<8;algorithm++)for(uint32_t fb=0;fb<8;fb++)for(auto& h:histories){
   feedback.write(0xb0+ch,algorithm|(fb<<3));
   for(uint32_t slot=0;slot<4;slot++){feedback.write(0x40+offsets[slot]+ch,slot*8);feedback.debug_operator(physical(slot,ch))->prepare();}
   for(uint32_t n=0;n<32;n++){
    uint32_t phase=n*32,phases[]={phase+ch*17,phase*3+37+ch*47,phase*5+253+ch*73,phase*7+511+ch*97};
    for(uint32_t slot=0;slot<4;slot++)inject(feedback.debug_operator(physical(slot,ch)),(phases[slot]<<10)|(slot*257),slot*7);
    sethistory(feedback.debug_channel(ch),h[0],h[1],h[2]);uint32_t shifts[]={0,1,7},clips[]={0,1,32767};
    for(auto shift:shifts)for(auto clip:clips){ymfm::fm_engine_base<ymfm::opn_registers>::output_data out;out.clear();feedback.debug_channel(ch)->output_4op(out,shift,clip);row('F',index++,out.data[0]);}
   }
  }
 }
 {
  ymfm::ymfm_interface fi;ymfm::fm_engine_base<ymfm::opn_registers> chip(fi);chip.reset();uint32_t freq[]={8809,9001,9213};
  for(uint32_t ch=0;ch<3;ch++){
   chip.write(0xa4+ch,freq[ch]>>8);chip.write(0xa0+ch,freq[ch]&255);chip.write(0xb0+ch,ch*3);
   for(uint32_t slot=0;slot<4;slot++){auto off=offsets[slot]+ch;chip.write(0x30+off,slot+1);chip.write(0x40+off,slot*8);chip.write(0x50+off,31);chip.write(0x60+off,0);chip.write(0x70+off,0);chip.write(0x80+off,15);}chip.write(0x28,240|ch);
  }
  uint32_t seq=0;
  for(uint32_t tick=0;tick<8192;tick++){
   if(tick%512==0)for(uint32_t ch=0;ch<3;ch++){uint32_t fb=(tick/512+ch)%8,alg=(tick/512+ch*2)%8;chip.write(0xb0+ch,alg|(fb<<3));}
   if(tick==1024){chip.write(0xa4,35);chip.write(0xa0,41);chip.write(0x31,0x21);chip.write(0x3a,0x63);}
   if(tick==2048)for(uint32_t ch=0;ch<3;ch++)chip.write(0x28,ch);
   if(tick==4096)for(uint32_t ch=0;ch<3;ch++)chip.write(0x28,240|ch);
   if(tick==5120){chip.write(0x30,0);chip.write(0x38,2);}
   if(tick==6144)for(uint32_t ch=0;ch<3;ch++)chip.write(0x28,ch);
   if(tick==6176)for(uint32_t ch=0;ch<3;ch++){chip.write(0x50+ch,20);chip.write(0x28,240|ch);}
   uint32_t counter=chip.clock(7);
   for(uint32_t ch=0;ch<3;ch++){
    auto before=history(chip.debug_channel(ch));ymfm::fm_engine_base<ymfm::opn_registers>::output_data out;out.clear();chip.debug_channel(ch)->output_4op(out,0,32767);auto after=history(chip.debug_channel(ch));
    row('H',seq,before[0]);row('J',seq,before[1]);row('I',seq,before[2]);row('V',seq,out.data[0]);row('K',seq,after[2]);row('C',seq,counter);
    for(uint32_t slot=0;slot<4;slot++){auto op=chip.debug_operator(physical(slot,ch));row('A',seq*4+slot,op->debug_eg_attenuation());row('S',seq*4+slot,op->debug_eg_state());row('P',seq*4+slot,op->phase());}seq++;
   }
  }
 }

 // 2588: channel3 normal/special mode writes and normal KEY boundaries.
 uint32_t c3seq=0;
 for(uint32_t algorithm=0;algorithm<8;algorithm++){
  ymfm::ymfm_interface ci;ymfm::fm_engine_base<ymfm::opn_registers> chip(ci);chip.reset();
  uint32_t packed[]={6761,11049,15357,2427},low[]={0xa9,0xaa,0xa8,0xa2},parameters[]={1,0x32,0x63,0x74};
  for(uint32_t slot=0;slot<4;slot++){chip.write(low[slot]|4,packed[slot]>>8);chip.write(low[slot],packed[slot]&255);uint32_t off=offsets[slot]+2;chip.write(0x30+off,parameters[slot]);chip.write(0x40+off,slot*8);chip.write(0x50+off,223);chip.write(0x60+off,0);chip.write(0x70+off,0);chip.write(0x80+off,15);}
  chip.write(0xb2,algorithm);chip.write(0x28,242);
  for(uint32_t tick=0;tick<2048;tick++){
   if(tick==128||tick==512||tick==1280)chip.write(0x27,0x40);if(tick==256||tick==1024)chip.write(0x27,0xc0);if(tick==384||tick==768||tick==1536)chip.write(0x27,0);
   if(tick==576)chip.write(0xad,63);if(tick==577)chip.write(0xaa,34);if(tick==640)chip.write(0xa4,17);if(tick==641)chip.write(0xa2,65);
   if(tick==896)chip.write(0x28,178);if(tick==1024)chip.write(0xb2,56|algorithm);if(tick==1152)chip.write(0x28,242);if(tick==1664)chip.write(0x28,2);
   uint32_t counter=chip.clock(7);auto before=history(chip.debug_channel(2));ymfm::fm_engine_base<ymfm::opn_registers>::output_data out;out.clear();chip.debug_channel(2)->output_4op(out,0,32767);auto after=history(chip.debug_channel(2));
   row('D',c3seq,out.data[0]);row('M',c3seq,chip.regs().read(0x27));row('C',c3seq,counter);row('H',c3seq,before[0]);row('J',c3seq,before[1]);row('I',c3seq,before[2]);row('K',c3seq,after[2]);
   for(uint32_t slot=0;slot<4;slot++){
    auto op=chip.debug_operator(physical(slot,2));ymfm::opdata_cache cache;chip.regs().cache_operator_data(2,offsets[slot]+2,cache);std::vector<uint8_t> data;ymfm::ymfm_saved_state save(data,true);op->save_restore(save);if(data.size()!=10)throw std::runtime_error("Bad CH3 operator save length");uint32_t rawphase=uint32_t(data[0])|(uint32_t(data[1])<<8)|(uint32_t(data[2])<<16)|(uint32_t(data[3])<<24);
    row('B',c3seq*4+slot,cache.block_freq);row('R',c3seq*4+slot,cache.phase_step);row('A',c3seq*4+slot,op->debug_eg_attenuation());row('S',c3seq*4+slot,op->debug_eg_state());row('P',c3seq*4+slot,rawphase);row('L',c3seq*4+slot,data[8]);row('V',c3seq*4+slot,data[9]&1);
   }c3seq++;
  }
 }

}
