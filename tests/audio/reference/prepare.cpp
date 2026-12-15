// MIT offline wrapper. Unchanged fixed ymfm executes all engine operations.
#include "ymfm_opn.cpp"
#include <iostream>
struct probe : ymfm::fm_engine_base<ymfm::opn_registers> {
 using base=ymfm::fm_engine_base<ymfm::opn_registers>;
 probe(ymfm::ymfm_interface& i):base(i){}
 uint32_t count()const{return m_prepare_count;}
 uint32_t dirty()const{return m_modified_channels;}
 uint32_t eg()const{return m_env_counter;}
};
int main(){
 ymfm::ymfm_interface i;probe e(i);e.reset();
 for(unsigned t=0;t<12000;t++){
  if(t<256)e.write(t,0);
  if(t==300){e.write(0x30,1);e.write(0x50,31);e.write(0xa4,34);e.write(0xa0,105);e.write(0x28,16);}
  if(t==1000||t==8500)e.reset();
  if(t==1500)e.debug_operator(0)->keyonoff(1,ymfm::KEYON_NORMAL);
  if(t==6000)e.debug_operator(0)->keyonoff(0,ymfm::KEYON_NORMAL);
  if(t==7200)e.write(0xaf,99);
  e.clock(7);
  std::cout<<t<<' '<<e.eg()<<' '<<e.count()<<' '<<e.dirty();
  for(unsigned ch=0;ch<3;ch++)for(unsigned slot=0;slot<4;slot++){
   const unsigned map[]={0,6,3,9};auto o=e.debug_operator(map[slot]+ch);
   std::vector<uint8_t>d;ymfm::ymfm_saved_state save(d,true);o->save_restore(save);
   if(d.size()!=10)return 3;
   std::cout<<' '<<o->debug_eg_attenuation()<<' '<<o->debug_eg_state()<<' '<<unsigned(d[8])<<' '<<o->phase();
  }
  std::cout<<'\n';
 }
}
