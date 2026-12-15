// MIT offline wrapper. The unchanged fixed ymfm engine runs all SSG-EG logic.
#include "ymfm_opn.cpp"
#include <iostream>
#include <stdexcept>
#include <string>
struct engine_probe: ymfm::fm_engine_base<ymfm::opn_registers> {
    using base=ymfm::fm_engine_base<ymfm::opn_registers>;
    engine_probe(ymfm::ymfm_interface& host):base(host){}
    uint32_t counter()const{return m_env_counter;}
};
static uint32_t u32(std::vector<uint8_t> const& d,unsigned n){
    return uint32_t(d[n]) | uint32_t(d[n+1])<<8 | uint32_t(d[n+2])<<16 | uint32_t(d[n+3])<<24;
}
int main(){
    ymfm::ymfm_interface host;engine_probe engine(host);engine.reset();
    std::string operation;unsigned a,b;
    while(std::cin>>operation){
        if(operation=="W"){
            if(!(std::cin>>a>>b)||a>255||b>255)throw std::runtime_error("Invalid write");
            engine.write(a,b);
        }else if(operation=="T"){
            if(!(std::cin>>a))throw std::runtime_error("Invalid tick");
            engine.clock(7);auto op=engine.debug_operator(0);
            std::vector<uint8_t> data;ymfm::ymfm_saved_state save(data,true);op->save_restore(save);
            if(data.size()!=10 || (u32(data,0)>>10)!=op->phase() || data[7]!=op->debug_ssg_inverted())
                throw std::runtime_error("Operator save layout changed");
            auto cache=op->debug_cache();
            std::cout<<a<<' '<<engine.counter()<<' '<<op->debug_eg_attenuation()<<' '
                     <<op->debug_eg_state()<<' '<<u32(data,0)<<' '<<unsigned(data[8])<<' '
                     <<unsigned(data[9])<<' '<<unsigned(data[7])<<' '<<op->compute_volume(op->phase(),0)<<' '
                     <<unsigned(cache.eg_rate[ymfm::EG_ATTACK])<<' '<<unsigned(cache.eg_rate[ymfm::EG_DECAY])<<' '
                     <<unsigned(cache.eg_rate[ymfm::EG_SUSTAIN])<<' '<<unsigned(cache.eg_rate[ymfm::EG_RELEASE])<<' '
                     <<cache.eg_sustain<<' '<<cache.total_level<<'\n';
        }else throw std::runtime_error("Unknown operation");
    }
    if(!std::cin.eof())throw std::runtime_error("Input read failure");
}
