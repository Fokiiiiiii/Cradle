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
- 次の PID 26417 は起動後に接続し、`SIGTRAP` を停止対象、`SIGSEGV` をアプリへ通す設定で継続。00:08:30 JST まで PID は同じで、LLDB に SIGTRAP の停止記録なし。SIGSEGV を停止対象にしていないため、この接続では一次 SIGSEGV の PC は取得できない。

## Git とデータ

- 既存の未コミット変更、端末のアプリデータ、秘密情報を保護する。診断以外の生成物を Git に含めない。
- URL ローカル書き換えは必須。シールドの必要部分を維持する。
- ワイヤレス ADB 時は端末が非充電で、`stay_on_while_plugged_in=15` は効かずロック画面へ移行した。15分試験用に `screen_off_timeout` を元の `600000` ms から `2147483647` ms へ変更し、端末を起こした。ユーザーが解除するまでは維持する。
