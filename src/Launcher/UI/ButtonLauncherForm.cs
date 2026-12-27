using System.Diagnostics;
using System.Globalization;
using Launcher.Core;
using Launcher.Infrastructure;
using Launcher.Win32;

namespace Launcher.UI;

public partial class ButtonLauncherForm : AutoHideForm
{
    readonly ApplicationHostForm owner;
    readonly AsyncIconLoader iconLoader;
    readonly ContextMenuStrip buttonContextMenu;
    readonly ContextMenuStrip tabContextMenu;
    readonly ContextMenuStrip mainMenu;
    readonly ToolTip buttonNames = new();
    Button? keyboardMenuTarget;

    const int ButtonWidth = 64;
    // アイコンの下に名前を2行出しても重ならない高さ。 pyfltr: allow-comment
    const int ButtonHeight = 76;

    Button? dragSource;
    readonly DragDropState dragState = new();

    readonly System.Windows.Forms.Timer longPressTimer;
    Button? longPressCandidate;
    ButtonEntry? longPressEntry;
    Point longPressStartPoint;
    long longPressStartTimestamp;
    readonly LongPressOperationState longPressState = new();
    long longPressOperationId;
    Button? longPressClickSuppressionTarget;

    const int LongPressMilliseconds = 500;

    ButtonLauncherData Data => owner.ButtonLauncherData;

