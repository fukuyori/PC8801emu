// Verification-only MIT wrapper; unchanged ymfm source/engine performs the work.
#include "ymfm_opn.cpp"
#include <iostream>
static void row(char kind,uint32_t index,int64_t value) { std::cout<<kind<<' '<<index<<' '<<value<<'\n'; }
struct RateAccess: ymfm::fm_registers_base { using fm_registers_base::effective_rate; };
static uint32_t sequence=0;
static void snapshot(ymfm::fm_engine_base<ymfm::opn_registers>& engine,uint32_t counter) {
    auto op=engine.debug_operator(0);
    row('A',sequence,op->debug_eg_attenuation()); row('S',sequence,op->debug_eg_state());
    row('P',sequence,op->phase()); row('C',sequence,counter); sequence++;
}
static void setup(ymfm::fm_engine_base<ymfm::opn_registers>& engine,uint32_t packed,uint32_t ar,uint32_t ksr,uint32_t sl=15) {
    engine.reset(); engine.write(0xa4,packed>>8); engine.write(0xa0,packed&255);
    engine.write(0x30,1); engine.write(0x50,ar|(ksr<<6)); engine.write(0x80,sl<<4);
    engine.write(0x28,16); engine.debug_operator(0)->prepare();
}
static uint32_t all_sequence=0;
static uint32_t op_index(uint32_t ch,uint32_t slot) { static uint32_t mapping[]={0,6,3,9};return mapping[slot]+ch; }
static void prepare_all(ymfm::fm_engine_base<ymfm::opn_registers>& engine) {
    for(uint32_t i=0;i<12;i++) engine.debug_operator(i)->prepare();
}
static void all_snapshot(ymfm::fm_engine_base<ymfm::opn_registers>& engine,uint32_t counter) {
    for(uint32_t ch=0;ch<3;ch++) for(uint32_t slot=0;slot<4;slot++) {
        auto op=engine.debug_operator(op_index(ch,slot)); std::vector<uint8_t> data;
        ymfm::ymfm_saved_state state(data,true); op->save_restore(state);
        if(data.size()!=10 || (data[4]|(data[5]<<8))!=op->debug_eg_attenuation() || data[6]!=op->debug_eg_state()) throw std::runtime_error("Unexpected fixed operator save layout");
        uint32_t index=all_sequence*12+ch*4+slot;
        row('X',index,op->debug_eg_attenuation()); row('Y',index,op->debug_eg_state());
        uint32_t phase=uint32_t(data[0])|(uint32_t(data[1])<<8)|(uint32_t(data[2])<<16)|(uint32_t(data[3])<<24);
        if((phase>>10)!=op->phase()) throw std::runtime_error("Unexpected fixed phase save layout");
        row('Z',index,phase);
        row('T',index,counter); row('K',index,data[8]); row('V',index,data[9]&1); row('U',index,data[7]);
    }
    all_sequence++;
}
static void set_boundary_phases(ymfm::fm_engine_base<ymfm::opn_registers>& engine) {
    for(uint32_t ch=0;ch<3;ch++) for(uint32_t slot=0;slot<4;slot++) {
        auto op=engine.debug_operator(op_index(ch,slot)); std::vector<uint8_t> data;
        ymfm::ymfm_saved_state save(data,true); op->save_restore(save);
        uint32_t phase=0xfffffff0u+ch*4+slot;
        for(uint32_t b=0;b<4;b++) data[b]=phase>>(b*8);
        ymfm::ymfm_saved_state restore(data,false); op->save_restore(restore);
    }
}
int main() {
    for(uint32_t r=0;r<64;r++) for(uint32_t i=0;i<8;i++) row('I',r*8+i,ymfm::attenuation_increment(r,i));
    for(uint32_t r=0;r<64;r++) for(uint32_t k=0;k<32;k++) row('E',r*32+k,RateAccess::effective_rate(r,k));
    uint32_t keys[]={0,896,1024,1152,2048,2944,3072,3200,4096,4992,5120,5248,6144,7040,7168,7296,8192,9088,9216,9344,10240,11136,11264,11392,12288,13184,13312,13440,14336,15232,15360,15488};
    ymfm::opn_registers regs; regs.reset(); uint32_t ch=0,mask=0,index=0;
    auto write=[&](uint32_t address,uint32_t value){regs.write(address,value,ch,mask);};
    for(auto packed:keys) for(uint32_t ksr=0;ksr<4;ksr++) for(uint32_t ar=0;ar<32;ar++) {
        write(0xa4,packed>>8); write(0xa0,packed&255); write(0x50,ar|(ksr<<6));
        ymfm::opdata_cache cache; regs.cache_operator_data(0,0,cache); row('R',index++,cache.eg_rate[ymfm::EG_ATTACK]);
    }
    for(uint32_t ksr=0;ksr<4;ksr++) for(uint32_t ar=0;ar<32;ar++) {
        ymfm::ymfm_interface intf; ymfm::fm_engine_base<ymfm::opn_registers> engine(intf);
        setup(engine,8809,ar,ksr); snapshot(engine,0);
        for(int tick=0;tick<512;tick++) snapshot(engine,engine.clock(7));
    }
    {
        ymfm::ymfm_interface intf; ymfm::fm_engine_base<ymfm::opn_registers> engine(intf);
        setup(engine,0,1,0);
        for(int tick=0;tick<65536;tick++) snapshot(engine,engine.clock(7));
    }
    {
        ymfm::ymfm_interface intf; ymfm::fm_engine_base<ymfm::opn_registers> engine(intf);
        setup(engine,8809,20,0); uint32_t counter=0; snapshot(engine,counter);
        for(int tick=0;tick<200;tick++) { counter=engine.clock(7); snapshot(engine,counter); }
        engine.write(0x50,31); engine.debug_operator(0)->prepare(); snapshot(engine,counter);
        for(int tick=0;tick<100;tick++) { counter=engine.clock(7); snapshot(engine,counter); }
        engine.write(0x28,0); engine.debug_operator(0)->prepare(); snapshot(engine,counter);
        engine.write(0x50,20); engine.write(0x28,16); engine.debug_operator(0)->prepare(); snapshot(engine,counter);
        for(int tick=0;tick<200;tick++) { counter=engine.clock(7); snapshot(engine,counter); }
    }
    {
        ymfm::ymfm_interface intf; ymfm::fm_engine_base<ymfm::opn_registers> engine(intf);
        setup(engine,0,31,0,0); snapshot(engine,0);
        for(int tick=0;tick<3;tick++) snapshot(engine,engine.clock(7));
    }
    // 2481: preserve all 2480 rows above, then append D1R/D2R/SL evidence.
    index=0;
    for(auto packed:keys) for(uint32_t ksr=0;ksr<4;ksr++) for(uint32_t rate=0;rate<32;rate++) {
        write(0xa4,packed>>8); write(0xa0,packed&255); write(0x50,ksr<<6); write(0x60,rate); write(0x70,rate);
        ymfm::opdata_cache cache; regs.cache_operator_data(0,0,cache);
        row('d',index,cache.eg_rate[ymfm::EG_DECAY]); row('s',index++,cache.eg_rate[ymfm::EG_SUSTAIN]);
    }
    for(uint32_t sl=0;sl<16;sl++) {
        write(0x80,sl<<4); ymfm::opdata_cache cache; regs.cache_operator_data(0,0,cache); row('L',sl,cache.eg_sustain);
    }
    for(uint32_t kind=0;kind<2;kind++) for(uint32_t ksr: {0u,3u}) for(uint32_t rate=0;rate<32;rate++) {
        ymfm::ymfm_interface intf; ymfm::fm_engine_base<ymfm::opn_registers> engine(intf);
        setup(engine,8809,31,ksr,kind==0?15:0); engine.write(kind==0?0x60:0x70,rate); engine.debug_operator(0)->prepare(); snapshot(engine,0);
        for(int tick=0;tick<512;tick++) snapshot(engine,engine.clock(7));
    }
    for(uint32_t kind=0;kind<2;kind++) {
        ymfm::ymfm_interface intf; ymfm::fm_engine_base<ymfm::opn_registers> engine(intf);
        setup(engine,0,31,0,kind==0?15:0); engine.write(kind==0?0x60:0x70,1); engine.debug_operator(0)->prepare();
        for(int tick=0;tick<32768;tick++) snapshot(engine,engine.clock(7));
    }
    for(uint32_t sl=0;sl<16;sl++) {
        ymfm::ymfm_interface intf; ymfm::fm_engine_base<ymfm::opn_registers> engine(intf);
        setup(engine,0,31,0,sl); engine.write(0x60,31); engine.debug_operator(0)->prepare(); snapshot(engine,0);
        for(int tick=0;tick<512;tick++) snapshot(engine,engine.clock(7));
    }
    {
        ymfm::ymfm_interface intf; ymfm::fm_engine_base<ymfm::opn_registers> engine(intf);
        setup(engine,0,31,0,14); engine.write(0x60,31); engine.debug_operator(0)->prepare(); uint32_t counter=0; snapshot(engine,counter);
        for(int tick=0;tick<24;tick++){counter=engine.clock(7);snapshot(engine,counter);}
        engine.write(0x80,16); engine.debug_operator(0)->prepare(); snapshot(engine,counter);
        for(int tick=0;tick<3;tick++){counter=engine.clock(7);snapshot(engine,counter);}
        engine.write(0x70,31); engine.debug_operator(0)->prepare(); snapshot(engine,counter);
        for(int tick=0;tick<3;tick++){counter=engine.clock(7);snapshot(engine,counter);}
        engine.write(0x70,0); engine.debug_operator(0)->prepare(); snapshot(engine,counter);
        for(int tick=0;tick<100;tick++){counter=engine.clock(7);snapshot(engine,counter);}
        engine.write(0x80,240); engine.debug_operator(0)->prepare(); snapshot(engine,counter);
        for(int tick=0;tick<3;tick++){counter=engine.clock(7);snapshot(engine,counter);}
        engine.write(0x28,0); engine.debug_operator(0)->prepare(); snapshot(engine,counter);
    }
    {
        ymfm::ymfm_interface intf; ymfm::fm_engine_base<ymfm::opn_registers> engine(intf);
        setup(engine,0,31,0,14); uint32_t counter=0; snapshot(engine,counter);
        for(int tick=0;tick<100;tick++){counter=engine.clock(7);snapshot(engine,counter);}
        engine.write(0x60,31); engine.debug_operator(0)->prepare(); snapshot(engine,counter);
        for(int tick=0;tick<12;tick++){counter=engine.clock(7);snapshot(engine,counter);}
        engine.write(0x60,0); engine.debug_operator(0)->prepare(); snapshot(engine,counter);
        for(int tick=0;tick<200;tick++){counter=engine.clock(7);snapshot(engine,counter);}
        engine.write(0x80,0); engine.debug_operator(0)->prepare(); snapshot(engine,counter);
        for(int tick=0;tick<3;tick++){counter=engine.clock(7);snapshot(engine,counter);}
    }

    // 2482 release and ordinary key-source evidence.
    index=0;
    for(auto packed:keys) for(uint32_t ksr=0;ksr<4;ksr++) for(uint32_t rr=0;rr<16;rr++) {
        write(0xa4,packed>>8); write(0xa0,packed&255); write(0x50,ksr<<6); write(0x80,rr);
        ymfm::opdata_cache cache; regs.cache_operator_data(0,0,cache); row('r',index++,cache.eg_rate[ymfm::EG_RELEASE]);
    }
    for(uint32_t ksr:{0u,3u}) for(uint32_t rr=0;rr<16;rr++) {
        ymfm::ymfm_interface intf; ymfm::fm_engine_base<ymfm::opn_registers> engine(intf);
        setup(engine,8809,31,ksr); engine.write(0x80,240|rr); engine.write(0x28,0); engine.debug_operator(0)->prepare(); snapshot(engine,0);
        for(int tick=0;tick<512;tick++) snapshot(engine,engine.clock(7));
    }
    {
        ymfm::ymfm_interface intf; ymfm::fm_engine_base<ymfm::opn_registers> engine(intf);
        setup(engine,0,31,0); engine.write(0x28,0); engine.debug_operator(0)->prepare();
        for(int tick=0;tick<65536;tick++) snapshot(engine,engine.clock(7));
    }
    {
        ymfm::ymfm_interface intf; ymfm::fm_engine_base<ymfm::opn_registers> engine(intf);
        setup(engine,0,31,0); engine.write(0x28,0); engine.debug_operator(0)->prepare(); uint32_t counter=0; snapshot(engine,counter);
        for(int tick=0;tick<200;tick++){counter=engine.clock(7);snapshot(engine,counter);}
        engine.write(0x80,255); engine.debug_operator(0)->prepare(); snapshot(engine,counter);
        for(int tick=0;tick<120;tick++){counter=engine.clock(7);snapshot(engine,counter);}
        engine.write(0x80,240); engine.debug_operator(0)->prepare(); snapshot(engine,counter);
        for(int tick=0;tick<8192;tick++){counter=engine.clock(7);snapshot(engine,counter);}
        engine.write(0x50,20); engine.write(0x28,16); engine.debug_operator(0)->prepare(); snapshot(engine,counter);
        for(int tick=0;tick<100;tick++){counter=engine.clock(7);snapshot(engine,counter);}
    }
    {
        ymfm::ymfm_interface intf; ymfm::fm_engine_base<ymfm::opn_registers> engine(intf); engine.reset();
        uint32_t freqs[]={8809,9001,9213},offsets[]={0,8,4,12};
        for(uint32_t ch=0;ch<3;ch++) {
            engine.write(0xa4+ch,freqs[ch]>>8); engine.write(0xa0+ch,freqs[ch]&255);
            for(uint32_t slot=0;slot<4;slot++) {
                uint32_t off=offsets[slot]+ch; engine.write(0x30+off,slot+1);engine.write(0x50+off,20|(slot<<6));
                engine.write(0x60+off,slot*7+1);engine.write(0x70+off,slot*5);engine.write(0x80+off,((slot+1)<<4)|(ch*4+slot));
            }
        }
        prepare_all(engine); uint32_t counter=0; all_snapshot(engine,counter);
        for(uint32_t ch=0;ch<3;ch++) for(uint32_t mask=0;mask<16;mask++) {
            engine.write(0x28,(mask<<4)|ch); all_snapshot(engine,counter);prepare_all(engine);all_snapshot(engine,counter);
            for(int tick=0;tick<5;tick++){counter=engine.clock(7);all_snapshot(engine,counter);}
            engine.write(0x28,(mask<<4)|ch);prepare_all(engine);all_snapshot(engine,counter);
            for(int tick=0;tick<7;tick++){counter=engine.clock(7);all_snapshot(engine,counter);}
        }
        engine.write(0x28,243);prepare_all(engine);all_snapshot(engine,counter);
        engine.write(0x28,20);prepare_all(engine);all_snapshot(engine,counter);
        engine.write(0x28,0);engine.write(0x28,16);all_snapshot(engine,counter);prepare_all(engine);all_snapshot(engine,counter);
        engine.write(0x28,0);prepare_all(engine);all_snapshot(engine,counter);
        engine.write(0x28,16);prepare_all(engine);all_snapshot(engine,counter);
        for(uint32_t ch=0;ch<3;ch++) engine.write(0x28,240|ch);
        prepare_all(engine);all_snapshot(engine,counter); set_boundary_phases(engine);all_snapshot(engine,counter);
        for(int tick=0;tick<1000;tick++){counter=engine.clock(7);all_snapshot(engine,counter);}
    }

}
