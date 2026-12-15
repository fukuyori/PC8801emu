\ Pure palette-domain layer composition. Independent MIT code.
BASE @ DECIMAL
VOCABULARY PC88-LAYERS
ALSO PC88-LAYERS DEFINITIONS
-9125 CONSTANT LAYER-ARGUMENT-ERROR
-9126 CONSTANT LAYER-CAPACITY-ERROR
: LAYER-OVERLAP? { a an b bn -- flag } a b bn + < b a an + < AND ;
: LAYER-MIX { bitmap text mask height gfx layers output capacity | pixels text-on fixed index -- addr bytes }
 height 200 <> height 400 <> AND IF LAYER-ARGUMENT-ERROR THROW THEN
 height 640 * TO pixels layers 1 AND 0= TO text-on
 bitmap 0= output 0= OR IF LAYER-ARGUMENT-ERROR THROW THEN
 capacity pixels < IF LAYER-CAPACITY-ERROR THROW THEN
 bitmap pixels output pixels LAYER-OVERLAP? IF LAYER-ARGUMENT-ERROR THROW THEN
 text-on IF
  text 0= mask 0= OR IF LAYER-ARGUMENT-ERROR THROW THEN
  text pixels output pixels LAYER-OVERLAP?
  mask height 80 * output pixels LAYER-OVERLAP? OR IF LAYER-ARGUMENT-ERROR THROW THEN
  pixels 0 DO text I + C@ 7 > IF LAYER-ARGUMENT-ERROR THROW THEN LOOP
 THEN
 pixels 0 DO bitmap I + C@ 8 > IF LAYER-ARGUMENT-ERROR THROW THEN LOOP
 gfx 17 AND 0= TO fixed
 pixels 0 DO bitmap I + C@ TO index
  fixed index 8 < AND IF index 16 + TO index THEN
  text-on IF mask I 3 RSHIFT + C@ $80 I 7 AND RSHIFT AND IF text I + C@ 16 + TO index THEN THEN
  index output I + C!
 LOOP output pixels ;
PREVIOUS DEFINITIONS
BASE !
