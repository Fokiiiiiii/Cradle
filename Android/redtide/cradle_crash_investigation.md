# RedTide Android クラッシュ調査記録

対象: JP `com.herogame.gplay.punishing.grayraven.jp` 7.0.0.1795736468、非 root Android 16。合格条件はローカル接続パッチ済み APK が15分以上動作すること。作業ブランチは `work/shield-selective-threads`。この文書では事実と仮説を分ける。

## 確認済みの再現

- `debug.redtide.probe_anogs=0`、`sig=1 vm=1 f6=0 nop=4` の実機実行は22:16:55→22:20:40（約3分45秒）に `SIGSEGV`。URL フックのルーティングログあり。
- 共通 inline hook の先頭4バイト分岐方式を導入しても、22:23:12→22:29:58（約6分46秒）で複数スレッドに `SIGSEGV`。15分未達。
- `FIRST_FAULT` トラップは CrashSight のハンドラが戻った後に同じ故障命令を再実行し、ログを無限に増やしてフリーズさせた。既定で無効、opt-in 時は `SA_RESETHAND` としたが、トラップ無効でも22:32:51→22:37:34（約4分44秒）に再クラッシュ。トラップは元のクラッシュ原因ではない。
- `probe_anogs=1` の固定オフセット診断では `ANOGS_PROBE installed` の後に呼出しログなく Scudo エラーが早期発生。通常検証では無効。

## バイナリ全域走査

- Colab CLI CPU 8基・High-RAM 51 GiB を使用。`libanogs_orig.so` SHA-256 `5e9914e38fd626d1aab8e17b74fa1717583b103ba47a978c4fc20c90a9914b60` の .text 全体、16,071 FDE 関数と直接 BL 63,649箇所を走査した。
- `libanogs_orig.so+0x3247c0` は関数 `0x3247a4` 内の空きリスト先頭の参照。`+0x2f66c0` と `+0x2f67a8` も別の空きリストからのポップ。破損の書込元は未特定。
- フック検知文字列4種は `0x4b080c` の関数に集まり、`0x4b03c0` → JNI dispatcher `0x1ce2e0` へ至る。直接の `abort`/メモリ破壊経路は確認できていない。関数ポインタなどの間接経路は未確認。

## fb0 関数ポインタ表の仮説

- `libanort.so` SHA-256 `74ee82a443cc97790df464dc8ed7741eaa2a75d598766dd87ffd8bd216b115e1` の `0x12275c` は `.rodata+0x16a248` の8バイト `00 01 02 03 04 05 06 07` を読む。鍵が時間で回転する仮説は静的には否定された。
- `0x120f58` は0x58バイトの表を確保し、`0x120fc4`→`0x122588`/`0x12260c` で8個の10バイトスロットを符号化ゼロで初期化する。`0x121008` は選択インデックスを進め、渡された関数ポインタを選択スロットへ符号化して書く。
- `.text` 全域の `B`/`BL`/`ADR`、ELF relocation、`.data`/`.rodata` の関数ポインタ値を調べた範囲では、`0x121008` への参照は初期化中の2箇所だけ。別経路での実行時更新を完全には排除できないが、追加の静的参照は見つかっていない。
- 従来の `watch_thread` は選択スロット1個だけ復号・チェックした後、8個すべてを `my_syscall` へ変更していた。
- 2026-12-19 23:01:37 JST、PID 11622 のパッチ前実測は `index=2 valid=0x04 same=0x04`。8スロットのうち選択中の1個だけが有効で、その1個だけが選択した元関数を持つ。従来パッチが残り7個まで非ゼロに変更していたことは実測で確認された。選択スロットだけを変更する A/B でも約4分45秒でクラッシュしたため、従来の8スロット一括変更はこの遅延クラッシュの単独原因ではない。

## 現在の検証候補

- C++ で選択中の1スロットだけを書き換える版をローカルビルド済み。SHA-256 `c30885ea1bf8889a8a975b968114da8014802b2335ecdb16cbde101dde186cb2` を launcher の外部 shield ファイルへ配置済み。Cradle ランチャーで再署名し、インストール済み `libanogs.so` の SHA-256 一致を確認。23:01:37 JST に PID 11622 で起動。
- `debug.redtide.probe_fb0=1` はパッチ前の valid/same mask と、パッチ後のインデックス・表変更を100 msごとに確認する。23:01:37 起動の PID 11622 は23:06:21 に CrashSight が SIGSEGV を捕捉し、23:06:22 に終了した（約4分45秒）。最後の heartbeat は起動270秒、`index=2 seen=0x04 changed=0`。監視中に `new_index`、`slot_changed`、`table_changed` は記録されなかった。直前約14秒での未記録変化は完全には排除できない。
- 15分成功の証明には同じ PID の継続と実際の画面応答を確認する。単に PID が残るだけでは成功としない。1スロット版は失敗したため次の原因仮説が必要。

## シグナル初期化パッチの範囲

- 現行 C++ の `find_anort_fault_initializer` は `libanort.so+0xe2c5c` を見つけ、先頭を `mov w0,#0; ret` にする。Colab の FDE/逆アセンブルではこの関数は304バイト、直接呼出し元は `0xe1d98`、`0x13ae48`、`0x13e224`。早期 return はシグナル登録以外の分岐・callback・`munmap`・戻り値生成も飛ばす。これが5分クラッシュの原因かは未検証。
- 関数内の `+0xe2d30` は `w0=0x86`（rt_sigaction syscall番号）を設定した後の `blr x19`。既存の `main` 実装はこの1命令だけを成功値設定へ置換する。8命令シグネチャを現行 `libanort.so` の `.text` 全域で走査すると一致は `+0xe2d30` の1箇所だけ。次の A/B は `vm=1 f6=0 nop=4` と URL フックを維持し、この1命令パッチへ変更する。

- `+0xe2d30` を単に NOP にすると直前の `w0=0x86` が残り、`+0xe2d34` の `cbnz` が失敗経路へ進む。成功値 `0` を書く命令が必要。
- `VM` 入口 `+0x137f30` の先 `+0x137cc0` は初期化・間接呼出し・作業領域の解放を含む。初回 sleep で永久停止すると cleanup も走らない。`de92c` worker の下流には mutex を使う処理があるが、観測された `destroying mutex with owner` と同一 mutex かは未確認。

- 2026-12-19 23:19:44 JST、関数全体の早期 return を1命令パッチへ変更した候補（shield SHA-256 `6b2cdd82dedc8ed43463a8d8ebf40e29a0715c0814e65e60110b447cd298d239`）を Cradle ランチャーで再署名・更新。端末のインストール済み `libanogs.so` のハッシュ一致を確認した。PID 16077 のログで `skipped libanort signal registration call rva=0xe2d30`、`vm=1 f6=0 nop=4`、ローカル URL hook を確認。15分試験中。

## VM / de92c の追加静的調査

- VM worker の経路は `+0x137f30 → +0x137cc0 → +0x137804 → +0x1378a0 → +0x137984`。`+0x1379e8` の間接呼出しが `vm_main.img` / `vm_hb.img` 由来の処理を実行する。opcode表 `+0x164b00` は `+0x1411dc` を指し、VM状態番号に応じた syscall 経路がある。12秒時点の SIGSEGV に対応する opcode は未特定。
- `de92c` の報告呼出し `+0xdebdc` / `+0xdec8c` は `sub_df7b0 → sub_1472c8` に至る。後者は同じオブジェクトの `+0x50` mutex を lock し、別 worker を開始する。破棄関数 `+0x147244` は同じ mutex を destroy する。過去の `destroying mutex with owner` と整合するが、実測した mutex と同一かは未確認。
- `+0x120d20` / `+0x120e18` の整合性失敗分岐は `kill(getpid(), 9)`、つまり SIGKILL。観測した SIGSEGV の直接経路とみなさない。

## pthread_create フックの公開順序（2026-12-19）

- 以前の実装はフックを有効化した後で元関数のポインタを保存していた。並行呼出しがその間に入ると未設定の関数ポインタを呼ぶ競合がある。
- atomic 出力をフック設置に直接渡し、フック先を公開する前に元関数を保存するよう変更した。元関数の未設定時は `EAGAIN` を返す。
- 候補 shield SHA-256 `9800756d2e4bf654d0d8d0f7562759ecbaa7d3bcbb4e28d264cdc2ea38d69b5b` をランチャーで再署名して更新。23:47:27 起動の PID 21979 で VM 追跡とローカルへの URL 書き換えログを確認した。
- これは公開順序の競合の修正。以前の約5分クラッシュとの因果関係と15分の実動作は未検証。SIGTRAP の発生 PC も未取得。

