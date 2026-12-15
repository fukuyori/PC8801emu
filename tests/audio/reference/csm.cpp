// MIT offline wrapper; callbacks, clock, output and key transitions run unchanged ymfm.
#include "ymfm_opn.cpp"
#include <iostream>
#include <vector>
#include <string>
struct host : ymfm::ymfm_interface {void expire(unsigned t){m_engine->engine_timer_expired(t);}};
struct probe : ymfm::fm_engine_base<ymfm::opn_registers> {
 probe(host& i):fm_engine_base(i){}
 unsigned count()const{return m_prepare_count;} unsigned dirty()const{return m_modified_channels;}
 unsigned counter()const{return m_env_counter;}
};
struct event{unsigned time,type,a,b;};
static std::vector<uint8_t> saved(ymfm::fm_operator<ymfm::opn_registers>* op){
 std::vector<uint8_t>d;ymfm::ymfm_saved_state s(d,true);op->save_restore(s);if(d.size()!=10)throw std::runtime_error("operator layout");return d;
}
static unsigned phys(unsigned ch,unsigned slot){const unsigned map[]={0,6,3,9};return map[slot]+ch;}
int main(int argc,char**argv){
 bool native=argc==2&&std::string(argv[1])=="--native";unsigned duration,count;
 if(!(std::cin>>duration>>count)||duration%72||duration>1000000||count>1000)return 2;
 std::vector<event>ev;unsigned prev=0;
 for(unsigned n=0;n<count;n++){event x;if(!(std::cin>>x.time>>x.type>>x.a>>x.b)||x.time<prev||x.time>=duration||x.time%72||x.type>2||x.a>255||x.b>255)return 2;ev.push_back(x);prev=x.time;}
 std::string extra;if(std::cin>>extra)return 2;
 host h;unsigned next=0;
 if(native){
  ymfm::ym2203 c(h);c.set_fidelity(ymfm::OPN_FIDELITY_MAX);c.reset();
  for(unsigned time=0;time<duration;time+=4){
   while(next<ev.size()&&ev[next].time==time){auto x=ev[next++];if(x.type==0){c.write_address(x.a);c.write_data(x.b);}else if(x.type==1)h.expire(x.a);else c.reset();}
   ymfm::ym2203::output_data out;c.generate(&out,1);if(out.data[1]||out.data[2]||out.data[3])return 4;
   std::cout<<time<<' '<<out.data[0]<<'\n';
  }return 0;
 }
 probe e(h);e.reset();
 for(unsigned time=0;time<duration;time+=72){
  while(next<ev.size()&&ev[next].time==time){auto x=ev[next++];if(x.type==0)e.write(x.a,x.b);else if(x.type==1)h.expire(x.a);else e.reset();}
  std::cout<<time<<' '<<e.count()<<' '<<e.dirty();
  for(unsigned ch=0;ch<3;ch++)for(unsigned slot=0;slot<4;slot++)std::cout<<' '<<((saved(e.debug_operator(phys(ch,slot)))[9]>>2)&1);
  e.clock(7);probe::output_data out;out.clear();e.output(out,0,32767,7);
  std::cout<<' '<<e.counter()<<' '<<e.count()<<' '<<e.dirty()<<' '<<out.data[0];
  for(unsigned ch=0;ch<3;ch++)for(unsigned slot=0;slot<4;slot++){
   auto op=e.debug_operator(phys(ch,slot));auto d=saved(op);unsigned phase=d[0]|(unsigned(d[1])<<8)|(unsigned(d[2])<<16)|(unsigned(d[3])<<24);
   std::cout<<' '<<op->debug_eg_attenuation()<<' '<<op->debug_eg_state()<<' '<<unsigned(d[8])<<' '<<(d[9]&1)<<' '<<((d[9]>>2)&1)<<' '<<phase;
  }
  for(unsigned ch=0;ch<3;ch++){
   std::vector<uint8_t>d;ymfm::ymfm_saved_state s(d,true);e.debug_channel(ch)->save_restore(s);if(d.size()!=6)return 3;
   for(unsigned n=0;n<3;n++)std::cout<<' '<<int(int16_t(d[2*n]|(d[2*n+1]<<8)));
  }
  std::cout<<'\n';
 }
}
