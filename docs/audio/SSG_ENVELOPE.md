# SSG envelope

`src/audio/ssg-envelope.fs` は固定ymfm `7c14828549bcfc0fde5347aa32518eb25386d68b` の `ymfm_ssg.cpp/.h` をForthへ移したBSD-3-Clause派生。Copyright (c) 2021, Aaron Giles、条件・免責全文はソース先頭と `vendor/ymfm/LICENSE` に保持。独自配置/APIはMIT。

`PC88-SSG-ENVELOPE` vocabulary、`/SSG-ENVELOPE` は4cells。`SSG-ENVELOPE-INIT ( raw16bytes envelope -- )` はOPNと同じ16byteを借用し、count/stateを0にする。`SSG-ENVELOPE-RESET ( envelope -- )` はcount/stateを0にし、raw registerを維持する。領域・寿命・非重複はcallerが管理する。

`SSG-ENVELOPE-CLOCK ( envelope -- )` はSSG engineの1tick。count加算後、現在reg11/12の16bit period以上ならcount0/state+1。period0/1は毎tick進む。stateはnativeと同じuint32 wrap。`SSG-ENVELOPE-COUNT@`、`STATE@`、`PERIOD@` はいずれも `( envelope -- value )` で診断値を返す。

`SSG-ENVELOPE-RETRIGGER ( envelope -- )` はstateだけ0へ戻す。callerはreg13の書込みごとに、同値の再書込みでも呼ぶ。countは保持する。借用registerの値だけを見て同値writeを検出できないため、この通知を省略しない。OPN自動通知の接続は2476で行う。

`SSG-ENVELOPE-VOLUME ( envelope -- level )` はshapeのcontinue/attack/alternate/holdから0..31を返す。**native outputと同じく、hold終了時は内部stateを32へclampする副作用がある。** clock後の標本生成で呼ぶ。繰返し形状ではstateを戻さず32段/64段の反転を参照する。生stateが進むことと、保持される音量が進むことは区別する。

`SSG-OUTPUT ( noise-bit envelope-level ch tone -- amplitude )` はtone moduleの純粋な合成getter。envelope-levelを0..31で検証し、raw volume bit4が1ならこのlevel、0なら固定音量を選ぶ。tone/noise gateとのANDと振幅表は共通。従来の `SSG-FIXED-OUTPUT` はEG選択の明示拒否を維持する。null/未初期化contextは−9070、不正level等は−9071。実inputclock/標本保持/OPN自動reset・write通知/PCM/hostaudioは後続。

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/audio/ssg-envelope.fs
```

固定Sigma0.15.3で328,400 checks成功。shape raw256値×state0..256を独立した形状別区分式で検査し、全65536periodの初回tick、retrigger/counter保持、同値retrigger、途中period変更、uint32wrap、reset/独立context、全32level×3ch合成と失敗時不変を確認した。native照合は2603で行い、ここで実機確認済みとはしない。