- 2026-12-19 23:47:27 起動の PID 21979 は23:52:10に CrashSight が SIGSEGV を捕捉し、23:52:12に終了（約4分45秒）。記録された最終シグナルは UnityGfxDeviceW の SI_TKILL で、先行する SIGSEGV の PC は未取得。ポインタ表は起動270秒時点で index=2、changed=0。
- したがって pthread_create の公開順序修正単独では15分動作に達していない。SIGTRAP の発生 PC と最初のメモリ破損箇所は未特定。
- 実機の package flags には DEBUGGABLE がない。非 root 端末での attach 条件に影響するため、再署名の際は debug 設定を実測する。

## SIGTRAP worker の VM 経路

- Kuna による静的逆コンパイルでは `libanort.so+0x138344` は `sub_137cc0(a0, 2)` を呼び、その先は `+0x137804 → +0x1378a0 → +0x137984`。後者は状態に応じて命令テーブル経由で関数を間接呼出しする。
- `+0x138344` から直接呼出しで4段たどった範囲に `BRK` は見つからなかった。間接呼出し先は網羅できておらず、2026-12-19 23:24:27 の SIGTRAP の PC・発生源・後続 SIGSEGV との因果関係は未確認。

## debuggable の比較試験

- 2026-12-19 23:58 JST、導入済み Cradle ランチャーのローカルデバッグモードを有効化し、同じ署名で APK を上書き更新。`dumpsys package` に `DEBUGGABLE`、`run-as` 成功、インストール済み shield の SHA-256 `9800756d2e4bf654d0d8d0f7562759ecbaa7d3bcbb4e28d264cdc2ea38d69b5b` 一致を確認。
- PID 24813 を23:58:35に起動。VM、F6、NOP、URL フックの起動ログを確認。デバッガ未接続で観察中。debuggable 設定が動作を変化させる可能性があり、非 debuggable および debugger 接続時の結果と区別する。

- デバッガ未接続の `debuggable` 有効試験では、PID 24813 は 23:58:35 起動、00:03:17 に CrashSight が SIGSEGV を捕捉（約4分42秒）。最終ログは別スレッドの SI_TKILL で、一次 PC は未取得。非 debuggable の直前試験と近い時間で再現したが、各1回であり安定性の同等性は未証明。

## SIGTRAP の候補命令（2026-12-20）

- Colab で `libanort.so` の実行コード全域を走査したところ、`BRK #1` は `+0xeb720`、`+0x11c708`、`+0x124e3c` の3箇所だった。静的な直接呼出しと末尾分岐（`BL`・`B`）で `+0x138344` から到達できる340関数にはこれらを含まない。
- VM の間接呼出しや実行時生成コードはこの走査範囲に含まれず、実際の SIGTRAP の原因・PC は未特定。上記3箇所を候補リストとしてのみ扱う。

- デバッガ未接続試験で SIGSEGV 後に再起動した PID 26105 に LLDB を接続した際、ランタイム内の fault address 0 の SIGSEGV で停止し、プロセスが再起動した。この停止を今回の原因とは判定していない。
- 次の PID 26417 はバックグラウンドのまま LLDB に接続されており、00:08:30 まで SIGTRAP 停止記録なし。前面への切替時に SIGPWR で停止した。前面での安定動作とは扱わない。

## libanogs_orig の VM 書込み時クラッシュ

- PID 16077 の `+0x1f2b30` は `strb w3,[x8,x20]`。CrashSight のレジスタ記録は `x8=0x0000007dcade9000`、`x20=0x6c718f2c1f8c5450` だった。Kuna の逆コンパイルでは `+0x1f2a28` は VM 状態から書込み先のオフセットを計算し、状態内の領域ベースに加算して1バイトを書き込む処理に見える。
- 当該時点の命令語 `x0=0x15018008` を `+0x1f2a28` の実装に沿って解釈すると、mode=1、VMのbaseレジスタ=0、即値=96、ソースレジスタ=8。`x20` の異常値から96を引いた `0x6c718f2c1f8c53f0` は記録された `x9` と一致し、VM側の参照値が書込み前にすでに異常な値だったことを示す。`x8+x20` の下位56ビットは実際の fault address と一致する。
- この観測は書込み直前の状態を示す。VMレジスタへ値を設定した処理と、他のライブラリで起きた SIGSEGV との関係は未特定。逆コンパイルは推定であり、一次のメモリ破損地点を示すものではない。
- LLDB 接続の PID 26417 はランチャーを前面とするバックグラウンドプロセスで、15分ゲーム試験に数えない。前面へ出す際に `SIGPWR` で LLDB が停止し、プロセスは終了した。次の試行はゲーム画面が前面の PID 27796 に接続し、`SIGPWR` と `SIGSEGV` をアプリへ通しつつ `SIGTRAP` を観測する。

- `libanogs_orig.so+0x1e622c` の逆コンパイルでは、VM の命令位置を4で割った値を使い、同じ位置の命令語と処理関数を取得して呼び出す。`+0x1f2a28` はこのディスパッチ先の1つであることがクラッシュ時の戻り先 `+0x1e630c` と整合する。レジスタ0の直前の代入命令はまだ特定していない。

## LLDB による SIGTRAP 取得の試行（2026-12-20）

- デバッガ未接続の debuggable PID 24813 は約4分42秒で SIGSEGV が記録され終了した。
- 自動再起動した PID 26417 に LLDB を接続したが、実際はランチャーが前面だった。ゲーム画面を出した時の `SIGPWR` で LLDB が停止し、プロセスは終了した。動作時間はゲームの安定性の証拠にならない。
- ゲーム画面を前面にして PID 27796 へ接続し、`SIGPWR` と `SIGSEGV` を通して `SIGTRAP` を待ったが、複数スレッドで `SIGXCPU` が発生し LLDB が停止・終了した。
- PID 29164 でゲームを前面にして、全シグナルを通す一括設定を試したが LLDB コマンドは exit 1。対象シグナルの PC は取得できなかった。エラーの詳細は出力が切り詰められたため不明。この接続方法のままではランタイムのシグナルで計測が中断される。

## VM レジスタ0の設定元候補

- `libanogs_orig.so+0x1e622c` は VM context `+0x178` をゲスト命令領域、`+0x108` をゲスト命令位置として使い、`+0x190` が示す構造体の `+0x68` にあるハンドラ表から関数を選ぶ。前回 `+0x1f2b30` で停止した際、`x19`/`x1` が VM context を示していた。
- 静的な書込み候補には `+0x1f04a4`（条件によりメモリから64-bit読込み）、`+0x1edee8`（VM位置に基づく値）、`+0x1f0780`（1-byte読込み）がある。後者の直接値は0〜255で、観測した大きな値を単独では作れない。opcodeによって宛先が変わるため、静的候補のみでは最後の設定元は特定できない。
- 次に該当 VM で停止できた場合、context の先頭、`+0x108`、`+0x178`、`+0x190` と前後のゲスト命令を、メモリ範囲を確認した上で採取する。実際の実行順は未取得。

## LLDB のランタイムシグナル

- 最初の接続時に SIGSEGV で停止した PC `0x6a3ad3a4` は、別実行で読んだメモリマップの `[anon_shmem:dalvik-jit-code-cache]` 範囲 `0x6a363000–0x6c363000` と重なる。fault address は `0`。同じ実行の maps は未保存であり、この一致だけで通常のランタイム処理だったとは断定できない。
- PID 29668 の対話型 LLDB で SIGSEGV、SIGPWR、SIGXCPU を通し、SIGTRAP を停止する設定を確認した。ゲーム画面が前面の状態で観察中。SIGSEGV を通しているため、一次 SIGSEGV の PC を止めて取得する設定ではない。

## LLDB の JIT null 参照フィルタ（2026-12-20）

