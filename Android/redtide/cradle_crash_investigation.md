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
