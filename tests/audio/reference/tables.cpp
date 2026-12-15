// Verification-only oracle calling unchanged ymfm; project MIT wrapper.
#include "ymfm_opn.h"
#include "ymfm_fm.ipp"
#include <iostream>
static void row(char kind, int input, int value) { std::cout << kind << ' ' << input << ' ' << value << '\n'; }
int main() {
    for (int i=0;i<256;i++) row('S',i,ymfm::abs_sin_attenuation(i));
    for (int i=0;i<256;i++) row('P',i,ymfm::attenuation_to_volume(i));
    for (int i=0;i<1024;i++) row('W',i,ymfm::abs_sin_attenuation(i)|((i&512)<<6));
    for (int i=0;i<8192;i++) row('A',i,ymfm::attenuation_to_volume(i));
    for (int i=-32768;i<32768;i++) row('E',i,ymfm::encode_fp(i));
    for (int i=-32768;i<32768;i++) row('R',i,ymfm::roundtrip_fp(i));
    for (int i=0;i<8192;i++) row('D',i,ymfm::decode_fp(i));
    int bounds[]={INT32_MIN,-100000,-32769,32768,100000,INT32_MAX};
    for (int v:bounds) { row('e',v,ymfm::encode_fp(v)); row('r',v,ymfm::roundtrip_fp(v)); }
}