- PID 31014 の実行時 `/proc/31014/maps` から取得した JIT 範囲 `0x6a363000–0x6c363000` を用い、LLDB の停止フックで「SIGSEGV・fault address 0・PC がこの JIT 範囲」の3条件が揃う場合のみ自動継続する設定を試行。SIGPWR と SIGXCPU はアプリへ通し、SIGTRAP とその他の SIGSEGV は停止対象。
- このフィルタは Mac 側の LLDB セッション用でゲームの C++ パッチではない。JIT の null 参照を自動通過させるため、その範囲内で起きた実際の異常も見逃し得る。範囲の取得に失敗した場合は自動通過しない。
- 初期の複数の JIT null 参照は自動継続でき、ゲーム画面に到達した。停止処理により起動が遅くなったため、この実行を15分安定性の証明には使わない。対象の SIGTRAP または SIGSEGV の PC は引き続き取得待ち。

## LLDB による一次 SIGSEGV の観測（2026-12-20）

- PID 31014 をゲーム画面で実行し、LLDB で `SIGTRAP` と `SIGSEGV` を停止対象とした。JIT 領域の fault address `0` だけを自動通過させ、21件を通過させた後、`UnityGfxDeviceW`（TID 31689）の `SIGSEGV` で停止した。デバッガ接続による時間や挙動への影響は未評価。
- 停止 PC `0x7dc0d00b1c` は当該プロセスの maps と照合すると `/system/lib64/libgui.so+0xc5b1c`。命令は `ldr x8,[x8]` で、直前の `ldr x8,[x0]` が読み込んだ `x8=0x7e0e2976a57b9080` が fault address と一致した。
- `x0` が指すメモリは読み取り可能で、その先頭8バイトは不正なポインタ値 `0x7e0e2976a57b9080` だった。これは異常値を読み取った時点を示すが、その値を設定したスレッドや命令は分からない。
- スタックは `libgui.so` を経由して描画処理に至る。直前に `libanort.so+0x1384bc` worker の開始が記録されたが、その worker とポインタ破損の因果は未確認。今回 LLDB は SIGTRAP で停止していない。
- レジスタ・スタックと maps を取得後に LLDB を detach し、停止状態を解除した。ゲームは別 PID で再起動した。この実行はデバッガ干渉があるため15分の安定性試験に使わない。

## libgui listener lifetime の特定

- 実機の `/system/lib64/libgui.so` は SHA-256 `1966d9314faff063564ae8e40c30c1693c6695f0a3f2b4aee3d56c47b57a9cf1`、Build ID `c66195916e207db5e98526c43954aec8`。
- 一次 PC `+0xc5b1c` は `android::ConsumerBase::onFrameAvailable(android::BufferItem const&)` の `ldr x8,[x8]`。直前に `x0` へ保存 listener を読み、listener の vtable を読み込んでいる。
- `+0xc61e0` は `android::ConsumerBase::setFrameAvailableListener(android::wp<...> const&)`。mutex を取得し、weak listener の実体と weakref を `ConsumerBase+0x58/+0x60` に交換してから unlock する。Kuna の relocation xref は `+0x1827e0`。直接の静的 caller は解決できず、vtable/動的経路。
- `setFrameAvailableListener` の PLT は `+0x159088`。実機と同じ Build ID の `libgui.so` では、直接 BL 呼出しが `+0xb3c1c` と `+0xb47fc` にあり、両方とも `BLASTBufferQueue` constructor（C2/C1）から自身を weak listener として登録する。正常時に読んだ vtable `0x7dc0d9fe20` は libgui base `0x7dc0c3b000` + vtable `0x164e08` + ABI offset `0x18` と一致した。
- 先の監視対象 listener `0xb400007c4bceffe0` と過去の fatal 時 listener `0xb400007c4bcf2000` は `0x2020` 離れた別オブジェクト。前回の watchpoint が発火しなかった理由と整合する。破損が write/UAF のどちらか、fatal 時に同じ種類の queue だったかは未確定。
- 次の実測では setter 到達時に `ConsumerBase` と listener 実体を記録し、listener 先頭8byteへの hardware watchpoint を設定して、vtable を壊した書込み元 PC を取得する。PC固定フックは追加しない。
- LLDB にローカル `libgui.so` を `target modules add` した操作はデバッガ自体がクラッシュした。動的ロードベースへ直接ブレークポイントを置く方式へ切り替える。

## FrameAvailableListener の hardware watchpoint（2026-12-20）

- PID 8181 の `/proc/8181/maps` と、端末と同じ Build ID `c66195916e207db5e98526c43954aec8` の `libgui.so` の動的シンボルから `ConsumerBase::onFrameAvailable` を実行時に解決し、hardware breakpoint で停止した。
- その時の `ConsumerBase` は `0xb400007b2bc237d0`、`+0x58` の listener は `0xb400007c4bceffe0`。listener 先頭の値 `0x0000007dc0d9fe20` は、今回問題になっている無効値とは異なる。これが後でクラッシュする listener と同一かは未確認。
- listener 先頭8バイトに書込み hardware watchpoint 1 を設定し、実行を再開した。LLDB は4本の hardware watchpoint をサポートすると報告。作成時に表示した `new value` は初期値表示であり、後続の書込み捕捉とは扱わない。
- 監視はこの1インスタンスへの CPU 書込みが対象。別 listener、破棄後の再利用、DMA、既に起きた破損は検出できない。デバッガ接続と停止は動作タイミングに影響し得る。

- hardware watchpoint 設定後の実行では LLDB が明示的な watchpoint write stop を返さず、ゲームは後に終了した。従って、この試行では listener 先頭の書き込み元は特定できていない。watchpoint 作成直後の表示値をヒットと取り違えない。
## VM レジスタ0の動的追跡（2026-12-20）

