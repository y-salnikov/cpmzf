#include z80.fs
#include extra/common/glob.fs

begin-module cpm
    begin-module cpm-internal
        z80 import
        z80-internal import
        oo import
        fat32-tools import

        0 value RAM
        16 buffer: filename
        variable   filename_len
        variable   file_idx
        variable   file_idx_18
        variable   dma_buf

        $fe00 constant RAMTOP

        : -> [inlined] ;

        : z80-read ( userdata adr -- byte )
            RAM + c@ swap drop 
        ;

        : z80-write ( userdata adr byte -- )
            swap RAM + c! drop
        ;

        : z80-port-in ( z80 port -- byte )
            swap drop
        ;
        
        : z80-port-out ( z80 port byte -- )
            2drop drop \ unused
        ;

        <z80-class> class-size buffer: cpu

        : cpm-zero-page
            $c3 0 RAM + c!  \ jp 0  - warm boot
            RAMTOP $FF and 3 +  1 RAM + c!
            RAMTOP 8 rshift     2 RAM + c!
            
            $00                 3 RAM + c! \ IOBYTE
            $00                 4 RAM + c! \ DRIVE/USER
            
            $c3                 5 RAM + c! \ BDOS entry
            RAMTOP $FF and      6 RAM + c!
            RAMTOP 8 rshift     7 RAM + c! \ $FF00 - RAM top
            $80 dma_buf !
            0 $5c RAM + c!
            RAM $5d + 11 bl fill
            0 $6c RAM + c!
            RAM $6d + 11 bl fill
        ;
        : cpm-bios-table
            $C3 RAMTOP RAM + 0 + c! \ boot
            $00 RAMTOP RAM + 1 + c! 
            $FF RAMTOP RAM + 2 + c!
            $C3 RAMTOP RAM + 3 + c! \ wboot
            $01 RAMTOP RAM + 4 + c!
            $FF RAMTOP RAM + 5 + c!
            $C3 RAMTOP RAM + 6 + c! \ const
            $02 RAMTOP RAM + 7 + c!
            $FF RAMTOP RAM + 8 + c!
            $C3 RAMTOP RAM + 9 + c! \ conin
            $03 RAMTOP RAM + 10 + c!
            $FF RAMTOP RAM + 11 + c!
            $C3 RAMTOP RAM + 12 + c! \ conout
            $04 RAMTOP RAM + 13 + c!
            $FF RAMTOP RAM + 14 + c!
            $C3 RAMTOP RAM + 15 + c! \ list
            $05 RAMTOP RAM + 16 + c!
            $FF RAMTOP RAM + 17 + c!
            $C3 RAMTOP RAM + 18 + c! \ punch
            $06 RAMTOP RAM + 19 + c!
            $FF RAMTOP RAM + 20 + c!
            $C3 RAMTOP RAM + 21 + c! \ reader
            $07 RAMTOP RAM + 22 + c!
            $FF RAMTOP RAM + 23 + c!
            $C3 RAMTOP RAM + 24 + c! \ home
            $08 RAMTOP RAM + 25 + c!
            $FF RAMTOP RAM + 26 + c!
            $C3 RAMTOP RAM + 27 + c! \ SELDSK
            $09 RAMTOP RAM + 28 + c!
            $FF RAMTOP RAM + 29 + c!
            $C3 RAMTOP RAM + 30 + c! \ SETTRK
            $0A RAMTOP RAM + 31 + c!
            $FF RAMTOP RAM + 32 + c!
            $C3 RAMTOP RAM + 33 + c! \ SETSEC
            $0B RAMTOP RAM + 34 + c!
            $FF RAMTOP RAM + 35 + c!
            $C3 RAMTOP RAM + 36 + c! \ SETDMA
            $0C RAMTOP RAM + 37 + c!
            $FF RAMTOP RAM + 38 + c!
            $C3 RAMTOP RAM + 39 + c! \ READ
            $0D RAMTOP RAM + 40 + c!
            $FF RAMTOP RAM + 41 + c!
            $C3 RAMTOP RAM + 42 + c! \ WRITE
            $0E RAMTOP RAM + 43 + c!
            $FF RAMTOP RAM + 44 + c!
            $C3 RAMTOP RAM + 45 + c! \ LISTST
            $0F RAMTOP RAM + 46 + c!
            $FF RAMTOP RAM + 47 + c!
            $C3 RAMTOP RAM + 48 + c! \ SECTRAN
            $10 RAMTOP RAM + 49 + c!
            $FF RAMTOP RAM + 50 + c!

        ;

        : fcb-get-filename { fcb -- }
            fcb 1+ 8 compat::-trailing swap drop { fnl }
            fcb 9 + 3  compat::-trailing swap drop { exl }
            fnl 0 do 
                fcb i + 1 + c@ $7f and filename i + c!
            loop
            exl 0> if [char] . filename fnl + c! then
            exl 0 ?do
                fcb i + 9 + c@ $7f and filename i + fnl + 1 + c!
            loop
            fnl exl + exl 0> if 1 else 0 then + filename_len !
 \           ." (filename:" filename filename_len @ type ." )"
        ;

        : find-file-17-18                     { fn fnl }
            file_idx @ file_idx_18 @ = if
                1 file_idx +!
                0 RAM dma_buf @ + c!
                RAM dma_buf @ + 1 + 8 bl fill
                fnl 0 do i fn i + c@ dup RAM dma_buf @ + i + 1+ c!
                    [char] . = if leave then
                loop
                -1
                fnl 0 do
                    dup -1 = if 
                        fn i + c@ [char] . = if drop 0 then
                    else
                        fn i + c@ over RAM + dma_buf @ + $09 + c!
                        1+
                        dup 3 = if leave then
                    then
                loop
                drop
                0 RAM dma_buf @ + $0c + c! \ EX
                0 RAM dma_buf @ + $0d + c!
                0 RAM dma_buf @ + $0e + c!
                fn fnl file-size@ 128 /mod swap 0> if 1 else 0 then +
                128 min RAM dma_buf @ + $0f + c!
                16 0 do i 1+ RAM dma_buf @ + $10 + c! loop
                0 cpu -> a c! 0 cpu -> l c!
            then
        ;
        : calc-rc { EX S2 -- RC }
            EX $1F and S2 $3f and 5 lshift or 16384 *
            filename filename_len @ file-size@ swap -
            dup 0<= if 
                drop 0 
            else
                dup 16384 >= if
                    drop
                    128
                else
                    127 + 128 /
                then
            then
        ;

        : parse-cmd { cmd cmd_len -- fn_adr fn_len }
            cmd_len 0 ?do cmd i + c@ bl = if 1 +to cmd -1 +to cmd_len else leave then loop
            cmd { fn_adr }
            0
            cmd_len 0 ?do cmd i + c@ bl = if leave else 1+ then loop { fn_len }
            cmd fn_len + RAM $81 + cmd_len fn_len  - move
            cmd_len fn_len - RAM $80 + c!
            fn_adr fn_len
