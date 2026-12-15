// MIT verification wrapper. Fixed ymfm executes all generate/clock/prescale/reset work.
// Public save_restore only; injected snapshots are explicit I operations.
#include "ymfm_opn.cpp"
#include <algorithm>
#include <iostream>
#include <memory>
#include <stdexcept>
#include <string>
#include <vector>
static uint32_t u32(const std::vector<uint8_t>& b,size_t n){return uint32_t(b.at(n))|(uint32_t(b.at(n+1))<<8)|(uint32_t(b.at(n+2))<<16)|(uint32_t(b.at(n+3))<<24);}
static void put32(std::vector<uint8_t>& b,size_t n,uint32_t v){for(unsigned i=0;i<4;i++)b.at(n+i)=v>>(8*i);}
template<class T>static std::vector<uint8_t> save(T& c){std::vector<uint8_t>b;ymfm::ymfm_saved_state s(b,true);c.save_restore(s);return b;}
struct host:ymfm::ymfm_interface{
 uint64_t now=0;int64_t b_duration=0;
 void ymfm_set_timer(uint32_t n,int32_t duration)override{if(n>1||duration==0)throw std::runtime_error("timer callback");if(n==1&&duration>0)b_duration=duration;}
 std::vector<uint8_t> engine_state(){return save(*static_cast<ymfm::fm_engine_base<ymfm::opn_registers>*>(m_engine));}
};
static void validate_packet(const std::vector<uint8_t>& data,const std::vector<uint8_t>& engine){
 if(data.size()!=482||engine.size()!=405||!std::equal(engine.begin(),engine.end(),data.begin()+5))throw std::runtime_error("Fixed YM2203/engine save layout changed");
 if(data[10]!=2&&data[10]!=3&&data[10]!=6)throw std::runtime_error("Prescale offset guard");
}
static std::vector<uint8_t> snapshot(ymfm::ym2203& c,host& h){
 auto data=save(c),engine=h.engine_state();validate_packet(data,engine);return data;
}
static void generate(ymfm::ym2203& c,unsigned count){
 std::vector<ymfm::ym2203::output_data> out(count);c.generate(out.data(),count);
 for(auto& sample:out)for(auto value:sample.data)if(value)throw std::runtime_error("Expected zero-volume artificial patch");
}
struct model{
 host h;std::unique_ptr<ymfm::ym2203> chip;uint64_t now=0,next=0,total=0;
 model(){cold();}
 void cold(){h.now=0;h.b_duration=0;chip=std::make_unique<ymfm::ym2203>(h);chip->set_fidelity(ymfm::OPN_FIDELITY_MAX);chip->reset();now=next=total=0;
  if(chip->sample_rate(3993600)!=998400)throw std::runtime_error("MAX sample-rate guard");
  auto s=snapshot(*chip,h);if(s[0]!=0||s[15]!=0||u32(s,466)!=0||s[10]!=6)throw std::runtime_error("Cold layout guard");
 }
 void one_block(unsigned count){
  if(count==0||count>128)throw std::runtime_error("Bounded counter delta guard");
  auto before=snapshot(*chip,h);generate(*chip,count);auto after=snapshot(*chip,h);
  unsigned delta=(unsigned(after[15])-unsigned(before[15]))&255;
  if(delta>count||uint32_t(u32(after,466)-u32(before,466))!=count)throw std::runtime_error("Native generation counter/index guard");
  total+=delta;next+=uint64_t(count)*4;
 }
 void before(uint64_t at){
  if(at<now||(next>=4&&at<=next-4))throw std::runtime_error("Input order");
  while(next<at){unsigned n=unsigned(std::min<uint64_t>(128,(at-next+3)/4));one_block(n);}now=at;h.now=at;
 }
 void select(unsigned scale){
  if(scale!=2&&scale!=3&&scale!=6)throw std::runtime_error("Scale input");
  chip->write_address(0x2d);if(scale==3)chip->write_address(0x2e);if(scale==2)chip->write_address(0x2f);
 }
 void inject(uint64_t at,uint32_t index,uint64_t ticks,unsigned scale){
  cold();select(scale);chip->write_address(0);auto s=snapshot(*chip,h);
  s[15]=uint8_t(ticks);put32(s,466,index);ymfm::ymfm_saved_state r(s,false);chip->save_restore(r);
  now=next=at;total=ticks;h.now=at;
  auto check=snapshot(*chip,h);if(check[15]!=(ticks&255)||u32(check,466)!=index||check[10]!=scale)throw std::runtime_error("Injected seed guard");
 }
 uint64_t next_native(){
  auto state=snapshot(*chip,h);host clone_host;ymfm::ym2203 clone(clone_host);clone.set_fidelity(ymfm::OPN_FIDELITY_MAX);clone.reset();ymfm::ymfm_saved_state restore(state,false);clone.save_restore(restore);
  for(unsigned n=0;n<18;n++){
   auto before=snapshot(clone,clone_host);generate(clone,1);auto after=snapshot(clone,clone_host);
   unsigned delta=(unsigned(after[15])-unsigned(before[15]))&255;
   if(delta==1)return next+uint64_t(n)*4;if(delta>1)throw std::runtime_error("More than one native clock per MAX sample");
  }throw std::runtime_error("Native search exceeded18samples");
 }
};
int main(int argc,char**argv){try{
 if(argc==2&&std::string(argv[1])=="--help"){std::cout<<"Usage: phase-clock [--self-test-layout] < input.txt\nInput: count, then clock A|D|W|S|R|B|I arg1 arg2 arg3. I is an injected save-state seed.\n";return 0;}
 if(argc==2&&std::string(argv[1])=="--self-test-layout"){
  model m;auto packet=snapshot(*m.chip,m.h),engine=m.h.engine_state();unsigned rejected=0;
  for(unsigned n=0;n<3;n++){auto p=packet,e=engine;if(n==0)p.pop_back();if(n==1)p[15]^=1;if(n==2){p[10]=1;e[5]=1;}
   try{validate_packet(p,e);}catch(const std::exception&){rejected++;}
  }if(rejected!=3)return 1;std::cout<<"PASS 3 save-layout negatives\n";return 0;
 }
 if(argc!=1)return 2;uint64_t count;if(!(std::cin>>count)||count>30000)return 2;model m;
 for(uint64_t seq=0;seq<count;seq++){
  uint64_t at,a,b,c;char op;if(!(std::cin>>at>>op>>a>>b>>c)||at>0x7fffffffffffffffull)return 2;int due=-1;
  if(op=='I'){if(a>0xffffffffull||b>0x7fffffffffffffffull||at%4||((at/4)&0xffffffffull)!=a)return 2;m.inject(at,uint32_t(a),b,unsigned(c));}
  else if(op=='D'){if(at!=m.next||at<m.now)return 2;auto old=m.total;m.one_block(1);due=int(m.total-old);m.now=at;m.h.now=at;}
  else{
   m.before(at);
   if(op=='W'){if(a>255)return 2;m.chip->write_address(unsigned(a));}
   else if(op=='S')m.select(unsigned(a));
   else if(op=='R')m.chip->reset();
   else if(op=='B'){
    if(a>255)return 2;m.chip->write_address(0x26);m.chip->write_data(unsigned(a));m.chip->write_address(0x27);m.chip->write_data(2);m.chip->write_data(0);
   }else if(op!='A')return 2;
  }
  auto state=snapshot(*m.chip,m.h);if(state[15]!=(m.total&255))throw std::runtime_error("Tracked native count low8 mismatch");
  std::cout<<seq<<' '<<m.now<<' '<<m.next<<' '<<u32(state,466)<<' '<<m.total<<' '<<unsigned(state[15])<<' '<<unsigned(state[15]&15)<<' '<<unsigned(state[10])<<' '<<unsigned(state[0])<<' '<<m.h.b_duration<<' '<<m.next_native()<<' '<<due<<'\n';
 }
 std::string extra;if(std::cin>>extra)return 2;return 0;
 }catch(const std::exception&e){std::cerr<<e.what()<<'\n';return 1;}}