- PID 12756 の前面実行に LLDB を接続し、JIT 領域で fault address=0 の SIGSEGV を通過させた後、最初の非 JIT fault を捕捉した。プロセス uptime は329秒、TID 12799（Thread-125）。runtime PC `0x7a76032b30` は maps 基準 `0x7a75e40000 + 0x1f2b30` と一致し、`libanogs_orig.so+0x1f2b30` の `strb w3,[x8,x20]` だった。fault address は `0xf7549885d2a6e740`。
- 停止時の `x0=0x15018008`、context `x19=x1=0xb400007b7bcea2b0`、`x8=0x7dcab5d000`、`x9=0xf754980807f116e0`、`x20=0xf754980807f11740`。context の `+0x108=0x69dc` と `+0x178=0x7dcab5d000` から取った命令語は `0x15018008` と一致。VM レジスタ0を base に即値 `0x60` を足した場所へ1byte書こうとしており、異常な base は書込み前に既に存在した。CrashSight が捕捉した後、01:15:02に同じ PID が `SIGSEGV/SI_TKILL` で終了した。
- PID 15254 はゲーム画面表示後に接続。`sub_1f2a28` 入口で context `0xb400007b7bcf2860` を得て先頭8byte（VM r0）に hardware write watchpoint を設定した。watchpoint が `libanogs_orig.so+0x1eda38` で停止。Kuna の静的疑似コードではこの位置は `sub_1ed9d0`（VM immediate-add）。`x0=0xdd8643e0`、宛先 index `w9=0`、旧値 `0x43670`、書込み予定値 `x10=0x436d0` で、差分 `+0x60` と opcode の即値が一致した。この hit は通常の値更新で、クラッシュ時の不正ポインタ設定元ではない。ハードウェア watchpoint が書込み元 PC を捕捉できることは実証できた。
- PID 15254 の同じ watchpoint は、通常の r0 更新（値 `0x436d0`、`0x43480`）を捕捉。続く `libanogs_orig.so+0x1f6a28` 停止では直前の `+0x1f6a24: str x8,[x0]` が旧値 `0x43480` を guest buffer base `0x7dcab5d000` でアドレス化し、r0=`0x7dcaba0480` にした。Kuna 疑似コードの `sub_1f69e0` は非ゼロ値へ `context+0x178` を加える処理で、この高値は guest buffer 内の正当な pointer と確認した。次に、r0 が `0x7dcaba0480` から `0x4a2f037b1b1200a4` へ変わる書込みを捕捉した。`0x7dcaba0480` は guest buffer `0x7dcab5d000` の offset `0x43480` に当たり、`/proc/15254/maps` では guest buffer が `0x7dcab5d000–0x7dcaba1000`。新しい値はその領域外。
- 更新直後の PC `libanogs_orig.so+0x1f59c8` は1命令前の `+0x1f59c4: str x1,[x0]` の次。静的疑似コードの `sub_1f59c4(a0,a1)` は `*a0=a1` なので、これは r0 へ値を格納する末端 helper と特定できた。停止時は `x0=context=0xb400007b7bcf2860`、`x1=0x4a2f037b1b1200a4`、guest PC `context+0x108=0x295d8`、guest buffer `context+0x178=0x7dcab5d000`。LR は `libanogs_orig.so+0x1f5238` で、その直前 `+0x1f5234` は `blr x1`。戻り先までは確認できたが、値を作った上流 opcode/関数はまだ未特定。
- PID 15254 はその後 LLDB 接続が lost connection となり、`pidof` でプロセスが消えた。今回分の crash buffer/tombstone は取得できず、最終終了シグナルと `SIGTRAP` PC は不明。LLDB 接続中の試行は15分安定性の証明に使わない。
- 再試行 PID 19890 はゲーム画面表示後に LLDB 接続。`libanogs_orig.so` runtime base `0x7a73c15000` を maps で確認し、`+0x1f59c4` で `x1` が非canonicalな高値の場合だけ停止する条件付き hardware breakpoint と、`+0x1f2b30` の異常オフセット停止を設定。SIGSEGV/SIGBUS/SIGQUIT はアプリへ通し、SIGTRAP は停止対象。2026-12-20 02:05 JST の確認で PID 19890 は uptime 16:14、topResumedActivity はゲームの `MainActivity`、LLDB の `process status` は running。条件付き breakpoint と SIGTRAP は未発火で、この LLDB 接続試験では15分超の fatal signal を確認していない。ただしプレイ中の状態かは未確認で、LLDB接続の影響もあるため通常動作の15分成功とは扱わない。
- `sub_1e622c` の静的解析で求めた handler table 式を PID 28352 の停止で動的に照合。context `0xb400007b7bcef8f0`、guest PC `0xb028`、命令 `0xc980827f`、context+0x178=`0x7dcab5d000`。context+0x190 の root `0xb400007b2bc13a10`、root+0x68 の table base `0xb400007b287d62e0`、index `pc>>2=0x2c0a` の entry `0xb400007b287ec330` は runtime `0x7a7602fa28`、すなわち `libanogs_orig.so+0x1f2a28`。この crash store handler の動的特定は成功。
- PID 30785 で wrapper `libanogs_orig+0x1f5234` を `x3==0xb024` 条件で停止。x1 target `0x7a762d8bcc` はこの PID の maps base `0x7a76004000` から `+0x2d4bcc` の `sub_2d4bcc`。Kuna 疑似コードは `sub_1f5980(context,0)` で r0 を読み、`sub_1f8070(context+0x198,r0)` へ渡す処理と示す。つまり guest PC `0xb024` の branch/call は、既に設定済みの r0 を cache/tree へ渡す consumer で、r0 を作った handler ではない。
- 同じ guest block の PC `0xb028` は dispatch entry `libanogs_orig+0x1f2a28` の1-byte store handler。opcode `0xc980827f` の base index は bits 5–9=`19`、実測 `x9=0xb3fffffef1127ba0`（VM r19）、offset は `+0x20`。`x8=0x7dcab5d000` と加算した実効アドレス `0xb400007cbbc84bc0` の tag を外すと `0x7cbbc84bc0` で、Scudo primary map `0x7cbbcb3000–0x7cbf7b3000` より手前の unmapped 領域。書込み先が無効であることは確認できたが、r19 を最後に設定した guest handler は未特定。PID 12756 の別 fault では同じ handler が VM r0 を使っており、register index は opcode ごとに異なる。
- 次は `sub_1e622c` の最初の VM dispatch で context+0 を監視し、r0 の書込み元 PC で handler table entry と guest opcode を採る。fault 後の store breakpoint では間に合わない。PID 30785 は detach 後 `TracerPid: 0`、ゲーム MainActivity 前面で生存を確認。

- PID 24848 の条件付き LLDB 計測中にユーザーからクライアントのフリーズ報告。LLDB で `process detach` を実行後、`pidof` は同 PID、`/proc/24848/status` は `TracerPid: 0` と `State: S (sleeping)`、前面 activity はゲーム `MainActivity`。ptrace 停止は解除されプロセスは生存している。画面のタッチ応答は目視確認していないため、UI が復帰したかは未確認。

- 2026-12-20 02:41:57 の tombstone_13 は PID 30785 / TID 31086 `UnityGfxDeviceW`、process uptime 468秒、`SIGSEGV/SI_TKILL`。PC `0x003f5f390e57bcf0` は maps 上で未解決、backtrace は `eglSubDriverAndroid.so`、Adreno `libGLESv2_adreno.so`、`libunity.so`、および `libgui.so+0xbcd20`（`BLASTBufferQueue::makeTransactionCallbackThunk()::$_0::__clone`）を通る。CrashSight が再送した終了シグナルの tombstone で、一次 fault PC/原因関数は示さない。
- 2026-12-20 の PID 7029 では、ゲーム画面後に VM dispatcher `sub_1e622c` 入口で停止し、context `0xb400007b7bcef8f0`、guest base `0x7dcab5d000`、guest PC `0x120`、初期 r0=`1` を取得。context+0 の hardware write watchpoint と、通常値/実マップ内 pointer を自動再開する LLDB host-side stop hook を設定した。加えて `sub_1f59c4` の非canonical高値と `sub_1f2b30` の異常offsetに条件付き breakpoint を設定し、通常 SIGSEGV/SIGBUS はアプリへ通し SIGTRAP は停止する。ゲーム/APK のソースや binary は変更していない。

- PID 7029 の dispatcher watchpoint 試行では、`sub_1e622c` 入口の context `0xb400007b7bcef8f0`、guest base `0x7dcab5d000`、PC `0x120`、r0=`1` を取得し、r0 監視を設定した。watchpoint は `sub_1f59c4` 入口で x1=`0` の clear に停止した時点で、r0 はまだ `1`。LLDB stop hook はこの通常 write を自動継続できず、異常値の setter は捕捉していない。
- PID 7029 の LLDB detach 後、03:10:45 に CrashSight が SIGQUIT(3)、SIGTRAP(5) を記録し、続いて `SIGSEGV/SI_TKILL` で PID が終了。これは detach に伴う計測干渉と一致し、一次 fault PC は得られていない。LLDB の SIGTRAP は今後この環境では通常クラッシュと区別して扱う。

- PID 11342 の初回 VM context `0xb400007b7bcf2410` で、r19（context+`0x98`）への hardware watchpoint を設置。guest PC `0xb008` の命令 `0xc9029293` は dispatch table 上 `sub_1f05c0`（64-bit memory load、宛先 index 19）へ対応し、実測では r19 に `0` を書いた。これは上流候補の動的経路確認だが、異常値 setter ではない。`sub_1f05c0` の出力が非canonical高値の時だけ止める breakpoint も設定し、PID uptime 7分時点まで未発火。

- 2026-12-20 03:16:54 の tombstone_15 は PID 9102 / TID 9166 `Thread-29` の一次 `SIGSEGV/SEGV_MAPERR`、fault addr `0xca4e1f30b3195290`。PC `libanogs_orig.so+0x2f67a8` は size-class `0x30` の custom pool `sub_2f676c` 内 `ldr x8,[x8]`（freelist head の次 node 読込み）。caller `+0x2f6290` は size `0x30` allocation、`+0x1f81ac` は tree node insertion から allocator を呼び、上位は `+0x1f7d00` / `+0x1f5b04` / indirect wrapper `+0x1f5234`。クラッシュ時に freelist pointer が壊れていたことは確定したが、これを書いた関数と VM r19 out-of-range store との因果は未確定。
## Git とデータ

- 既存の未コミット変更、端末のアプリデータ、秘密情報を保護する。診断以外の生成物を Git に含めない。
- URL ローカル書き換えは必須。シールドの必要部分を維持する。
- ワイヤレス ADB 時は端末が非充電で、`stay_on_while_plugged_in=15` は効かずロック画面へ移行した。15分試験用に `screen_off_timeout` を元の `600000` ms から `2147483647` ms へ変更し、端末を起こした。ユーザーが解除するまでは維持する。

