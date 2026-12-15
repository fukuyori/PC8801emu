// MIT offline timer host. Fixed ymfm implements all timer/status/CSM semantics.
#include "ymfm_opn.cpp"
#include <iostream>
#include <limits>
#include <vector>
#include <stdexcept>
#include <string>
struct host:ymfm::ymfm_interface{
 int64_t now=0,due[2]={-1,-1};unsigned irq=0;bool emit_edges=false;
 void advance(int64_t target){
  if(target<now)throw std::runtime_error("backwards time");
  for(;;){unsigned t=due[0]<0?1:(due[1]<0||due[0]<=due[1]?0:1);int64_t d=due[t];
   if(d<0||d>target)break;now=d;due[t]=-1;m_engine->engine_timer_expired(t);
  }now=target;
 }
 void ymfm_set_timer(uint32_t t,int32_t duration)override{
  if(t>1||duration==0)throw std::runtime_error("invalid timer callback");
  if(duration<0)due[t]=-1;
  else{if(now>std::numeric_limits<int64_t>::max()-duration)throw std::runtime_error("reference overflow");due[t]=now+duration;}
 }
 void ymfm_update_irq(bool value)override{irq=value?1:0;if(emit_edges)std::cout<<"E "<<now<<' '<<irq<<'\n';}
};
struct probe:ymfm::fm_engine_base<ymfm::opn_registers>{
 probe(host& h):fm_engine_base(h){}
 void external_ticks(uint64_t value){m_total_clocks=uint8_t(value);}
 unsigned running(unsigned n)const{return m_timer_running[n];}
 unsigned modified()const{return m_modified_channels;}
 unsigned counter()const{return m_env_counter;}
 unsigned prepare_count()const{return m_prepare_count;}
 unsigned total_ticks_low8()const{return m_total_clocks;}
};
int main(int argc,char**argv){
 if(argc==2&&std::string(argv[1])=="--help"){
  std::cout<<"Usage: timer [--edges] < input.txt\nInput: count then now W|A|S|R argument byte total-fm-ticks rows.\nDefault: 41 integer state columns per command; --edges: E clock line.\n";return 0;
 }
 if(argc>2||(argc==2&&std::string(argv[1])!="--edges"))return 2;
 bool edges=argc==2;
 uint64_t count;if(!(std::cin>>count)||count>300000)return 2;
 host h;h.emit_edges=edges;probe e(h);e.reset();uint64_t last_ticks=0;
 for(uint64_t n=0;n<count;n++){
  int64_t now;char op;unsigned a,b;uint64_t ticks;
  if(!(std::cin>>now>>op>>a>>b>>ticks)||now<0||a>255||b>255)return 2;
  h.advance(now);
  if(op=='W'){e.external_ticks(ticks);e.write(a,b);last_ticks=ticks;}
  else if(op=='S')e.set_clock_prescale(a);
  else if(op=='R')e.reset();
  else if(op!='A')return 2;
  if(edges)continue;
  std::cout<<h.now<<' '<<unsigned(e.status())<<' '<<h.irq<<' '<<e.clock_prescale()<<' '<<h.due[0]<<' '<<h.due[1]<<' '<<e.running(0)<<' '<<e.running(1)<<' '<<last_ticks;
  for(unsigned r=36;r<40;r++)std::cout<<' '<<unsigned(e.regs().read(r));
  std::cout<<' '<<e.modified();
  for(unsigned ch=0;ch<3;ch++)for(unsigned slot=0;slot<4;slot++){
   const unsigned map[]={0,6,3,9};auto o=e.debug_operator(map[slot]+ch);std::vector<uint8_t>d;ymfm::ymfm_saved_state s(d,true);o->save_restore(s);if(d.size()!=10)return 3;
   std::cout<<' '<<((d[9]>>2)&1);
  }
  for(unsigned ch=0;ch<3;ch++)for(unsigned slot=0;slot<4;slot++){
   const unsigned map[]={0,6,3,9};auto o=e.debug_operator(map[slot]+ch);std::vector<uint8_t>d;ymfm::ymfm_saved_state s(d,true);o->save_restore(s);std::cout<<' '<<(d[9]&1);
  }
  std::cout<<' '<<e.counter()<<' '<<e.prepare_count()<<' '<<e.total_ticks_low8()<<'\n';
 }
 std::string extra;if(std::cin>>extra)return 2;
}