\            ." filename: " fn_adr fn_len type cr
\            ." args: " RAM $81 + RAM $80 + c@ type cr
        ;
        
        : cpm-key ( -- key )
            key dup 127 = if drop 8 then
				dup 10 = if drop 18 then 
        ;
		: syscall-9
                                    cpu -> get-de RAM + 
                                    begin
                                        dup 1+ swap c@ dup [char] $ <> if
                                            emit false 
                                        else 
                                            drop true
                                        then
                                    until
                                    drop
		;
		: syscall-15
                                    cpu -> get-de RAM + { fcb }
                                    fcb c@ 15 and 1 > if
                                        $ff cpu -> a c!
                                    else
                                        fcb fcb-get-filename
                                        filename filename_len @ exists? if
                                            filename filename_len @ file-size@ { fsize }
                                            0 fcb $0c + c! \ ex=0
                                            0 fcb $0d + c! \ s1=0
                                            0 fcb $0e + c! \ s2=0
                                            fsize 128 /mod swap 0> if 1 else 0 then +
                                            128 min fcb $0f + c! \ rc
                                            0 fcb $20 + c!   \ cr
                                            0 cpu -> a c! 0 cpu -> l c!
                                        else
                                            $ff cpu -> a c! $ff cpu -> l c!
                                        then
                                    then
		;
		: syscall-17
                                    -1 file_idx !
                                    cpu -> get-de RAM + { fcb }
                                    fcb fcb-get-filename
                                    -1 file_idx_18 !
                                    $ff cpu -> a c! $ff cpu -> l c!
                                    filename filename_len @ [:
                                        find-file-17-18
                                    ;] glob
		;
		: syscall-18
                                    file_idx @ 1+ file_idx_18 !
                                    cpu -> get-de RAM + { fcb }
                                    fcb fcb-get-filename
                                    $ff cpu -> a c! $ff cpu -> l c!
                                    filename filename_len @ [:
                                        find-file-17-18
                                    ;] glob
		;
		: syscall-19
                                    cpu -> get-de RAM + { fcb }
                                    fcb fcb-get-filename
                                    $ff cpu -> a c! $ff cpu -> l c!
                                    filename filename_len @ [:
                                        remove-file
                                        0 cpu -> a c! 0 cpu -> l c!
                                    ;] glob
		;
		: syscall-20
                                    cpu -> get-de RAM + { fcb }
                                    fcb fcb-get-filename
                                    fcb $0c + c@ { EX }
                                    fcb $0e + c@ { S2 }
                                    fcb $0f + c@ { RC }
                                    fcb $20 + c@ { _CR }
                                    EX $1f and S2 $3f and 5 lshift or 16384 * _CR 128 * +
                                    RAM + { offset }
                                    RAM dma_buf @ + 128 $1A fill
                                    RAM dma_buf @ + 128 offset filename filename_len @ read-file
                                    0= if
                                        1 cpu -> a c! 1 cpu -> l c!
                                    else
                                        1 +to _CR
                                        _CR 128 = if
                                            0 to _CR
                                            1 +to EX
                                            EX 32 = if
                                                0 to EX
                                                1 +to S2
                                            then
                                        then
                                        EX S2 calc-rc to RC
                                        EX fcb $0c + c!
                                        S2 fcb $0e + c!
                                        RC fcb $0f + c!
                                        _CR fcb $20 + c!
                                        0 cpu -> a c! 0 cpu -> l c!
                                    then
		;
		: syscall-21
                                    cpu -> get-de RAM + { fcb }
                                    fcb fcb-get-filename
                                    fcb $0c + c@ { EX }
                                    fcb $0e + c@ { S2 }
                                    fcb $0f + c@ { RC }
                                    fcb $20 + c@ { _CR }
                                    EX $1f and S2 $3f and 5 lshift or 16384 * _CR 128 * +
                                    RAM + { offset }
                                    RAM dma_buf @ + 128 offset filename filename_len @ write-file-window
                                    1 +to _CR
                                    _CR RC > _CR 128 <= and if _CR to RC then
                                    _CR 128 >= if
                                        0 to _CR
                                        1 +to EX
                                        EX 32 >= if
                                            0 to EX
                                            1 +to S2
                                        then
                                        0 to RC
                                    then
                                    EX fcb $0c + c!
                                    S2 fcb $0e + c!
                                    RC fcb $0f + c!
                                    _CR fcb $20 + c!
                                    0 cpu -> a c! 0 cpu -> l c!
		;
		: syscall-22
                                    cpu -> get-de RAM + { fcb }
                                    fcb fcb-get-filename
                                    fcb 0 + c@ 15 and 1 > if
                                        $ff cpu -> a c! $ff cpu -> l c!
                                    else
                                        filename filename_len @ exists? if
                                            $ff cpu -> a c! $ff cpu -> l c!
                                        else
                                            RAM dma_buf @ + 0 filename filename_len @ create-file
                                            33 12 do 0 fcb i + c! loop
                                            0 cpu -> a c! 0 cpu -> l c!
                                        then
                                    then
		;
		: syscall-23 
                                    cpu -> get-de RAM + { fcb }
                                    fcb fcb-get-filename
                                    fcb c@ 15 and 1 > if
                                        $ff cpu -> a c! $ff cpu -> l c!
                                    else
                                        filename_len @ { oldname_len }
                                        ram-here { oldname }
                                        16 ram-allot
                                        filename oldname filename_len @ move
                                        fcb 16 +  fcb-get-filename
                                        oldname oldname_len filename filename_len @ rename
                                        0 cpu -> a c! 0 cpu -> l c!
                                        oldname ram-here!
                                    then
		;
		: syscall-33 
                                    cpu -> get-de RAM + { fcb }
                                    fcb fcb-get-filename
                                    fcb $21 + c@
                                    fcb $22 + c@ 8 lshift 
                                    fcb $23 + c@ 16 lshift or or { rnum }
                                    rnum $7f and fcb $20 + c!
                                    rnum 7 rshift $1f and fcb $0c + c!
                                    rnum 12 rshift $3f and fcb $0e + c!
                                    RAM dma_buf @ + 128 $1a fill
                                    RAM dma_buf @ + 128 rnum 128 * filename filename_len @ read-file { readed }
                                    readed 0= if 
                                        1 cpu -> a c! 1 cpu -> l c!
                                    else
                                        0 cpu -> a c! 0 cpu -> l c!
                                    then
		;
		: syscall-34
                                    cpu -> get-de RAM + { fcb }
                                    fcb fcb-get-filename
                                    fcb $21 + c@
                                    fcb $22 + c@ 8 lshift 
                                    fcb $23 + c@ 16 lshift or or { rnum }
                                    rnum $7f and fcb $20 + c!
                                    rnum 7 rshift $1f and fcb $0c + c!
                                    rnum 12 rshift $3f and fcb $0e + c!
                                    RAM dma_buf @ + 128 rnum 128 * filename filename_len @ write-file-window
                                    0 cpu -> a c! 0 cpu -> l c!
		;
		: syscall-35 
                                    cpu -> get-de RAM + { fcb }
                                    fcb fcb-get-filename
                                    0 0 0 { r0 r1 r2 }
                                    filename filename_len @ exists? 0= if
                                        $ff cpu -> a c! $ff cpu -> l c!
                                    else
                                        filename filename_len @ file-size@ { fs }
                                        fs 127 + 128 / { rnum }
                                        rnum $ff and to r0
                                        rnum 8 rshift $ff and to r1
                                        rnum 16 rshift $ff and to r2
                                        0 cpu -> a c! 0 cpu -> l c!
                                    then
                                    r0 fcb $21 + c!
                                    r1 fcb $22 + c!
                                    r2 fcb $23 + c!
		;
		: syscall-36
                                    cpu -> get-de RAM + { fcb }
                                    fcb $0c + c@ { EX }
                                    fcb $0e + c@ { S2 }
                                    fcb $0f + c@ { RC }
                                    fcb $20 + c@ { _CR }
                                    S2 12 lshift EX 7 lshift _CR $7f and or or { rnum }
                                    rnum $ff and fcb $21 + c!
                                    rnum 8 rshift $ff and fcb $22 + c!
                                    rnum 16 rshift $ff and fcb $23 + c!
		;
		: hook-handle  ( -- done )
						0 { done }
                        cpu -> pc h@ $FF00 >= if
                            cpu -> pc h@ case
                                $FF00 of 
                                    1 to done 
                                endof
                                $FF01 of
                                    1 to done 
                                endof
                                $FF02 of
                                    key? if $ff else 00 then cpu -> a c!
                                    cpu -> ret
                                endof
                                $FF03 of
                                    cpm-key
                                    cpu -> a c!
                                    cpu -> ret
                                endof
                                $ff04 of
                                    cpu -> c c@ emit
                                    cpu -> ret
                                endof
                                ." BIOS call " cpu -> pc h@ h.4 cr
                                cpu -> ret
                            endcase
                        then
						done
		;
		: syscall-handle ( syscall -- done )
							0 { done }
							RAM 3 + { DRIVE_ }

                            case
                                0 of 1 to done endof  \ exit
                                1 of cpm-key cpu -> a c! endof \ cons.input
                                2 of cpu -> e c@ emit endof \ cons.output
                                6 of 
                                    cpu -> e c@ $ff = if
                                        key? if cpm-key else 0 then cpu -> a c!
                                    else
                                        cpu -> e c@ emit
                                    then
                                endof
                                9 of
									syscall-9
                                endof
                                10 of
                                    cpu -> get-de RAM + { buf }
                                    buf 2 + buf c@ accept buf 1+ c! 
                                endof
                                11 of
                                    key? cpu -> a c!
                                endof
                                12 of
                                    $0022 cpu -> set-hl $22 cpu -> a c! 0 cpu -> b c!
                                endof
                                13 of
                                    1 DRIVE_ c! $80  dma_buf !
                                endof
                                14 of
                                    cpu -> e c@ DRIVE_ c@
                                    cpu -> e c@ 15 and 0= 0= cpu -> a c!
                                endof
                                15 of
									syscall-15
                                endof
                                16 of
                                    0 cpu -> a c! 0 cpu -> l c!
                                endof
                                17 of
									syscall-17
                                endof
                                18 of
									syscall-18
                                endof
                                19 of
									syscall-19
                                endof
                                20 of
									syscall-20
                                endof
                                21 of
									syscall-21
                                endof
                                22 of
									syscall-22
                                endof
                                23 of
									syscall-23
                                endof
                                25 of
                                    0 cpu -> a c! 0 cpu -> l c!
                                endof
                                26 of
                                    cpu -> get-de dma_buf !
                                endof
                                24 of
                                    1 cpu -> set-hl 1 cpu -> a c!
                                endof
                                32 of
                                    cpu -> e c@ 255 = if 
                                        0 cpu -> a c!
                                    else
                                        \ ignored
                                        cpu  -> e c@ cpu -> a c!
                                    then
                                endof
                                33 of
									syscall-33
                                endof
                                34 of
									syscall-34
                                endof
                                35 of
									syscall-35
                                endof
                                36 of
									syscall-36
                                endof
                                ." CP/M syscall "
                                cpu -> c c@ . ." not implemented" cr
                            endcase
                            cpu -> ret
							done
		;

        : cpm-run 
			65536 [: to RAM
            RAM $FFFF 0 fill
            parse-cmd { fn_adr fn_len }
            RAM $100 + $ffff $100 - 0 fn_adr fn_len  read-file { readed }
            readed 0> if
                ['] z80-read ['] z80-write ['] z80-port-in ['] z80-port-out <z80-class> cpu init-object
                cpm-zero-page
                cpm-bios-table
                
                $100 cpu -> pc h!
                RAMTOP cpu -> sp h!
                0 { done }
                begin
                    cpu -> step
\                    cpu -> debug-output
                    cpu -> pc h@ case
                        0 of 
                            1 to done
                            ." CP/M cold boot" cr
                        endof
                        5 of
                            cpu -> c c@
\                            dup .
                            syscall-handle +to done
                        endof
						hook-handle +to done
                    endcase
                done until
            else
                ." Zero bytes readed" cr
            then
			;] with-allot
        ;
    end-module> import
    ' cpm-run export cpm-run
end-module