## VM レジスタ r19 の追跡再開と LLDB 誤停止（2026-12-20）

- PID 15243 に LLDB を接続し、`libanogs_orig.so` の runtime base `0x7a74230000`、dispatcher context `0xb400007b7bcf0a30` を確認。r19 は context+`0x98`（`0xb400007b7bcf0ac8`）にあり、計測開始時の値は `1`。
- r19 の hardware watchpoint は guest PC `0xb008`、opcode `0xc9029293` の load handler `sub_1f05c0`（native `+0x1f0690`）で停止し、r19 に `0` を書いた。これは通常値で、異常値の設定元ではない。先行 PID 11342 の観測と一致する。
- 条件付き breakpoint `+0x1f59c4` は Thread-64 で停止したが、停止時の `x1=0x5dd3`、guest PC `context+0x108=0xd0`、guest base `context+0x178=0x7dcab5d000`、r19=`1`。登録条件式を同じ停止点で評価すると `false` だった。条件に合わない通常値でも停止したため、この LLDB 条件付き hardware breakpoint では値の絞り込みが機能していない。
- breakpoint 2〜7 の無効化コマンドは、存在しない breakpoint ID 5 でエラーになった。直後に `process continue` を実行すると LLDB は PID 15243 が status 11（SIGSEGV）で終了したと報告し、ADB の `/proc/15243/status` も消失を確認。終了直前の一次 fault PC と tombstone はこの PIDについて取得できておらず、通常クラッシュかデバッガ干渉かは判定できない。
- この試行で upstream setter は特定できていない。次回は false 条件でプロセスが止まらないことを先に検証し、通常値で停止する設定をゲームに再適用しない。URL 書き換えと必要な shield は維持する。

## VM メモリダンプとオフライン命令・呼出先デコード（2026-12-20）

- 停止していた前回の LLDB タスク（`task-612`）および端末上の `lldb-server` を強制終了し、対象プロセスへ `SIGCONT` を送って停止状態を解除した。その後 `dump_bst.py` を `debugger.SetAsync(False)`・20 秒 watchdog timer・`SIGCONT`/`SIGSTOP` を含む主要シグナルの通過設定へ修正し、再起動した PID 29338（`libanogs_orig.so` base `0x7a7701e000`、`TARGET=0x7a77204300` = `base+0x1e6300`）で TID 29375 を停止して `vm_calls.json`（`vm_branches=2645`, `native_calls=2211`, 176 個の固有ネイティブ RVA）、`vm_context_bst.bin`（4096 B）、`vm_guest_bst.bin`（331776 B）、`vm_maps_bst.txt` を 14 秒で正常採取・detach した。
- `vm_context_bst.bin`（`ctx_guest_pc=0x120`, `ctx_guest_base=0x7dcab5d000`, `ctx_stack_off=0x43d80`）および以前の `vm_context.bin` のいずれでも `ctx+0x3f8 == 0` であり、`0x1ecffc`（読込み）・`0x1f27d8`（書込み）・`0x1f2a28`（1-byte 書込み）はすべて境界検査を伴う分岐（`0x1f9690` / `0x1f9f84`）を通らず、直接 `*(guest_base + guest_reg + offset)` をアクセスする経路を取ることが静的逆アセンブルで確認できた。
- `guest PC 0x295d8`（PID 15254 の `r0` watchpoint 捕捉箇所）をデコードした結果、直前の `0x295c4..0x295c8`（`ADRP` + `ADD`）はゲスト文字列 `0x310f`（`"ec_mult"`）を `r0` に設定し、`0x295d8` は `libanogs_orig.so+0x2d40f4` を呼んでいた。`0x2d40f4` は `0x1f5980(ctx, 0)` で関数名文字列、`0x1f5954` で raw `r1..r6` を取得し、`0x1eb154(root_obj, name)` で `".text.shellcode_%s"`（`.rodata` `0xa1112`、`0x1ec5bc` で復号）+ CRC32（`0x309a68`）により `[root_obj+0x88]` の BST を検索して `blr x8` で呼び出し、戻り値 `x0` 全体（64-bit）を `0x1f59c4` 経由で `guest_base` 減算なしに `ctx->r0` へ書く。続く `0x295dc` は `ADD x22, r26, r19, LSL #3` で `r0` を読まず、`0x295e0` が直ちに `MOV x0, r22` で `r0` を上書きするため、`0x295d8` での `r0=0x4a2f037b1b1200a4` は `0x2d40f4` 呼出し直後の生戻り値であり、ポインタ破壊やクラッシュ原因ではない。
- `guest PC 0x0aff8..0x0b044`（PID 28352 の `0x0b028` クラッシュ箇所、`r19=0xb3fffffef1127ba0`）をデコードした結果、`0x0aff8` は `vm_branches` 上 63 箇所から呼ばれる共通の遅延初期化ゲッタだった。`0x0b004..0x0b008` で `LDR x19, [0x1520]` を読み、`0x0b00c` は `CBNZ x19, 0x0b038` で非ゼロなら確保と `0x0b028` をスキップする（`vm_guest_bst.bin` では `0x1520` が `0x0`、`vm_guest.bin` では `0xb3fffffef1129a40` = Scudo heap ポインタ相当）。`[0x1520]==0` の場合、`0x0b010` `MOVZ w0, #0x28` → `0x0b014` `0x1f5adc`（`malloc(0x28)` → `0x1f7c78` → `0x324344` の `0x21..0x40` byte 空きリスト `0x324564`）→ `0x0b018` `MOV x19, r0` → `0x0b024` `0x2d4bcc`（`0x1f8070` → `0x1f8efc` で `[ctx+0x198]` RB-tree へ登録）を経て `0x0b028` `STRB x31, [r19, #0x20]` を実行し、`0x0b034` で `[0x1520]` へ格納する。`0x0b010..0x0b028` へ途中分岐する `vm_branches` エントリは存在しないため、`0x0b028` 到達時点で `r19` が unmapped 領域（`0xb400007cbbc84ba0`）を指していた現象は、直前の `0x0b014`（`0x324344` / `0x324564` の空きリスト）が不正ポインタを返したか、非ロック状態の `[0x1520]` 初期化またはプール破壊を受けた可能性が高い（仮説）。
- `guest PC 0x06950..0x06a0c`（PID 12756 の `0x069dc` クラッシュ箇所、`r0=0xf754980807f116e0`）は、VM 内サイズ別プールディスパッチャ `0x05dd8..0x06108` の `0x68` byte ノードプール関数だった。`0x06960` で `[r19+0x8]`（空きリスト先頭）を読み、空なら `0x0696c` で `0x3b0` byte を `0x1f5adc` 確保・`0x0697c` で `0x2d4bcc` 登録して `0x68` byte ノードへ分割し、`0x069d0` `LDR x0, [r19, #0x8]` の直後に `0x069dc` `STRB w8, [r0, #0x60]`（`w8=1`）で使用中フラグを書く。`0x05dd8..0x06a0c` および `0x0aff8` には VM 側のミューテックス等の排他命令が存在しない一方、ネイティブ側では VM ループ `0x1e60a8`（`0x1e6150` → `0x1e622c`）とは別に `0x27aa00`（呼出元 `0x27a8e8`, `0x27da90`, `0x2d4350`）が既存 `ctx` の 0x400 byte コピー（同一の `guest_base` `[ctx+0x178]` を共有）で `0x1e622c` へ入る経路を持つ。
- 既報のネイティブ側空きリスト系クラッシュ箇所（`libanogs_orig.so+0x2f67a8` = `0x2f61f0` の `0x21..0x30` バケット `0x2f676c`、同 `+0x3247c0` = `0x324344` の `0x801..0x1000` バケット `0x3247a4`、`libanort.so+0x111bb8` = `0x111b88`）および VM 内 `0x069dc`・`0x0b028` はいずれも固定長/サイズ別空きリストからのポップおよびノード初期化地点であり、VM の明示的 `!do crash` 経路（`0x0d1b8` → `0x0d21c` → `0x2d470c` → `0x2f2de4`: `sleep(10)` 後にランダムな `0x1000..0x1fff` 番地へ `br x0`）とは異なる機序である。

## GOT/PLT ガードページによる UAF の捕捉（2026-12-20）

