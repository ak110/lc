---
verified-digest: c9461baf9ca9f87c92f1e01f0262673d180dd33a4f03d4b0051bdf1fe739517a
name: update-batch-boundaries
user-invocable: false
description: 自己更新バッチの配布ファイルの退避・コピー・復旧を変えた時に、失敗と中断の位置を網羅するWindows上の検査を実行する。
verifies:
  - src/Launcher/Updater/UpdatePerformer.cs
  - src/Launcher.Tests/UpdatePerformerTests.cs
  - scripts/check-updater-boundaries.ps1
---

# 自己更新バッチの復旧境界を確かめる

テスト担当は更新や復旧が途中で止まっても利用者が配布ファイルを回収でき、設定とメモが保たれることを確かめる。
配布ファイルの更新に成功したらすべての対象が更新後の内容になり、復旧に成功したら更新前の内容と有無が戻る。
途中で中断したり復旧に失敗したりした場合でも、更新後のファイルがすべてそろっているか、更新前の各ファイルがアプリのディレクトリか同じ相対パスの退避先に残る。
設定とメモはどの場合も変わらない。

## 対象と上限

テスト結果を実際に試した範囲で判断するため、生成したバッチのファイル操作を次の条件で調べる。

- `PerformUpdateAsync` が展開し、`GetRelativeFiles` が列挙した配布ファイルを `GenerateBatchScript` へ渡す。
  テストは同じ形式の一覧を直接渡し、生成したバッチを隔離ディレクトリで実行する。
  全通りのテストでは待機時間の累積を防ぐためファイル操作から始める。
  ダウンロード・ZIPの展開・ファイル列挙の成否はこの結果からは分からない。
- ルートとサブディレクトリの2ファイルについて、その順序と更新前の有無を全列挙する。
  退避・コピーのうち最初の失敗になる各位置と、その後に到達する復旧の失敗の部分集合を `FailSteps` で注入する。
  注入したコマンドは状態を変更する前に失敗する。
  復旧時の追加ファイルの削除失敗は、生成したバッチ内の該当する削除命令だけを空操作に置き換え、直後の残存判定を実行する。
- 退避・コピー・復旧の移動、ディレクトリの作成、削除の各コマンドを1手順とする。
  各操作の直前で停止する実行と最後まで進む実行で、残った対象・退避・設定・メモの内容を調べる。
  元々なかった配布ファイルは更新前の状態に戻す際の削除対象として扱う。
- 利用者のデータを上書きしないよう、正規のリリースZIPには配布ファイルを収め、設定・メモを入れない（`.github/workflows/release.yaml` の配布物の組み立てを参照）。
  任意のZIPの内容の検証ではない。
  単一の更新、衝突しない作業領域、通常ファイル、開始時に `COPY_STARTED` が未定義の環境を前提とする。
- 個々のファイル操作の途中での電源断、親プロセスが存続する場合の待機の停止性はテスト範囲外である。

## 再実行

変更した手順が実際に動くことを確かめる。
Windows CIの `Updater boundaries` は対象コード・テスト・このスキル・CI定義の変更で起動する。
CIは手元用のタスクを使わない。
手元用の起動手順（`mise.toml` の `check-updater-boundaries`、`scripts/check-updater-boundaries.ps1`、`pyproject.toml` の同タスク用runner）を変えたら、CIを待たずに次の手順で復旧境界を確かめる。
手元ではWindowsの非昇格の一時checkoutから、利用中のアプリへの干渉を防ぐためアプリを起動せずに実行する。
`--skip-tools` でタスク開始前の一括導入を止める。
タスク内で.NET SDKとuvだけを用意する。

```powershell
mise run --skip-tools check-updater-boundaries
```

`src/Launcher/Updater/UpdatePerformerDocumentation.xml` の説明だけを変えた場合は、通常のビルドでXMLの参照を確かめる。
ファイル操作が変わらないので復旧境界の再実行や記録の更新は不要。

失敗した場合は順序、もとの有無、注入した失敗、停止位置を出力で確認する。
生成したバッチで到達する操作列なら、製品コードの欠陥として扱う。
到達しない操作列ならテストを直す。
対象コードを変更したら、新しいファイル操作と分岐が探索に含まれることを確かめてから再実行する。
未検証の変更を検証済みにしないよう、失敗時は修正と再実行を先に行い、検証成功後にだけ次のコマンドで記録を更新する。

```powershell
uvx --exclude-newer-package pyfltr2=false --from pyfltr2 pyfltr verification-sync --update .claude/skills/update-batch-boundaries/SKILL.md
```
