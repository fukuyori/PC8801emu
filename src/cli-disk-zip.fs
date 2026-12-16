\ Select and validate a D88 stored in ZIP for a later FDC mount. New MIT code.
[UNDEFINED] PC88-DISK-IMAGE [IF] INCLUDE ./disk-image.fs [THEN]
BASE @ DECIMAL
VOCABULARY PC88-CLI-DISK-ZIP
ALSO PC88-D88 ALSO PC88-DISK-IMAGE ALSO PC88-CLI-DISK-ZIP DEFINITIONS

-9393 CONSTANT CLI-ZIP-MULTI-IMAGE-ERROR
DISK-ZIP-CONTEXT-BYTES CONSTANT CLI-ZIP-CONTEXT-BYTES
DISK-ZIP-NOT-FOUND CONSTANT CLI-ZIP-NOT-FOUND
: CLI-ZIP-INIT ( context -- ) DISK-ZIP-INIT ;
: CLI-ZIP-CLOSE ( context -- ) DISK-ZIP-CLOSE ;

\ Keep the ZIP context open: DISK-ZIP-IMAGE borrows bytes owned by it.
\ This CLI has no D88 image-index option, so reject multi-image entries.
: CLI-ZIP-LOAD-DISK { path path-length name name-length context | images -- }
 path path-length context DISK-ZIP-OPEN
 name name-length 0 context DISK-ZIP-LOAD
 context DISK-ZIP-BUNDLE D88-BUNDLE-COUNT TO images
 images 1 <> IF
  context DISK-ZIP-DISCARD-DATA CLI-ZIP-MULTI-IMAGE-ERROR THROW
 THEN
 context DISK-ZIP-VALIDATE-SECTORS ;

: CLI-ZIP-IMAGE ( context -- image-context ) DISK-ZIP-IMAGE ;

PREVIOUS PREVIOUS DEFINITIONS
BASE !