- 現行端末（`ASUSAI2501B`、ARM64 Android 16、page size `4096`、`MemTotal` 約 11 GB）での `vm=0`、`first_fault=1`、`guard=0` ベースライン（PID 4481）では、起動約 12 秒（`14:24:53.146`）に `libanort.so+0x139128`（`addr=0xd000d7b0d4425`）、`libanort.so+0x111bb8`（`addr=0x900097b090c19`）、`libanogs_orig.so+0x3518fc`（`addr=0x2300232b23232b`）、`libGLESv2_adreno.so+0x25e984`（`addr=0x40004bb04cd28`）、`libart.so+0x26d70c`（`addr=0x2800282728cc60`）の複数スレッドが同時多発で `SIGSEGV`（`SEGV_MAPERR`）を起こした。Android `libsigchain` 下では `SA_RESETHAND` だけでは再実行が止まらず、同アドレスでのフォールトログが反復してリングバッファを押し流していた。
- これらの 5 箇所を `llvm-objdump` で逆アセンブルしたところ、いずれもオブジェクト／ノード先頭やリンクポインタを読み出した直後の参照（`libanort+0x139128`: `ldr w11,[x8,#0x18]`、`libanort+0x111bb8`: `strb w8,[x0,#0x10]`、`libanogs_orig+0x3518fc`: `ldrb w0,[x0,#0x8]`、`libGLESv2_adreno+0x25e984`: `ldr w11,[x12,#0x24]`、`libart+0x26d70c`: `ldr x8,[x8,#0x38]`）であり、共通してポインタの偶数バイト（byte 0, 2, 4, 6）のみが単一バイト値（`0x0d`, `0x09`, `0x23`, `0x04`, `0x28`）に置き換わり、奇数バイト（`0x7b`, `0x27`, `0x2b`, `0xbb` 等）や最上位タグが残存する破壊パターンを示した。
- `Android/redtide/src/shield.cpp` に、`FIRST_FAULT` 時の再入抑止・全レジスタ／`pipe2` 経由の周辺メモリダンプ／FP バックトレース採取、および `debug.redtide.guard=1` によるオプトインの GOT/PLT ガードページアロケータ（`libanogs_orig.so` と `libanort.so` の C アロケータを `PROT_NONE` ガードページ付き 8192 スロット隔離アリーナへ向け、他アプリ `.so` の `free`/`realloc` 経由で非対象ポインタの Scudo ミスマッチを回避）を実装（ローカルビルド SHA-256 `86b80e523c9e192c935a8357080d0267bf786c27f015a92fb753ae07d1728baa`、Cradle ランチャー経由で実機再配置・検証）。
- 実験 1（`vm=0`, `first_fault=1`, `guard=0`）では、PID 10761 が 11.97 秒（`libGLESv2_adreno.so+0x22a930`、`addr=0x1a001abb1ad73e`、続けて `libanogs_orig.so+0x3518fc`、`x0=0xb42100212b21ea21`）、再起動 PID 11336 が 10.51 秒（`VM thread` TID 11477、`libanort.so+0x139128`、`x8=0xb40c000c7b0c5b0c`、`[x0+0x10]=0xb400007b7bd4b968`）で再現した。`x19`・`x0` 等の上位構造体は有効であり、特定ポインタのみに偶数バイト上書きが起きていた。
- 実験 2（`vm=0`, `first_fault=1`, `guard=1`）では、`GUARD_GOT`（`libanogs_orig.so` 7 スロット、`libanort.so` 4 スロット、`fb=0`）有効化のもと、PID 11780（11.75 秒、`VM thread` TID 11846）と再起動 PID 12289（10.36 秒、`VM thread` TID 12345）の **両方が同一箇所で `SIGSEGV`（`code=2` `SEGV_ACCERR`）を起こし、`GUARD_HIT` が Use-After-Free を直接捕捉** した（他ライブラリのクラッシュは発生せず）：
  - 捕捉位置：`libanort.so+0x1447d8`（`strb w22, [x8, x0]`、VM の 1-byte store ハンドラ、呼出元 `0x1379ec → 0x1378f0 → 0x137868 → 0x137d8c → 0x11c79c`）
  - 対象ブロック：`size=1024`、`state=2`（`UAF_PAGE`）、確保元 `libanort.so+0x13e240`（VM `malloc` ラッパ `0x13e228`）、解放元 `libanort.so+0x142378`（同一スレッドによる直前解放、VM `free` ラッパ `0x13e25c`）
- **解釈（事実と仮説）**: `vm=0` の約 10〜12 秒クラッシュについては、`libanort.so` 内の VM が自身が確保・解放済み（`1024` バイト）のブロックへ `libanort.so+0x1447d8` から UAF 書込みを行っていることが実測で確認された。`guard=0`（通常 Scudo ヒープ）下では、解放済み 1024 バイト領域が他スレッド（`libart`・`libGLESv2_adreno`・`libanogs_orig`・`libanort`）に再利用された後で VM 側がそこへ書き込み、多スレッド同時の偶数バイト破壊に波及していた可能性が高い（仮説）。`vm=1` 下で発生する約 5 分クラッシュでも同様の解放後利用／境界破壊が `libanogs_orig.so` 等で起きているかを、引き続き `vm=1` + `guard=1` で実測中。
- 実験 3（`vm=1`, `first_fault=1`, `guard=1`、同一バイナリ SHA-256 `86b80e52...`、PID `12716`）は、`14:35:29` の起動後 `0x1384bc` スレッド開始（`14:39:12`）および `0x147788` / `0xde92c` / `0xe4030`（`14:40:39..14:41:10`）を通過し、**17 分 45 秒（`t=1063s`）時点まで `FIRST_FAULT`・`GUARD_HIT` なしで生存** した。`14:53` 時点でログインダイアログの閉じるボタン（`1600, 265`）へのタップにも応答し、タイトル画面（`任意の場所をタップしてゲーム開始`）へ正常遷移することを確認した（ただし未ログインのタイトル待機状態であり、ログイン後の通常プレイ負荷での挙動は未確認。また起動 1.5 秒時点で `live=8192` に達し `GUARD_FALLBACK` `fb=1102064` が発生しているため、以降の割当の一部は通常 Scudo を通っている）。
- `86b80e52...` には先行ビルド（`9800756d...`）に無かった `arm64_hook.cpp` の 4 バイト単一命令分岐アイランド修正と `debug.redtide.guard=1` の両方が含まれているため、要因を切り分けるべく同一バイナリで `guard=0`（実験 4: `vm=1`, `first_fault=1`, `guard=0`）の対照実験を実施した。
- 実験 4（`vm=1`, `first_fault=1`, `guard=0`、同一バイナリ `86b80e52...`、PID `19433`）では、起動（`14:53:41`）から `0x1384bc` 開始（`14:56:52.747`）を経て **236 秒（`14:57:37.423`）に `UnityGfxDeviceW`（TID `19751`）が `libGLESv2_adreno.so+0x20a12c`（`ldr w13,[x0]`、`x0=0xaec579b8c1e77780`、`addr=0xc579b8c1e77780`）で `SEGV_MAPERR` クラッシュした**。これにより `arm64_hook.cpp` 単独ではなく **`guard=1`（`libanogs_orig.so` / `libanort.so` のアロケーション隔離）の有無が `vm=1` 下の 4〜5 分クラッシュ抑止と連動している**ことが対照比較で確認された。
- `guard=1` では `GUARD_HIT` が一度も発火せずに 17 分超生存した理由を特定するため、カナリア検査（`0xA5`）および左詰めアンダーフロー即捕捉モード（`debug.redtide.guard=3`）・対象ライブラリ分離フラグ（`debug.redtide.guard_target=1/2`）・スロット数拡張（`16384`）を `shield.cpp` に追加し、ビルド（SHA-256 `3a3997ad1fc73f36ca61d1327f897b952a0948e573faf7efe971b0e848e9e1bc`）を実機配置中。
- ビルド2（SHA-256 `3a3997ad1fc73f36ca61d1327f897b952a0948e573faf7efe971b0e848e9e1bc`）配置・APK適用完了。

### 実験5（`vm=1, f6=0, nop=4, mode=4, first_fault=1, guard=3, guard_target=0`、左詰め + `_Znwm/_ZdlPv` フック、16384 スロット）