    public ButtonLauncherForm(ApplicationHostForm owner, ContextMenuStrip mainMenu, AsyncIconLoader? iconLoader = null)
    {
        InitializeComponent();
        this.iconLoader = iconLoader ?? new AsyncIconLoader();
        this.owner = owner;
        this.mainMenu = mainMenu;

        Text = Infrastructure.AppVersion.Title;

        buttonContextMenu = new ContextMenuStrip();
        buttonContextMenu.Items.Add("実行(&X)", null, ButtonMenu_Execute);
        buttonContextMenu.Items.Add("編集(&E)", null, ButtonMenu_Edit);
        buttonContextMenu.Items.Add("フォルダを開く(&O)", null, ButtonMenu_OpenFolder);
        buttonContextMenu.Items.Add(new ToolStripSeparator());
        buttonContextMenu.Items.Add("コマンドから割り当て(&A)", null, ButtonMenu_AssignFromCommand);
        buttonContextMenu.Items.Add(new ToolStripSeparator());
        buttonContextMenu.Items.Add("削除(&D)", null, ButtonMenu_Delete);
        buttonContextMenu.Opening += ButtonContextMenu_Opening;

        toolStrip1.ContextMenuStrip = mainMenu;

        tabContextMenu = new ContextMenuStrip();
        tabContextMenu.Items.Add("タブを追加(&A)", null, (s, ev) => AddTab());
        var renameItem = tabContextMenu.Items.Add("タブ名を変更(&R)", null, (s, ev) => RenameTab());
        var defaultItem = tabContextMenu.Items.Add("デフォルトタブに設定(&D)", null, (s, ev) => SetDefaultTab());
        tabContextMenu.Items.Add(new ToolStripSeparator());
        var moveLeftItem = tabContextMenu.Items.Add("左に移動(&L)", null, (s, ev) => MoveTab(tabControl1.SelectedIndex, tabControl1.SelectedIndex - 1));
        var moveRightItem = tabContextMenu.Items.Add("右に移動(&G)", null, (s, ev) => MoveTab(tabControl1.SelectedIndex, tabControl1.SelectedIndex + 1));
        tabContextMenu.Items.Add(new ToolStripSeparator());
        var deleteItem = tabContextMenu.Items.Add("タブを削除(&X)", null, (s, ev) => DeleteTab());
        tabContextMenu.Opening += (s, ev) =>
        {
            var pos = tabControl1.PointToClient(Cursor.Position);
            int hitIndex = TabControlHelper.HitTest(tabControl1, pos);
            if (hitIndex >= 0)
            {
                tabControl1.SelectedIndex = hitIndex;
            }

            bool onTab = hitIndex >= 0;
            renameItem.Enabled = onTab;
            defaultItem.Enabled = onTab;
            deleteItem.Enabled = onTab && tabControl1.TabCount > 1;
            moveLeftItem.Enabled = onTab && hitIndex > 0;
            moveRightItem.Enabled = onTab && hitIndex < tabControl1.TabCount - 1;
        };

        tabControl1.ContextMenuStrip = tabContextMenu;

        tabControl1.AllowDrop = true;
        tabControl1.DragOver += TabControl1_DragOver;
        tabControl1.DragDrop += TabControl1_DragDrop;

        this.iconLoader.IconLoaded += IconLoader_IconLoaded;

        longPressTimer = new System.Windows.Forms.Timer { Interval = LongPressMilliseconds };
        longPressTimer.Tick += LongPressTimer_Tick;

        lockButton.Checked = Data.IsLocked;
        ApplyLockState();

        // オーナー設定 (Show→Hideだと一瞬表示されるのでプロパティで設定)
        Owner = owner;
        // BuildTabs()内のiconLoader.Load()より先にハンドルを作成する
        // Handle未作成時にIconLoadedイベントが到着するとアイコンが破棄されるため
        _ = Handle;
        WindowHelper.DisableCloseButton(this);

        BuildTabs();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason != CloseReason.FormOwnerClosing)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        base.OnFormClosing(e);
    }

    #region タブ・グリッド構築

    private void BuildTabs()
    {
        var oldPages = tabControl1.TabPages.Cast<TabPage>().ToArray();
        tabControl1.TabPages.Clear();
        foreach (var page in oldPages) page.Dispose();
        iconLoader.Clear();

        if (Data.Tabs.Count == 0)
        {
            Data.Tabs.Add(new ButtonTab { Name = "Default" });
        }

        foreach (var tab in Data.Tabs)
        {
#pragma warning disable CA2000
            var tabPage = new TabPage(tab.Name) { Tag = tab };
#pragma warning restore CA2000
            BuildGrid(tabPage, tab);
            tabControl1.TabPages.Add(tabPage);
        }

        if (Data.DefaultTabIndex >= 0 && Data.DefaultTabIndex < tabControl1.TabPages.Count)
        {
            tabControl1.SelectedIndex = Data.DefaultTabIndex;
        }
    }

    private void BuildGrid(TabPage tabPage, ButtonTab tabData)
    {
        tabPage.ContextMenuStrip = mainMenu;

        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = Data.Columns,
            RowCount = Data.Rows,
            CellBorderStyle = TableLayoutPanelCellBorderStyle.Single,
            AutoScroll = false,
        };

        panel.SuspendLayout();

        panel.ColumnStyles.Clear();
        for (int c = 0; c < Data.Columns; c++)
        {
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / Data.Columns));
        }
        panel.RowStyles.Clear();
        for (int r = 0; r < Data.Rows; r++)
        {
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / Data.Rows));
        }

        for (int r = 0; r < Data.Rows; r++)
        {
            for (int c = 0; c < Data.Columns; c++)
            {
                var entry = tabData.GetButton(r, c);
                var btn = CreateGridButton(entry, r, c);
                panel.Controls.Add(btn, c, r);
            }
        }

        panel.ResumeLayout(true);
        tabPage.Controls.Add(panel);
    }

    private Button CreateGridButton(ButtonEntry? entry, int row, int col)
    {
        var btn = new Button
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0),
            FlatStyle = FlatStyle.Flat,
            UseMnemonic = false,
            TextImageRelation = TextImageRelation.ImageAboveText,
            TextAlign = ContentAlignment.BottomCenter,
            ImageAlign = ContentAlignment.TopCenter,
            AllowDrop = true,
            ContextMenuStrip = buttonContextMenu,
            Tag = new ButtonPosition(row, col),
        };
        btn.FlatAppearance.BorderSize = 0;

        ShowEntry(btn, entry);

        // ボタンは設定された画像を所有しないため、破棄に合わせて解放する。 pyfltr: allow-comment
        btn.Disposed += (_, _) =>
        {
            buttonNames.SetToolTip(btn, null);
            btn.Image?.Dispose();
        };
        btn.SizeChanged += (_, _) => ShowLabel(btn);
        btn.LostFocus += (_, _) =>
        {
            if (keyboardMenuTarget == btn) keyboardMenuTarget = null;
        };
        btn.Click += GridButton_Click;
        btn.MouseDown += GridButton_MouseDown;
        btn.MouseMove += GridButton_MouseMove;
        btn.MouseUp += GridButton_MouseUp;
        btn.DragEnter += GridButton_DragEnter;
        btn.DragDrop += GridButton_DragDrop;

        return btn;
    }

    private void UpdateButton(TabPage? tabPage, ButtonTab tabData, int row, int col)
    {
        if (tabPage is null) return;

        var panel = tabPage.Controls.Count > 0 ? tabPage.Controls[0] as TableLayoutPanel : null;
        if (panel is null) return;

        var btn = panel.GetControlFromPosition(col, row) as Button;
        if (btn is null) return;

        ShowEntry(btn, tabData.GetButton(row, col));
    }

    private void ShowEntry(Button btn, ButtonEntry? entry)
    {
        SetImage(btn, null);
        btn.AccessibleName = entry is null || entry.IsEmpty ? "" : entry.Name ?? "";
        ShowLabel(btn);
        buttonNames.SetToolTip(btn, btn.AccessibleName);
        if (entry is null || entry.IsEmpty) return;
        iconLoader.Load(entry.FileName, false, btn);
    }

    // ボタンの描画は左右の余白の分だけ幅が狭く、越えた文字は省略記号なしで欠ける。 pyfltr: allow-comment
    private static void ShowLabel(Button btn) =>
        btn.Text = ButtonLabel(btn.AccessibleName ?? "", btn.Font, btn.Width - btn.LogicalToDeviceUnits(8));

    private static string ButtonLabel(string name, Font font, int width)
    {
        const TextFormatFlags flags = TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix;
        int twoLineHeight = TextRenderer.MeasureText("あ\nあ", font, new Size(int.MaxValue, int.MaxValue), flags).Height;
        bool Fits(string label) => TextRenderer.MeasureText(label, font, new Size(width, int.MaxValue), flags).Height <= twoLineHeight;
        if (name.Length == 0 || Fits(name)) return name;
        var text = new StringInfo(name);
        string label = "…";
        for (int count = 1; count < text.LengthInTextElements; count++)
        {
            int suffix = count / 2;
            string candidate = text.SubstringByTextElements(0, count - suffix) + "…"
                + (suffix == 0 ? "" : text.SubstringByTextElements(text.LengthInTextElements - suffix));
            if (!Fits(candidate)) break;
            label = candidate;
        }
        return label;
    }

    private static void SetImage(Button btn, Image? image)
    {
        var previous = btn.Image;
        btn.Image = image;
        previous?.Dispose();
    }

