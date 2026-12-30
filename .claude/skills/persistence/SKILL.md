---
name: persistence
user-invocable: false
description: >
  XMLシリアライズ・設定永続化、ConfigStore、設定ファイル（cfg/dat）、ReplaceEnvListなどの実装・修正時に使う。
---

# 設定の永続化

設定の実装担当は、読込に失敗してもユーザーの原本を保全し、再読込やバックグラウンド処理で編集中の変更を失わないようにする。

## 保存先とデータの分離

設定を頻繁な書き換えから守るため、設定は`*.cfg`、頻繁に更新するランタイムデータは`*.dat`に分ける。
保存先の指定がなければアプリケーションと同じディレクトリとし、`ApplicationHostForm`の`baseName`を読込・保存・再読込・終了保存で共用する。
どの種類も`ConfigFile<T>`で読み書きし、基底クラス`ConfigStore`がXML変換と原子的な置換を担う。
置換時は一時ファイルへ書き込んでから`File.Move`で置き換える。
保存先や型を変更するときは`.claude/skills/persistence/references/settings.md`「設定ファイル一覧」で対応を確認する。

## 読込失敗時の保存停止とバックアップ

読めなかった原本を空の新規データで上書きしないよう、読込例外は失敗として扱う。
各型の`Load()`（内部は`ConfigFile<T>.Load`）で読み、結果を`ConfigLoadStatus`の成功・初回の不在・失敗に分ける。
正常に読めた場合はその内容で保存を続ける。

- バックアップから復元できるデータを失わないよう、本体とバックアップがどちらも無い場合だけ初回として扱い、保存を許す
- cfgの本体を読めない場合と、本体が無くバックアップだけある場合は失敗とし、窓口が所有する`ConfigFileState`が保存を止める
- 保存は各型の`Save`から`ConfigFile<T>.Save`を呼び、成否を返すとともに、保存停止と書込失敗を区別して通知する
- 保存できたと誤解して編集を失わないよう、ユーザーが押した保存・登録・削除の失敗は`ReportSaveFailure`で毎回通知する。
  タイマー・ウィンドウの移動・終了時などの自動の保存と、画面に未保存の表示が残るメモは、繰り返しの通知が作業を妨げないよう`ReportAutomaticSaveFailure`を使い、ファイル・種類ごとに、保存に成功するか保存停止から読込・復元で戻るまで1回だけ通知する。
  2回目以降かは、窓口が`ConfigSaveFailure.Repeated`で渡す
- 読込の案内と復元判断は`ConfigLoadInteraction.Accept`を使い、表示はUI側へ委ねる
- バックアップは`<ファイル名>.bak`の1世代とし、正常な読込の直後と、保存で本体を置換する直前に更新する。
  正常なバックアップを壊さないよう、直前の本体が最後の正常な読込・保存から外部で変わっていて読めない場合は、`.bak`を更新せず`<ファイル名>.broken-<日時>`へ保全する。
  復元元を失わないよう、`.bak`の作成と保全に失敗したら本体を置換せず、成功したら置換する
- 復元（`ConfigFile<T>.RestoreFromBackup`）は`.bak`を読めることを確かめ、本体を`.broken-<日時>`へ移してから置換し、保存を再開する
- 旧形式（`キー = 値`の行）として受理するのは、XMLとして読めずXMLの開始で始まらない内容に限る。
  破損したXMLを空の旧形式として上書きしないよう、XMLの開始で始まる読込不能な内容は失敗とする
- `らんちゃ.dat`と`らんちゃ.drafts.dat`は保存を続けるため、共通の窓口を使うが、`ProtectOriginal`を無効にして保存停止とバックアップの対象から外す。
  `らんちゃ.drafts.dat`は、内容をXMLとして解析できなければ作り直し、一時的に読めなければほかの書きかけを消さないよう、その回の保存を失敗とする

## 保存結果と連動する操作

未保存の内容を反映しないよう、「送る」からの登録は`CommandList.AddAndSave`が読込から保存までを排他し、成功した場合だけProgramがRELOADを送る。
常駐側は起動の途中の登録も取り込めるよう、datへ`WindowHandle`を書いた後に一覧を読み直す。
保存に失敗したらRELOADを見送り、画面を閉じずに入力を保つ。
「送る」の登録画面は別のプロセスで動くため、書きかけは`SendToDrafts`が読込から保存までを排他してファイルへ残す。
`SchedulerRunCoordinator.EnsureIds`は保存の失敗後に予定実行を止め、保存の再試行に成功してから再開する。
通常終了と更新の強制終了は`ApplicationHostForm.PrepareShutdown`を呼ぶ。
タイマー停止とフック解除の後、メモと設定の遅延保存を確定し、datの`WindowHandle`を消去する。

## XMLシリアライズ対象のコレクション

`ButtonLauncherData`・`MemoData`などのコレクションを重複なく往復させるため、対象プロパティには空の初期化子（`= new List<...>()`）を付ける。
`XmlSerializer`は既存インスタンスに`Add`するので、要素が重複する値付き初期化子を使わず、追加先がない`null`も避ける。

## 共有データの所有と環境変数の置換

編集中の参照を保つため、`ApplicationHostForm`が共有一覧をUIスレッドで所有する。
再読込はcmd.cfgだけを対象とし、`CommandList.ReplaceContents`で一覧実体を保持して表示を更新する。
同じ定義のCommand参照を保ち、再読込で失われた編集参照は`SaveEditedCommand`で検出する。
ボタンと予定は編集先が別の実体に変わらないよう、共有実体を維持する。

一括置換で編集中の値を上書きしないよう、`EnvironmentReplacementBatch.Capture`で文字列をUI側で取得し、`ReplaceEnvList.StartBackgroundReplace`で背景スレッドへ渡す。
背景スレッド内では`ReplaceEnvList`のインスタンスの`Calculate`が置換結果を計算する。
完了通知を`UiThreadDispatcher.SafeBeginInvoke`でUIへ戻し、`EnvironmentReplacementBatch.Apply`で所属と元の値が一致する対象だけを更新する。
計算中の追加・変更は次の計算へ送る。
UIと書き込みが競合するため、背景スレッドには共有一覧を渡さず取得した文字列を渡す。
共有前の単一Commandは同期の`Replace`で置換してよい。
環境変数の変更を扱うときは、元の文字列に戻せるかを判断するため、`.claude/skills/persistence/references/settings.md`「ReplaceEnvListの片方向圧縮」を読む。
