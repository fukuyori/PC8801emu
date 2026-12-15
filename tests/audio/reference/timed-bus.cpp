// MIT offline whole-YM2203 timed-bus oracle. No vendor modifications.
#include "ymfm_opn.cpp"
#include <iostream>
#include <memory>
#include <vector>
#include <string>
#include <stdexcept>
static uint32_t u32(const std::vector<uint8_t>& b,size_t p){return uint32_t(b.at(p))|(uint32_t(b.at(p+1))<<8)|(uint32_t(b.at(p+2))<<16)|(uint32_t(b.at(p+3))<<24);}
struct host:ymfm::ymfm_interface{
 int64_t now=0,busy=0,due[2]={-1,-1};unsigned irq=0;
 void ymfm_set_timer(uint32_t t,int32_t d)override{if(t>1||d==0)throw std::runtime_error("timer callback");due[t]=d<0?-1:now+d;}
 void ymfm_set_busy_end(uint32_t d)override{busy=now+d;}
 bool ymfm_is_busy()override{return now<busy;}
 void ymfm_update_irq(bool state)override{irq=state?1:0;}
 uint8_t ymfm_external_read(ymfm::access_class,uint32_t)override{return 0xa5;}
 void fire(unsigned t){now=due[t];due[t]=-1;m_engine->engine_timer_expired(t);}
};
struct model{
 host h;std::unique_ptr<ymfm::ym2203> chip;uint64_t next=0,total=0;
 model(){cold();}
 void cold(){h.now=h.busy=0;h.due[0]=h.due[1]=-1;h.irq=0;next=total=0;chip=std::make_unique<ymfm::ym2203>(h);chip->set_fidelity(ymfm::OPN_FIDELITY_MAX);chip->reset();}
 std::vector<uint8_t> save(){std::vector<uint8_t>b;ymfm::ymfm_saved_state s(b,true);chip->save_restore(s);if(b.size()!=482)throw std::runtime_error("fixed layout");return b;}
 void advance(int64_t at){
  if(at<h.now)throw std::runtime_error("backwards time");
  for(;;){unsigned t=h.due[0]<0?1:(h.due[1]<0||h.due[0]<=h.due[1]?0:1);int64_t d=h.due[t];
   if(d>=0&&d<=at&&(next>=uint64_t(at)||uint64_t(d)<=next)){h.fire(t);continue;}
   if(next<uint64_t(at)){h.now=next;auto before=save();ymfm::ym2203::output_data out;chip->generate(&out,1);auto after=save();unsigned delta=(unsigned(after[15])-unsigned(before[15]))&255;if(delta>1)throw std::runtime_error("MAX counter increment");total+=delta;next+=4;continue;}
   break;
  }h.now=at;
 }
};
int main(int argc,char**argv){try{
 if(argc==2&&std::string(argv[1])=="--help"){std::cout<<"Usage: timed-bus < input.txt\ncount; then clock C|A|D|S|R|W value (C cold; W warm).\n";return 0;}
 if(argc!=1)return 2;unsigned count;if(!(std::cin>>count)||count>100000)return 2;model m;
 for(unsigned seq=0;seq<count;seq++){
  int64_t at;char op;unsigned value;int result=-1;if(!(std::cin>>at>>op>>value)||at<0||value>255)return 2;
  if(op=='C'){if(at!=0)return 2;m.cold();}
  else{m.advance(at);switch(op){case 'A':m.chip->write_address(value);break;case 'D':m.chip->write_data(value);break;case 'S':result=m.chip->read_status();break;case 'R':result=m.chip->read_data();break;case 'W':m.chip->reset();break;default:return 2;}}
  auto state=m.save();if(state[15]!=(m.total&255))throw std::runtime_error("counter guard");
  std::cout<<seq<<' '<<m.h.now<<' '<<result<<' '<<unsigned(m.chip->read_status())<<' '<<unsigned(state[0])<<' '<<unsigned(state[10])<<' '<<m.h.busy<<' '<<m.h.due[0]<<' '<<m.h.due[1]<<' '<<m.h.irq<<' '<<u32(state,466)<<' '<<m.total;
  for(unsigned r=36;r<40;r++)std::cout<<' '<<unsigned(state[16+r]);
  for(unsigned r=0;r<16;r++)std::cout<<' '<<unsigned(state[410+r]);
  std::cout<<'\n';
 }std::string extra;if(std::cin>>extra)return 2;return 0;
}catch(const std::exception&e){std::cerr<<e.what()<<'\n';return 1;}}
