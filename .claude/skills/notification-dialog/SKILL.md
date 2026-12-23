---
name: notification-dialog
user-invocable: false
description: >
  通知UI・ダイアログ、NotificationForm、BalloonTip、ShowDialog、activeNotifications、
  owner選定やフォーカス復元などの実装・修正時に使う。
---

# 通知ダイアログ

通知の実装担当は、ユーザーがホットキーで表示中の通知に戻り、閉じた後に元の作業を続けられるようにする。

## 表示中の通知の追跡

通知を前面に出した直後にランチャーが隠れるのを防ぐため、`ApplicationHostForm`は表示中の非同期通知（`NotificationForm`）を`activeNotifications`で追跡する。
OSが自動消去するトレイ通知の`BalloonTip`は消去後もホットキー操作を妨げないよう追跡から外す。

スケジューラーのMessageBoxタスクは`Invoke`経由で`NotificationForm`を`ShowDialogOver`で表示し、スケジューラーのSTAスレッドは戻りを待つ。
その間もネストしたメッセージループで`ApplicationHostForm.WndProc`が`WM_APPMSG_SHOWHIDE`を受信できる。

- 通知の追跡中は`ApplicationHostForm.ShowHide()`で`CommandLauncherForm`を隠す代わりに、通知を`Activate()`と`BringToFront()`で前面に出す
- `CommandLauncherForm.OnLeftForOtherWindow`では`ApplicationHostForm.HasActiveNotifications`が真なら`WindowHideNoActive`による自動非表示を中止する
- 追跡中の通知がなければ通常の表示切り替えと自動非表示の判定に戻る

## ランチャーから開いた画面と自動非表示

画面を閉じた後にランチャーが消えたままになるのを防ぐため、両ランチャーの自動非表示は`AutoHideForm.OnLeftForOtherWindow`だけに置き、`Deactivate`では隠さない。
自分を親とする画面と、自分の操作を止めるモーダル画面へ移った時は、`AutoHideForm`がこれを呼ばない。
`Form`派生のモーダル画面は`ShowDialogOver`で、`MessageBox`・`TaskDialog`・`CommonDialog`はownerを渡して開けば、自動非表示を止める処理を個別に書かなくてよい。

## ownerの選定とフォーカス復元

通知を閉じたときにWindowsが重なり順で別のウィンドウを前面に出すのを防ぐ。
`ApplicationHostForm.GetVisibleOwner()`は`ButtonLauncherForm`、`MemoForm`、`CommandLauncherForm`、`Form.ActiveForm`の順で表示中のownerを探す。
最後の候補により、ランチャーが非表示でも開いている`ConfigForm`などのモーダルダイアログに戻れる。

1. MessageBoxハンドラは通知の表示直前に`WindowHelper.GetForegroundWindowHandle()`で前景HWNDを記録する。
   `HideFirst=true`での起動直後など、表示フォームがなくownerが`null`でも復元先を確保できる
2. 親の裏に通知が隠れないよう、`form.ShowDialogOver(GetVisibleOwner())`で親の`TopMost`を引き継ぎ、終了後に`GetVisibleOwner()`で復元先を再確認する
3. 表示中のownerからフォーカスを奪わないよう、依然として`null`のときだけ`WindowHelper.RestoreForegroundWindow()`で記録したHWNDに戻す。
   ownerがある場合や記録したHWNDが自プロセス所有の場合はWinFormsの標準動作に任せる