- **観測事実**:
  - `PID 22592` (`GUARD_ARENA base=0x7a6f80d000 end=0x7a7780e000 slots=16384`): `guard=3`（`mode >= 2`）では C++ `operator new/delete` (`_Znwm`/`_Znam`/`_ZdlPv`/`_ZdaPv`) も GOT パッチされ（例: `libanort.so slots=8`, `libil2cpp.so slots=5`、`guard=1` 時はそれぞれ `4`/`3`）、起動 16 秒（`15:00:20.367`）に `allocs=86000 frees=69640 live=16360 q=24 large=136 fb=0` の直後 `GUARD_FALLBACK first fallback size=32 live=16384` で全スロットが枯渇した。以後は `GUARD_STATS` 出力なし（`16384` スロット到達後は Scudo フォールバック継続とみられる）。
  - `15:04:30.863` に `rva=0x1384bc`、さらに `15:05:29..50` に `0x147788`/`0xde92c`/`0xe4030` を通過した後の **`15:05:56.069`（起動約 5 分 52 秒、`0x1384bc` の 85 秒後）** に `tid=22810` (`UnityMain`) でクラッシュした。
  - `FIRST_FAULT sig=11 code=1 addr=0xe33c052dc0800b tid=22810 pc=0x7b1f95552c(libxlua.so+0x3a52c) lr=0x7b1f94c0b8(libxlua.so+0x310b8)`、`FAULT_MEM x1=0xb400007cbf91efc1`（ASCII `""UiFubenPracticeCharacterDetail""`）。`GUARD_HIT`・`GUARD_UNDERFLOW_CANARY`・`GUARD_OVERFLOW_CANARY` はいずれも未出力。
  - `/Users/chaos/.../scratch/libxlua.so` の `llvm-objdump` 逆アセンブル結果、`libxlua.so+0x3a52c` は `luaS_newlstr` 内の `ldrb w8, [x22, #0xb]` であり、`strt->hash[idx]` 連鎖（`TString*`）を辿る箇所で `x22` が破損値 `0xe33c052dc08000` となっていた（呼出元 `0x310b8` は `llex`）。
- **解釈（検証中）**:
  - `guard=3` では (1) `16384` スロットが起動 16 秒で枯渇して後続確保が Scudo へ落ちていた点、(2) 左詰めのためページ末尾の即時 `PROT_NONE` オーバーフロー捕捉が無効（`free` 時カナリア検査のみ）だった点、(3) `guard=1` では対象外だった `_Znwm`/`_ZdlPv` もフックしていた点が `guard=1`（実験3）と異なる。まず `guard=1` 条件に戻し、`guard_target=1`（`libanogs_orig.so` のみ）および `guard_target=2`（`libanort.so` のみ）を切り分けて検証する。

### 実験6（`vm=1, f6=0, nop=4, mode=4, first_fault=1, guard=1, guard_target=1`、`libanogs_orig.so` のみ右詰めガード対象）

- **観測事実**:
  - `PID 26454` (`GUARD_GOT patched lib=libanogs_orig.so target=1 slots=7` / `libanort.so target=0 slots=2`): 起動 17 秒（`15:10:12.603`）に `libanogs_orig.so` 単体だけで `live=16384` に達し、`GUARD_FALLBACK first fallback size=55 live=16384` が発火。その後 `15:10:16.897` 時点で `fb=1092809`（`live=15798 q=586 large=221`）、`15:10:20.457`（`allocs=74000 frees=58145 live=15855 q=529 fb=1092809`）で一時フォールバックが停止。
  - `15:14:50.362` に `rva=0x1384bc` を通過し、その **23.5 秒後（起動約 5 分 18 秒）の `15:15:13.860`** にメインスレッド（`tid=26454`）でクラッシュ。
  - `FIRST_FAULT sig=11 code=1 addr=0xbc8cf382a2d4a8 tid=26454 pc=0x7dd31dfeb0(libutils.so+0x13eb0) lr=0x7dd31dfb94(libutils.so+0x13b94)`、`FAULT_MEM x8=0xb400007c4bc35440`（`Looper` バッファ上の `x9=0x20bc8cf382a2d4c0`、不正アドレス参照）。`GUARD_HIT`・カナリア異常は未検出。
- **判明したこと**:
  - 起動約 16 秒時点の ~109 万回確保バースト（`fb=1092809`）の主体は `libanort.so` ではなく **`libanogs_orig.so`** であった。
  - **`libanogs_orig.so` のみガード対象（`libanort.so` は Scudo）では 5 分 18 秒のクラッシュを防げなかった**（`libanogs_orig.so` 側も `t=16s` の一時バースト中に Scudo フォールバックが走っている点には留意が必要）。続けて `guard=1, guard_target=2`（`libanort.so` のみ対象）で検証する。

### 実験7（`vm=1, f6=0, nop=4, mode=4, first_fault=1, guard=1, guard_target=2`、`libanort.so` のみ右詰めガード対象）

- **観測事実**:
  - `PID 28852` (`GUARD_GOT patched lib=libanogs_orig.so target=0 slots=3` / `libanort.so target=1 slots=4`): 実験6と同じく起動約 17 秒（`15:16:14.459`）に `tid=29015` で `live=16384` に到達し `GUARD_FALLBACK first fallback size=40 live=16384` が発火、`15:16:25.895` 時点で `fb=1093086`（`live=16058 q=326 large=236`）を記録。
  - `15:20:34.783` に `rva=0x1384bc` を通過し、その **39.5 秒後（起動約 5 分 17 秒）の `15:21:14.291`** に `tid=29015` でクラッシュ。
  - `FIRST_FAULT sig=11 code=1 addr=0x7fbd76adcb9949 tid=29015 pc=0x7b1f84c360(libxlua.so+0x2d360) lr=0x7b1f84b798(libxlua.so+0x2c798)`、`GUARD_HIT`・カナリア異常は未検出。
  - `/Users/chaos/.../scratch/libxlua.so` 逆アセンブルの結果、`libxlua.so+0x2d360` は GC の `propagatemark`（`Table->array[0]` の `TValue` 走査）であり、`x20=0xb400007cbecafa50`（`Table*`, `sizearray=0x100`）の `array` 領域 `x9=0xb400007c4bcf6040` の先頭 64 バイトが `4b7fbd76adcb9940 4b70665182f30e40 b9dae9de5fdf4640 42cd64f928b28640 59e23d7fd0508640 7d5ef4ec16a08640 b1bf54ee02208640 cf2b67f0f6208640` で上書きされていた（実験6の `x8=0xb400007c4bc35440` と同域かつ酷似したバイト列パターン）。
- **重要な新事実（なぜ実験6・7とも `fb=1093000` を踏んだか）**:
  - `/Users/chaos/.../scratch/libxlua.so` の `l_alloc` (`0x22d5c`) を逆アセンブルした結果、`libxlua.so` は新規確保も含めて **`realloc@plt(nullptr, nsize)`** を使用する実装だった。
  - `guard_phdr_cb` はクロス SO 解放整合のために `target=0` 側（`libxlua.so`・`libil2cpp.so` 等）の GOT `realloc` も `hook_guard_realloc` へ張り替えており、`hook_guard_realloc` が `ptr == nullptr` を無条件に `guard_alloc_impl` へ流していたため、起動約 16〜17 秒に **`libxlua.so` の ~109 万回確保が `GUARD_ARENA` へ流入してスロットを枯渇させていた** ことが判明した。
  - 同時に実験6（`x8=0xb400007c4bc35440`）と実験7（`x9=0xb400007c4bcf6040`）の破壊パターンを比較すると、破壊先 64 バイトはメモリ上でビッグエンディアン IEEE-754 `double` 値（実験6: `-21130.05, +13629.89, 5.52, 365.30, 367.46, 356.97, 352.97, 352.98`、その 360 秒後の実験7: `1650.92, 3.87, 45.75, 726.27, 714.10, 724.01, 708.00, 708.12`）と一致する規則的な数値列であった。
  - 対策として `hook_guard_realloc` を `target=1` 用と `target=0` 用（`ptr == nullptr` または非ガード領域は素直に `real_realloc` に戻す）に分離した。

### 実験8（ビルド3: `kGuardSlots=65536`, `realloc` ターゲット分離、`guard=1, guard_target=0`）

