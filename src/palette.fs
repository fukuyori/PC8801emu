\ Independent Forth palette state, MIT. Format facts: fixed MAME pc8801.cpp.
BASE @ DECIMAL
VOCABULARY PC88-PALETTE
ALSO PC88-PALETTE DEFINITIONS
-9180 CONSTANT PAL-ARGUMENT-ERROR
-9181 CONSTANT PAL-STATE-ERROR
-9182 CONSTANT PAL-CAPACITY-ERROR
$50414C31 CONSTANT PAL-MAGIC
0 CONSTANT PAL>MARK
1 CELLS CONSTANT PAL>LAYERS
2 CELLS CONSTANT PAL>BACKGROUND
4 CELLS CONSTANT PAL>NATIVE
PAL>NATIVE 10 CELLS + CONSTANT PAL>RGB
PAL>RGB 10 CELLS + CONSTANT /PALETTE
: PAL-CHECK ( palette -- palette )
 DUP 0= IF PAL-STATE-ERROR THROW THEN
 DUP PAL>MARK + @ PAL-MAGIC <> IF PAL-STATE-ERROR THROW THEN ;
: PAL-INDEX-CHECK ( index limit -- index )
 OVER 0 ROT WITHIN 0= IF DROP PAL-ARGUMENT-ERROR THROW THEN ;
: PAL-DIGITAL-RGB ( color -- rgb )
 DUP 1 AND IF 255 ELSE 0 THEN
 OVER 2 AND IF $FF0000 OR THEN SWAP 4 AND IF $FF00 OR THEN ;
: PAL-DIGITAL! { value index palette | native -- }
 palette PAL-CHECK DROP index 8 PAL-INDEX-CHECK DROP value 7 AND TO value
 value 1 AND IF 7 ELSE 0 THEN
 value 2 AND IF 56 OR THEN value 4 AND IF 448 OR THEN TO native
 native palette PAL>NATIVE + index CELLS + !
 value PAL-DIGITAL-RGB palette PAL>RGB + index CELLS + ! ;
: PAL-COLOR@ ( index palette -- rgb )
 PAL-CHECK SWAP 10 PAL-INDEX-CHECK CELLS SWAP PAL>RGB + + @ ;
: PAL-NATIVE@ ( index palette -- packed-brg9 )
 PAL-CHECK SWAP 10 PAL-INDEX-CHECK CELLS SWAP PAL>NATIVE + + @ ;
: PAL-TEXT-COLOR ( index -- rgb ) 8 PAL-INDEX-CHECK PAL-DIGITAL-RGB ;
: PAL-BORDER-BITS ( bits -- rgb )
 DUP 1 AND IF 255 ELSE 0 THEN
 OVER 2 AND IF $FF00 OR THEN SWAP 4 AND IF $FF0000 OR THEN ;
: PAL-BACKGROUND! { value palette -- }
 palette PAL-CHECK DROP value 255 AND TO value
 value palette PAL>BACKGROUND + !
 value 4 RSHIFT PAL-BORDER-BITS palette PAL>RGB + 8 CELLS + !
 value PAL-BORDER-BITS palette PAL>RGB + 9 CELLS + ! ;
: PAL-LAYERS! ( value palette -- ) PAL-CHECK SWAP 255 AND SWAP PAL>LAYERS + ! ;
: PAL-LAYERS@ ( palette -- raw53 ) PAL-CHECK PAL>LAYERS + @ ;
: PAL-PLANES@ ( palette -- logical-mask ) PAL-LAYERS@ 1 RSHIFT 7 AND 7 XOR ;
: PAL-TEXT-ENABLED? ( palette -- flag ) PAL-LAYERS@ 1 AND 0= ;
: PAL-RESET { palette -- }
 palette PAL-CHECK DROP 8 0 DO I I palette PAL-DIGITAL! LOOP
 0 palette PAL-BACKGROUND! 14 palette PAL-LAYERS! ;
: PAL-INIT { palette -- }
 palette 0= IF PAL-STATE-ERROR THROW THEN
 palette /PALETTE ERASE PAL-MAGIC palette PAL>MARK + ! palette PAL-RESET ;
: PAL-TOKEN@ { token palette -- rgb }
 palette PAL-CHECK DROP
 token 0 10 WITHIN IF token palette PAL-COLOR@ EXIT THEN
 token 16 24 WITHIN IF token 16 - PAL-TEXT-COLOR EXIT THEN PAL-ARGUMENT-ERROR THROW ;
: PAL-EXPAND3 ( component -- byte )
 8 PAL-INDEX-CHECK DUP 5 LSHIFT OVER 2 LSHIFT OR SWAP 1 RSHIFT OR ;
: PAL-NATIVE-RGB { native -- rgb }
 native 0 512 WITHIN 0= IF PAL-ARGUMENT-ERROR THROW THEN
 native 3 RSHIFT 7 AND PAL-EXPAND3 16 LSHIFT
 native 6 RSHIFT PAL-EXPAND3 8 LSHIFT OR native 7 AND PAL-EXPAND3 OR ;
: PAL-ANALOG! { value index palette | native target -- }
 palette PAL-CHECK DROP index 8 PAL-INDEX-CHECK DROP value 255 AND TO value
 value 128 AND IF 9 ELSE index THEN TO target
 target palette PAL-NATIVE@ TO native
 value 64 AND IF native 63 AND value 7 AND 6 LSHIFT OR
 ELSE native 448 AND value 63 AND OR THEN TO native
 native palette PAL>NATIVE + target CELLS + !
 native PAL-NATIVE-RGB palette PAL>RGB + target CELLS + ! ;
: PAL-WRITE { value index analog palette -- }
 analog IF value index palette PAL-ANALOG! ELSE value index palette PAL-DIGITAL! THEN ;
: PAL-TOKEN-VALID? ( token -- flag ) DUP 0 10 WITHIN SWAP 16 24 WITHIN OR ;
: PAL-OVERLAP? { a an b bn -- flag } a b bn + < b a an + < AND ;
: PAL-RGBA { tokens pixels output capacity palette | bytes rgb destination -- addr length }
 palette PAL-CHECK DROP pixels 0 256001 WITHIN 0= IF PAL-ARGUMENT-ERROR THROW THEN
 pixels 4 * TO bytes capacity bytes < IF PAL-CAPACITY-ERROR THROW THEN
 pixels IF
  tokens 0= output 0= OR IF PAL-ARGUMENT-ERROR THROW THEN
  tokens pixels output bytes PAL-OVERLAP?
  output bytes palette /PALETTE PAL-OVERLAP? OR IF PAL-ARGUMENT-ERROR THROW THEN
 THEN
 pixels 0 ?DO tokens I + C@ PAL-TOKEN-VALID? 0= IF PAL-ARGUMENT-ERROR THROW THEN LOOP
 pixels 0 ?DO tokens I + C@ palette PAL-TOKEN@ TO rgb output I 4 * + TO destination
  rgb 16 RSHIFT destination C! rgb 8 RSHIFT 255 AND destination 1+ C!
  rgb 255 AND destination 2 + C! 255 destination 3 + C!
 LOOP output bytes ;
PREVIOUS DEFINITIONS
BASE !
