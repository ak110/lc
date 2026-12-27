---
verified-digest: cea3f190670b152f884d393ca7017abc9a299b355fee74439e957234251024f6
name: update-batch-boundaries
user-invocable: false
description: 自己更新の配布ファイルの退避・配置・復旧を変えた時に、失敗と中断の位置を網羅するWindows上の検査を実行する。
verifies:
  - src/Launcher/Updater/UpdatePerformer.cs
  - src/Launcher.Tests/UpdatePerformerTests.cs
  - scripts/check-updater-boundaries.ps1
---

# 自己更新の復旧境界を確かめる

テスト担当は更新や復旧が途中で止まっても利用者が配布ファイルを回収でき、設定とメモが保たれることを確かめる。
配布ファイルの更新に成功したらすべての対象が更新後の内容になり、復旧に成功したら更新前の内容と有無が戻る。
途中で中断したり復旧に失敗したりした場合でも、更新後のファイルがすべてそろっているか、更新前の各ファイルがアプリのディレクトリか同じ相対パスの退避先に残る。
設定とメモはどの場合も変わらない。

## 対象と上限

テスト結果を実際に試した範囲で判断するため、`UpdatePerformer.ApplyFiles` のファイル操作を次の条件で調べる。

- `PerformUpdateAsync` が展開し、新しい実行ファイルが `--apply-update <PID> <配置先>` で起動されて `GetRelativeFiles` が列挙した配布ファイルを `ApplyFiles` へ渡す。
  網羅テストは同じ形式の一覧を直接渡し、隔離ディレクトリで実行する。
  ダウンロード・ZIPの展開・親プロセスの終了待ち・実プロセスの起動は別のテストで検証する。
- ルートとサブディレクトリの2ファイルについて、その順序と更新前の有無を全列挙する。
  退避・コピーのうち最初の失敗になる各位置と、その後に到達する復旧（復元移動・追加ファイル削除）の失敗の部分集合を `UpdateFileOperations` で注入する。
  注入した操作は状態を変更する前に `IOException` を送出する。
- 退避ディレクトリの作成、退避移動、コピー、復元移動、追加ファイル削除の各操作を1手順とする。
  各操作の直前で中断する実行と最後まで進む実行で、残った対象・退避・設定・メモの内容を調べる。
  元々なかった配布ファイルは更新前の状態に戻す際の削除対象として扱う。
- 利用者のデータを上書きしないよう、正規のリリースZIPには配布ファイルを収め、設定・メモを入れない（`.github/workflows/release.yaml` の配布物の組み立てを参照）。
  任意のZIPの内容の検証ではない。
- 個々のファイル操作の途中での電源断、親プロセスが存続する場合の待機の停止性はテスト範囲外である。

## 再実行

変更した手順が実際に動くことを確かめる。
Windows CIの `Updater boundaries` は対象コード・テスト・このスキル・CI定義の変更で起動する。
CIは手元用のタスクを使わない。
手元用の起動手順（`mise.toml` の `check-updater-boundaries`、`scripts/check-updater-boundaries.ps1`、`pyproject.toml` の同タスク用ランナー設定）を変えたら、CIを待たずに次の手順で復旧境界を確かめる。
手元ではWindowsの非昇格の一時チェックアウトから、利用中のアプリへの干渉を防ぐためアプリを起動せずに実行する。
`--skip-tools` でタスク開始前の一括導入を止める。
タスク内で.NET SDKとuvだけを用意する。

```powershell
mise run --skip-tools check-updater-boundaries
```

失敗した場合は順序、もとの有無、注入した失敗、停止位置を出力で確認する。
到達する操作列なら製品コードの欠陥として扱い、到達しない操作列ならテストを直す。
対象コードを変更したら、新しいファイル操作と分岐が探索に含まれることを確かめてから再実行する。
未検証の変更を検証済みにしないよう、失敗時は修正と再実行を先に行い、検証成功後にだけ次のコマンドで記録を更新する。

```powershell
uvx --exclude-newer-package pyfltr2=false --from pyfltr2 pyfltr verification-sync --update .claude/skills/update-batch-boundaries/SKILL.md
```