#pragma warning disable CA1852
    private record ButtonPosition(int Row, int Col);
#pragma warning restore CA1852

    #endregion

    #region 表示・非表示

    public void ShowLauncher()
    {
        try
        {
            ClientSize = ButtonLauncherPresenter.CalculateWindowSize(
                Data.Columns, Data.Rows,
                ScaledButtonWidth(), ScaledButtonHeight(),
                toolStrip1.Height, tabControl1.ItemSize.Height);

            FormsHelper.CenterOnCursor(this);

            if (Data.DefaultTabIndex >= 0 && Data.DefaultTabIndex < tabControl1.TabPages.Count)
            {
                tabControl1.SelectedIndex = Data.DefaultTabIndex;
            }

            Hide();
            WindowHelper.ActivateForce(this);
        }
#pragma warning disable CA1031
        catch (Exception ex)
#pragma warning restore CA1031
        {
            ErrorReporter.Instance.OnException(ex);
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Alt | Keys.Down) && !Data.IsLocked &&
            ActiveControl is Button { Tag: ButtonPosition pos } button &&
            GetCurrentTabData()?.GetButton(pos.Row, pos.Col) is { IsEmpty: false } entry)
        {
            if ((MouseButtons & MouseButtons.Left) != 0) return true;
            ResetLongPress();
            keyboardMenuTarget = button;
            RequestFolderMenu(button, entry, fromKeyboard: true);
            return true;
        }
        if (keyData == Keys.Escape)
        {
            Hide();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnLeftForOtherWindow()
    {
        if (!Data.IsLocked)
        {
            Hide();
        }
    }

    #endregion

    #region ロック機能

    private void lockButton_Click(object? sender, EventArgs e)
    {
        Data.IsLocked = lockButton.Checked;
        ApplyLockState();
        SaveData();
    }

    private void ApplyLockState()
    {
        lockButton.Text = Data.IsLocked ? "Locked" : "Lock";
        TopMost = true;
    }

    #endregion

    #region ボタンクリック・コマンド実行

    private void GridButton_Click(object? sender, EventArgs e)
    {
        var btn = (Button)sender!;
        if (e is MouseEventArgs { Button: MouseButtons.Left } mouse)
        {
            if (ReferenceEquals(btn, longPressClickSuppressionTarget) &&
                longPressState.ConsumeClickSuppression())
            {
                longPressClickSuppressionTarget = null;
                return;
            }

            if (ReferenceEquals(btn, longPressCandidate) && longPressEntry is { } entry &&
                Stopwatch.GetElapsedTime(longPressStartTimestamp).TotalMilliseconds >= LongPressMilliseconds)
            {
                CompleteLongFileClick(btn, entry, btn.PointToScreen(mouse.Location), longPressOperationId);
                return;
            }
        }

        ExecuteGridButton(btn);
    }

    private void CompleteLongFileClick(Button button, ButtonEntry entry, Point screenLocation, long operationId)
    {
        // 判定が遅れてもファイルを通常起動せず、離したボタンがメニュー項目を選ぶことも避ける。 pyfltr: allow-comment
        string registeredPath = entry.FileName;
        StaThreadRunner.Start(() =>
        {
            string path = PathHelper.ExpandRegisteredPath(registeredPath);
            string? filePath = File.Exists(path) ? Path.GetFullPath(path) : null;
            UiThreadDispatcher.SafeBeginInvoke(this, () =>
            {
                if (!Visible || Data.IsLocked ||
                    button.IsDisposed || !button.Visible || button.Tag is not ButtonPosition position ||
                    !ReferenceEquals(GetCurrentTabData()?.GetButton(position.Row, position.Col), entry) ||
                    !string.Equals(entry.FileName, registeredPath, StringComparison.Ordinal)) return;

                switch (longPressState.ResolveFileCheck(operationId, filePath is not null))
                {
                    case LongFileCheckAction.ShowShellMenu:
                        ShellContextMenuPresenter.Show(this, Handle, filePath!, screenLocation);
                        break;
                    case LongFileCheckAction.Execute:
                        ExecuteGridButton(button);
                        break;
                }
            });
        });
    }

    private void ExecuteGridButton(Button btn)
    {
        keyboardMenuTarget = null;
        var pos = (ButtonPosition)btn.Tag!;
        var tabData = GetCurrentTabData();
        if (tabData is null) return;

        var entry = tabData.GetButton(pos.Row, pos.Col);
        if (entry is null || entry.IsEmpty) return;

        Command command = entry.Clone();
        var config = owner.Config.Clone();
        IntPtr windowHandle = Handle;
        ShellLaunchService.Start(this,
            () => command.Execute("", config, windowHandle, NativeMethods.IsUserAnAdmin()),
            () =>
            {
                if (!Data.IsLocked) Hide();
            });
    }

    private void LongPressTimer_Tick(object? sender, EventArgs e)
    {
        longPressTimer.Stop();
        if (longPressCandidate is null || longPressEntry is null) return;

        if ((MouseButtons & MouseButtons.Left) != MouseButtons.Left) return;
        if (!longPressCandidate.ClientRectangle.Contains(
                longPressCandidate.PointToClient(Cursor.Position))) return;

        RequestFolderMenu(longPressCandidate, longPressEntry, fromKeyboard: false);
    }

    private void RequestFolderMenu(Button candidate, ButtonEntry entry, bool fromKeyboard)
    {
        string registeredPath = entry.FileName;
        long operationId = longPressOperationId;
        StaThreadRunner.Start(() =>
        {
            string folderPath = PathHelper.ExpandRegisteredPath(registeredPath);
            bool isDirectory = Directory.Exists(folderPath);
            UiThreadDispatcher.SafeBeginInvoke(this, () =>
            {
                if (!isDirectory || candidate.IsDisposed || !candidate.Visible || Data.IsLocked) return;
                var pos = (ButtonPosition)candidate.Tag!;
                if (!ReferenceEquals(GetCurrentTabData()?.GetButton(pos.Row, pos.Col), entry) ||
                    !string.Equals(entry.FileName, registeredPath, StringComparison.Ordinal)) return;
                if (fromKeyboard)
                {
                    if (keyboardMenuTarget != candidate || !candidate.Focused || operationId != longPressOperationId) return;
                    keyboardMenuTarget = null;
                }
                else
                {
                    if (!ReferenceEquals(longPressCandidate, candidate) ||
                        (MouseButtons & MouseButtons.Left) != MouseButtons.Left ||
                        !candidate.ClientRectangle.Contains(candidate.PointToClient(Cursor.Position)) ||
                        !longPressState.TryFire(operationId)) return;
                    longPressClickSuppressionTarget = candidate;
                }

#pragma warning disable CA2000
                var builder = new FolderPopupMenuBuilder(Handle, this);
                var menu = builder.Build(folderPath);
#pragma warning restore CA2000
                DiagnosticLog.Info("Button.FolderPopup", $"row={pos.Row} col={pos.Col}");
                menu.Show(candidate, fromKeyboard ? new Point(0, candidate.Height) : candidate.PointToClient(Cursor.Position));
                if (fromKeyboard) menu.GetNextItem(null, ArrowDirection.Down)?.Select();
            });
        });
    }

    #endregion

    #region 右クリックメニュー

    private Button? contextMenuTarget;

    private void ButtonContextMenu_Opening(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        ResetLongPress();
        var menu = (ContextMenuStrip)sender!;
        contextMenuTarget = menu.SourceControl as Button;
        if (contextMenuTarget is null)
        {
            e.Cancel = true;
            return;
        }

        var pos = (ButtonPosition)contextMenuTarget.Tag!;
        var tabData = GetCurrentTabData();
        var entry = tabData?.GetButton(pos.Row, pos.Col);

        bool hasCommand = entry is not null && !entry.IsEmpty;
        buttonContextMenu.Items[0].Enabled = hasCommand;
        buttonContextMenu.Items[1].Enabled = true;
        buttonContextMenu.Items[2].Enabled = hasCommand;
        buttonContextMenu.Items[6].Enabled = hasCommand;
    }

    private void ResetLongPress()
    {
        keyboardMenuTarget = null;
        longPressTimer.Stop();
        longPressOperationId = longPressState.Begin();
        longPressCandidate = null;
        longPressEntry = null;
        longPressClickSuppressionTarget = null;
    }

    private void GridButton_MouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button is not (MouseButtons.Left or MouseButtons.Right)) return;
        ResetLongPress();
        if (e.Button == MouseButtons.Right) return;

        var btn = (Button)sender!;
        var pos = (ButtonPosition)btn.Tag!;
        var tabData = GetCurrentTabData();
        var entry = tabData?.GetButton(pos.Row, pos.Col);
        if (entry is null || entry.IsEmpty) return;

        if (Data.IsLocked)
        {
            dragSource = btn;
            dragState.Start(entry, tabData!, e.Location);
        }
        else
        {
            longPressCandidate = btn;
            longPressEntry = entry;
            longPressStartPoint = e.Location;
            longPressStartTimestamp = Stopwatch.GetTimestamp();
            longPressTimer.Start();
        }
    }

    private void ButtonMenu_Execute(object? sender, EventArgs e)
    {
        if (contextMenuTarget is null) return;
        ExecuteGridButton(contextMenuTarget);
    }

    private void ButtonMenu_Edit(object? sender, EventArgs e)
    {
        if (contextMenuTarget is null) return;
        var pos = (ButtonPosition)contextMenuTarget.Tag!;
        var tabData = GetCurrentTabData();
        if (tabData is null) return;

        var entry = tabData.GetButton(pos.Row, pos.Col);
        bool isNew = entry is null || entry.IsEmpty;

        if (isNew)
        {
            entry = new ButtonEntry { Row = pos.Row, Col = pos.Col };
        }

        using var form = new EditCommandForm(entry!, isNew ? "登録" : "保存",
            owner.Drafts.Child(isNew ? (tabData, pos.Row, pos.Col) : entry!));
        if (form.ShowDialogOver(this) == DialogResult.OK)
        {
            if (isNew)
            {
                if (!entry!.IsEmpty)
                {
                    tabData.SetButton(pos.Row, pos.Col, entry);
                }
            }
            ShowEntry(contextMenuTarget!, entry);
            DiagnosticLog.Info("Button.Edit", $"row={pos.Row} col={pos.Col} isNew={isNew}");
            SaveData();
        }
    }

    private void ButtonMenu_OpenFolder(object? sender, EventArgs e)
    {
        if (contextMenuTarget is null) return;
        var pos = (ButtonPosition)contextMenuTarget.Tag!;
        var tabData = GetCurrentTabData();
        var entry = tabData?.GetButton(pos.Row, pos.Col);
        if (entry is null || entry.IsEmpty) return;

        ShellLaunchService.OpenDirectory(this, entry, owner.Config);
    }

    private void ButtonMenu_AssignFromCommand(object? sender, EventArgs e)
    {
        if (contextMenuTarget is null) return;
        var pos = (ButtonPosition)contextMenuTarget.Tag!;
        var tabData = GetCurrentTabData();
        if (tabData is null) return;

        using var dlg = new CommandSelectDialog(owner.CommandList);
        if (dlg.ShowDialogOver(this) == DialogResult.OK && dlg.SelectedCommand is not null)
        {
            var newEntry = ButtonEntry.FromCommand(dlg.SelectedCommand, pos.Row, pos.Col);
            tabData.SetButton(pos.Row, pos.Col, newEntry);
            ShowEntry(contextMenuTarget, newEntry);
            DiagnosticLog.Info("Button.AssignFromCommand", $"row={pos.Row} col={pos.Col}");
            SaveData();
        }
    }

    private void ButtonMenu_Delete(object? sender, EventArgs e)
    {
        if (contextMenuTarget is null) return;
        var pos = (ButtonPosition)contextMenuTarget.Tag!;
        var tabData = GetCurrentTabData();
        if (tabData is null) return;

        string? name = tabData.GetButton(pos.Row, pos.Col)?.Name;
        if (!ConfirmDialog.ShowDelete(this, string.IsNullOrEmpty(name) ? "このボタン" : $"「{name}」")) return;

        tabData.SetButton(pos.Row, pos.Col, null);
        ShowEntry(contextMenuTarget, null);
        DiagnosticLog.Info("Button.Delete", $"row={pos.Row} col={pos.Col}");
        SaveData();
    }

    #endregion

    #region ファイルD&D / ボタンD&D

    private void GridButton_MouseMove(object? sender, MouseEventArgs e)
    {
        if (ReferenceEquals(sender, longPressCandidate) &&
            (Math.Abs(e.Location.X - longPressStartPoint.X) > SystemInformation.DragSize.Width / 2 ||
             Math.Abs(e.Location.Y - longPressStartPoint.Y) > SystemInformation.DragSize.Height / 2))
        {
            // 押下中のフォルダ表示だけを止め、ファイルはボタンを離したときの押下時間で判定する。 pyfltr: allow-comment
            longPressTimer.Stop();
            longPressState.Cancel();
        }

        if (dragSource is null || !dragState.IsActive) return;
        if (e.Button != MouseButtons.Left) return;

        if (dragState.ShouldBeginDrag(e.Location, SystemInformation.DragSize))
        {
            var btn = (Button)sender!;
            btn.DoDragDrop(dragState.DragEntry!, DragDropEffects.Move);
            dragSource = null;
            dragState.Reset();
        }
    }

    private void GridButton_MouseUp(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            longPressTimer.Stop();
            longPressState.Cancel();
            longPressCandidate = null;
            longPressEntry = null;
        }

        if (e.Button == MouseButtons.Left)
        {
            dragSource = null;
            dragState.Reset();
        }
    }

    private void GridButton_DragEnter(object? sender, DragEventArgs e)
    {
        if (e.Data!.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effect = DragDropEffects.Link;
        }
        else if (dragSource is not null)
        {
            e.Effect = DragDropEffects.Move;
        }
        else
        {
            e.Effect = DragDropEffects.None;
        }
    }

    private void GridButton_DragDrop(object? sender, DragEventArgs e)
    {
        var btn = (Button)sender!;
        var pos = (ButtonPosition)btn.Tag!;
        var destTabData = GetCurrentTabData();
        if (destTabData is null) return;

        if (e.Data!.GetDataPresent(DataFormats.FileDrop))
        {
            string[] files = (string[])e.Data!.GetData(DataFormats.FileDrop)!;
            if (files.Length > 0)
            {
                var cmd = CommandFactory.FromFile(files[0]);
                var entry = ButtonEntry.FromCommand(cmd, pos.Row, pos.Col);
                destTabData.SetButton(pos.Row, pos.Col, entry);
                ShowEntry(btn, entry);
                SaveData();
            }
        }
        else if (dragSource is not null && dragState.IsActive && dragState.SourceTab is not null)
        {
            var srcPos = (ButtonPosition)dragSource.Tag!;
            var srcTabData = dragState.SourceTab;

            ButtonLauncherPresenter.SwapButtons(
                srcTabData, srcPos.Row, srcPos.Col,
                destTabData, pos.Row, pos.Col,
                dragState.DragEntry!);

            if (srcTabData != destTabData)
            {
                UpdateButton(FindTabPage(srcTabData), srcTabData, srcPos.Row, srcPos.Col);
            }
            UpdateButton(tabControl1.SelectedTab, destTabData, pos.Row, pos.Col);
            if (srcTabData == destTabData)
            {
                UpdateButton(tabControl1.SelectedTab, destTabData, srcPos.Row, srcPos.Col);
            }
            SaveData();
        }
    }

    private void TabControl1_DragOver(object? sender, DragEventArgs e)
    {
        if (dragSource is null) { e.Effect = DragDropEffects.None; return; }

        var pt = tabControl1.PointToClient(new Point(e.X, e.Y));
        int hit = TabControlHelper.HitTest(tabControl1, pt);
        if (hit >= 0) tabControl1.SelectedIndex = hit;
        e.Effect = DragDropEffects.Move;
    }

    private void TabControl1_DragDrop(object? sender, DragEventArgs e)
    {
    }

    #endregion

    #region タブ管理

    private void AddTab()
    {
        string? name = InputDialog.Prompt(this, "タブ名を入力してください:", "タブの追加", $"Tab{Data.Tabs.Count + 1}", "追加");
        if (name is null) return;

        var tab = new ButtonTab { Name = name };
        Data.Tabs.Add(tab);
        int tabIndex = Data.Tabs.Count - 1;

        var tabPage = new TabPage(name) { Tag = tab };
        BuildGrid(tabPage, tab);
        tabControl1.TabPages.Add(tabPage);
        tabControl1.SelectedTab = tabPage;
        DiagnosticLog.Info("Tab.Add", $"index={tabIndex}");
        SaveData();
    }

    private void RenameTab()
    {
        var tabPage = tabControl1.SelectedTab;
        if (tabPage is null) return;

        var tabData = (ButtonTab)tabPage.Tag!;
        string? name = InputDialog.Prompt(this, "新しいタブ名:", "タブ名の変更", tabData.Name, "変更");
        if (name is null) return;

        tabData.Name = name;
        tabPage.Text = name;
        int tabIndex = tabControl1.SelectedIndex;
        DiagnosticLog.Info("Tab.Rename", $"index={tabIndex}");
        SaveData();
    }

    private void SetDefaultTab()
    {
        ButtonLauncherPresenter.SetDefaultTab(Data, tabControl1.SelectedIndex);
        int tabIndex = tabControl1.SelectedIndex;
        DiagnosticLog.Info("Tab.SetDefault", $"index={tabIndex}");
        SaveData();
    }

    private void DeleteTab()
    {
        if (tabControl1.TabPages.Count <= 1)
        {
            MessageBox.Show(this, "最後のタブは削除できません。\n削除するには、タブ見出しの右クリックの「タブを追加」で別のタブを追加してから削除してください。",
                "エラー", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var tabPage = tabControl1.SelectedTab;
        if (tabPage is null) return;

        var tabData = (ButtonTab)tabPage.Tag!;
        if (!ConfirmDialog.ShowDelete(this, $"タブ「{tabData.Name}」")) return;

        int tabIndex = Data.Tabs.IndexOf(tabData);
        var result = ButtonLauncherPresenter.DeleteTab(Data, tabIndex);
        if (!result.Success) return;

        tabControl1.TabPages.Remove(tabPage);
        tabPage.Dispose();

        DiagnosticLog.Info("Tab.Delete", $"index={tabIndex}");
        SaveData();
    }

    private void MoveTab(int fromIndex, int toIndex)
    {
        ButtonLauncherPresenter.MoveTab(Data, fromIndex, toIndex);

        var tabPage = tabControl1.TabPages[fromIndex];
        tabControl1.TabPages.Remove(tabPage);
        tabControl1.TabPages.Insert(toIndex, tabPage);

        tabControl1.SelectedIndex = toIndex;
        DiagnosticLog.Info("Tab.Move", $"from={fromIndex} to={toIndex}");
        SaveData();
    }

    private void tabControl1_MouseWheel(object? sender, MouseEventArgs e)
    {
        TabControlHelper.SelectByWheel(tabControl1, e.Delta);
    }

    #endregion

    #region アイコン読み込み

    private void IconLoader_IconLoaded(object? sender, IconLoadedEventArgs e)
    {
        IconReceiver.Receive(this, iconLoader, e, icon =>
        {
            var btn = e.Arg as Button;
            if (btn is null || btn.IsDisposed) return;
            // 読込中に削除や変更をしたボタンへ、以前の項目のアイコンを出さない。 pyfltr: allow-comment
            var pos = (ButtonPosition)btn.Tag!;
            var tab = btn.Parent?.Parent?.Tag as ButtonTab;
            if (tab?.GetButton(pos.Row, pos.Col)?.FileName != e.FileName) return;
            SetImage(btn, icon.ToBitmap());
            btn.Parent?.Invalidate(true);
        });
    }

    #endregion

    #region ヘルパー

    public void ApplyGridSize()
    {
        ClientSize = ButtonLauncherPresenter.CalculateWindowSize(
            Data.Columns, Data.Rows,
            ScaledButtonWidth(), ScaledButtonHeight(),
            toolStrip1.Height, tabControl1.ItemSize.Height);
        BuildTabs();
    }

    int ScaledButtonWidth() => Math.Max(LogicalToDeviceUnits(ButtonWidth), Font.Height * 4);

    int ScaledButtonHeight() => Math.Max(LogicalToDeviceUnits(ButtonHeight), Font.Height * 5);

    private ButtonTab? GetCurrentTabData()
    {
        return tabControl1.SelectedTab?.Tag as ButtonTab;
    }

    private TabPage? FindTabPage(ButtonTab tabData)
    {
        foreach (TabPage page in tabControl1.TabPages)
        {
            if (page.Tag == tabData) return page;
        }
        return null;
    }

    private void SaveData()
    {
        Data.Save(owner.ReportSaveFailure, owner.ConfigurationBaseName);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            iconLoader.Dispose();
            longPressTimer?.Dispose();
            components?.Dispose();
        }
        base.Dispose(disposing);
        if (disposing)
        {
            // ボタンとタブコントロールがContextMenuStripとして参照するため、
            // base.Disposeが子の破棄を終えた後に解放する。
            buttonNames.Dispose();
            buttonContextMenu?.Dispose();
            tabContextMenu?.Dispose();
        }
    }

    #endregion
}