- **観測事実**:
  - `PID 2445` は `libxlua.so` の流入が止まったことで、起動 17〜25 秒（`15:28:44..52`）でも `libanogs_orig.so`＋`libanort.so` 合計の `live` 数は **`861〜1635` 個（`fb=0`）** に留まった（`15:28:52.650` に `allocs=30000 frees=29139 live=861 q=29139 large=63 fb=0`）。
  - しかし `15:28:52.652` に `GUARD_FALLBACK fb=1 size=256 live=860` が発生し、直後の `15:28:52.718` に `libc: mprotect(0x7de99be000, 393216, 3) failed: Out of memory`、`15:29:55.280` に `tid=2485`（`libanogs_orig.so` 内の `dlopen` → `linker64` `ProtectedDataGuard`）で `SIGABRT`（`shadow stack read-write mprotect(...) failed: Out of memory`）が発生して終了した。
- **判明した機構（`vm.max_map_count` 超過）**:
  - `guard_alloc_impl` が隔離クアランティン（`q=29139`）があっても `g_guard_next_fresh < kGuardSlots` の間は未踏スロットを使い続ける実装であり、一度 `PROT_READ|PROT_WRITE` にして使用したページは `anon_vma` が付くため `free` 時に `mprotect(PROT_NONE)` しても未踏 `PROT_NONE` ページとカーネル内で VMA 統合されない。その結果 `30,000` スロット使用でガード領域だけで約 `60,000` VMAs を消費し、Linux のプロセスあたり VMA 上限（`vm.max_map_count`）に到達して `mprotect` が `ENOMEM` となった。
  - 一方、`libanogs_orig.so`＋`libanort.so` 自体の実 `live` 数は最大 `~1635` に過ぎないため、`kGuardSlots = 12288`（最大 VMA 数 `~24576`、従来の半減以下で `live` の 7 倍超）に抑えれば `vm.max_map_count` を踏まずに `fb=0` を維持できる。

### 実験8b（ビルド4: `kGuardSlots=12288`, `sig=1 vm=1 f6=0 nop=4 guard=1 guard_target=0`）

- **観測事実**:
  - ビルド4（`libred_tide_shield.so` SHA-256 `212f95204c68bc55f896e07e5cfaeb33e2aed29cb02fe5be352580431fe5e243`）を適用した `PID 5921` は、`15:32:49.325` に `sig=1 vm=1 f6=0 nop=4 frida=0 block_tkill=0 alloc=0 guard=1`・`GUARD_ARENA slots=12288 page=4096`（`libanogs_orig.so target=1 slots=7` / `libanort.so target=1 slots=4`、他 11 ライブラリは `target=0`）で起動した。
  - 起動後 `allocs=2000 live=1604 q=396`（`15:32:50.237`）〜 `allocs=16000 live=862 q=11426`（`15:33:15.162`）〜 `allocs=50000 frees=48978 live=1022 q=11266 large=89 fb=0`（`15:33:51.870`）まで、`GUARD_FALLBACK`（`fb=0` 維持）も `ENOMEM` も発生しなかった。
  - `15:35:51.166` に `tid=6137` で `pass thread vfn=0x7a6f7784bc rva=0x1384bc mode=4` が記録され、その **64.27 秒後（起動約 246 秒）の `15:36:55.436`** に同一スレッド `tid=6137` で `GUARD_HIT`（`code=2` `SEGV_ACCERR`）が発火した：
    - `FIRST_FAULT sig=11 code=2 addr=0x7a70c0bc00 tid=6137 pc=0x7a6f721dd8(libanort.so+0xe1dd8) lr=0x7a6f721d9c(libanort.so+0xe1d9c) sp=0x795a9bada0`
    - `GUARD_HIT addr=UAF_PAGE addr=0x7a70c0bc00 ptr=0x7a70c0bf00 size=256 state=2 alloc=libanogs_orig.so+0x521544(tid=5955) free=libanogs_orig.so+0x307f34(tid=5955)`
    - `FAULT_REGS1`: `x9=0x7a6f7e4a40`、`x12=0x795a9bada8`（`sp+0x8`）、`x13=0x7a70c0bc00`、`x14=0x0`、`x15=0x400`
    - `FAULT_BT`: `libanort.so+0x40c5c → +0x37a60 → +0x37c68 → +0x37d48 → libunity.so+0x1106958 → libc.so+0x74a2c`
    - `FAULT_MEM x9=0x7a6f7e4a40`: `[0x7a6f7e4a40]` に `0000007a70c0bc00 0000007a70c0dc00 0000007a70c0fc00 0000007a70c11c00 | 0000007a70c13c00 0000007a70c15c00 0000007a70c17c00 0000007a70c19c00`（`0x2000` 間隔、`+0xc00` 開始＝右詰め `1024` バイト確保スロット群）。
- **`libanort.so` の `llvm-objdump` 逆アセンブル確認結果（`/Users/chaos/Documents/Cradle-debug/libanort.so`）**:
  - **`0xe2b1c`（`0xe2b2c` で `0xc177c` を呼出し、`[x0+0xd0]==0` で `0xe2be8` へ分岐）**: `0..32` 番目に `1024` バイト、`33..63` 番目に `4096` バイトの計 64 ブロックを `malloc@plt` で確保してポインタ配列 `0x1a4a40`（`<g_aco_array+0xf8>`）へ格納し、先頭 32 バイトの偶数オフセットへインデックスを書いた直後、`0xe2c30..0xe2c48` で 64 個すべてを `free@plt` で解放する（`0x1a4a40` 上のポインタはゼロクリアせず残置）。
  - **`0xe1d24`（`FAULT_BT` 上の `0x40c5c` 呼出し先）**: `0xc177c` の `[x0+0xd0]==0`（`0xe1d38`）を確認すると `0xe2c5c`（同様に `[x0+0xd0]==0` 時に `0xe2d8c` 等を実行）を呼び、続けて `0xe1da4..0xe1df0` で `0x1a4a40` 配列内の 64 個の解放済みポインタすべてに対し、`0..32` 番目は `1024` バイト、`33..63` 番目は `4096` バイト分だけ `madd x16, x16, x12, x13`（`x12 = sp + 0x8`）の計算結果を `str x16, [x14, x13]`（`0xe1dd8`）で上書きする。
  - **`0xc177c` / `0xc1f30`（`pthread_once(0x1a49f8, 0xc1f30)`）**: 正常初期化経路（`0xc24ac..0xc2548` → `0xc2278` → `0xc227c`）で `[x8, #0xd0]` に `0` を格納しており（`0xc20cc` 側は `-20`）、`[x0+0xd0]==0` が通常の初期化済み状態になっている。
  - **`0x37a44` / `0x4078c`（`FAULT_BT` の呼出しチェーン）**: `0x37d44` / `0x37c64` → `0x37a44` → `0x4078c` の経路内に `0x40c58: bl 0xe1d24` が含まれ、また `0x37a44` 末尾は `0x4078c` 戻り値比較（`w8 = w19 ^ 0x20260108`）不一致時に `0x37a78` で `random@plt` の下位ビットから `0x1000..0x1fff` へ `br x0` する構造になっている。
- **過去実験との整合**:
  - `guard=0`（通常 Scudo）下では、`0xe2b1c` が解放した 64 個の領域を `libGLESv2_adreno.so`（実験4）・`libxlua.so`（実験5・7）・`libutils.so`（実験6）等が後から再利用した状態で `0xe1d24` が 1024/4096 バイトの UAF 上書きを実行するため、4〜6 分後に他ライブラリのデータ／ヒープ破損（実験6の `...7640` や実験7の `...8640` 等の定常下位ビット列を含む 64B 上書きなど）としてクラッシュしていたと説明できる。
  - 本実験8bの `GUARD_HIT` に記録された `libanogs_orig.so+0x521544` / `free=+0x307f34`（`size=256`）は、`0xe2b1c` による解放後に同一 `GUARD_ARENA` スロットが再利用・再解放された際の最新メタデータであり、`FAULT_MEM x9=0x7a6f7e4a40` に並ぶ 8 個のアドレス（`0x7a70c0bc00..0x7a70c19c00`）の `+0xc00` オフセットは右詰め 1024 バイト領域と一致する。
  - **方針上の区切り**: 4〜7 分クラッシュの発生元が `libanort.so` 内部の整合性検査・保護機構側（`0x37a44` / `0x4078c` → `0xe1d24`）にあることが特定できた