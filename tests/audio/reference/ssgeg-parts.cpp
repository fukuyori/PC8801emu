// MIT offline wrapper, executes unchanged fixed ymfm operator clocks.
#include "ymfm_opn.cpp"
#include <iostream>
#include <stdexcept>
static void inject(ymfm::fm_operator<ymfm::opn_registers>* op,unsigned stage,unsigned attenuation,unsigned inverted){
    std::vector<uint8_t>d;ymfm::ymfm_saved_state save(d,true);op->save_restore(save);
    if(d.size()!=10)throw std::runtime_error("Operator format changed");
    uint32_t phase=0x12345678;for(unsigned n=0;n<4;n++)d[n]=phase>>(8*n);
    d[4]=attenuation;d[5]=attenuation>>8;d[6]=stage;d[7]=inverted;d[8]=1;d[9]=1;
    ymfm::ymfm_saved_state restore(d,false);op->save_restore(restore);
}
static uint32_t phase(ymfm::fm_operator<ymfm::opn_registers>* op){
    std::vector<uint8_t>d;ymfm::ymfm_saved_state save(d,true);op->save_restore(save);
    return uint32_t(d[0])|uint32_t(d[1])<<8|uint32_t(d[2])<<16|uint32_t(d[3])<<24;
}
int main(){
    ymfm::ymfm_interface host;ymfm::fm_engine_base<ymfm::opn_registers> engine(host);
    auto op=engine.debug_operator(0);
    auto setup=[&](unsigned mode){engine.reset();engine.write(0xa4,34);engine.write(0xa0,105);
        engine.write(0x30,1);engine.write(0x90,mode);engine.write(0x28,16);op->prepare();};
    for(unsigned mode=0;mode<8;mode++)for(unsigned stage=1;stage<5;stage++)
    for(unsigned attenuation:{0u,1u,511u,512u,513u,1023u})for(unsigned inv=0;inv<2;inv++){
        if(!(mode&1)&&(stage==2||stage==3)&&attenuation>=512)continue; // Restart connected in 2555.
        setup(8|mode);inject(op,stage,attenuation,inv);op->clock(1,0); // Skip the EG increment.
        std::cout<<"C "<<mode<<' '<<stage<<' '<<attenuation<<' '<<inv<<' '
                 <<op->debug_eg_attenuation()<<' '<<unsigned(op->debug_ssg_inverted())<<' '<<phase(op)<<'\n';
    }
    for(unsigned enabled=0;enabled<2;enabled++)for(unsigned attenuation:{0u,1u,127u,511u})
    for(unsigned rate=0;rate<32;rate++)for(unsigned index=0;index<8;index++){
        setup(enabled?9:0);engine.write(0x70,rate);op->prepare();
        unsigned effective=op->debug_cache().eg_rate[ymfm::EG_SUSTAIN], shift=effective>>2;
        unsigned counter=index<<(shift<=11?11-shift:0);
        auto increment=ymfm::attenuation_increment(effective,index);
        inject(op,3,attenuation,0);op->clock(counter<<2,0);
        std::cout<<"L "<<attenuation<<' '<<increment<<' '<<enabled<<' '<<op->debug_eg_attenuation()<<'\n';
    }
}
