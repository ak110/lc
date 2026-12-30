namespace Launcher.UI;

public static class FormsHelper
{
    internal const int DialogMargin = 8;

    /// <summary>
    /// WinForms では親が TopMost、子が非 TopMost のとき、Zオーダーの再評価時に
    /// 子が親の裏に回ることがあるため、その対処として使用する。
    /// </summary>
    public static DialogResult ShowDialogOver(this Form dialog, IWin32Window? owner)
    {
        if (dialog.TopMost || owner is Form { TopMost: true })
        {
            // ShowDialogの前からTopMostだと、親を無効化する前にアクティブになり、ランチャーが隠れる。 pyfltr: allow-comment
            dialog.TopMost = false;
            dialog.Load += (_, _) => dialog.TopMost = true;
        }
        return dialog.ShowDialog(owner);
    }

    public static void SetLocationWithClip(this Control form, Point pos)
    {
        double distance = double.MaxValue;
        Rectangle result = form.Bounds;
        foreach (Screen screen in Screen.AllScreens)
        {
            var candidate = ClipBounds(pos, form.Size, screen.WorkingArea);
            double dx = (double)candidate.X - pos.X;
            double dy = (double)candidate.Y - pos.Y;
            double candidateDistance = dx * dx + dy * dy;
            if (candidateDistance < distance)
            {
                distance = candidateDistance;
                result = candidate;
            }
        }
        form.Bounds = result;
    }

    public static void CenterOnCursor(Control form)
    {
        Point cursor = Cursor.Position;
        var position = new Point(cursor.X - form.Width / 2, cursor.Y - form.Height / 2);
        form.Bounds = ClipBounds(position, form.Size, Screen.FromPoint(cursor).WorkingArea);
    }

    internal static void ScaleWithInitialFont(this Form form)
    {
        float previousSize = form.Font.SizeInPoints;
        form.FontChanged += (_, _) =>
        {
            // WinFormsはハンドルの作成前にフォントを変えても、以前の拡大率を使う。 pyfltr: allow-comment
            if (form.IsHandleCreated) return;
            float ratio = form.Font.SizeInPoints / previousSize;
            previousSize = form.Font.SizeInPoints;
            form.Scale(new SizeF(ratio, ratio));
        };
    }

    internal static void SetScheduleFont(this Form form, params ListBox[] lists)
    {
        form.Load += (_, _) =>
        {
            var font = new Font("MS ゴシック", form.Font.SizeInPoints * 11f / 9f);
            form.Disposed += (_, _) => font.Dispose();
            foreach (var list in lists) list.Font = font;
        };
    }

    public static void FitToWorkingArea(this Form form, ContentsPanel contents, Rectangle? workingArea)
    {
        form.Load += (_, _) =>
        {
            var area = workingArea ?? Screen.FromControl(form).WorkingArea;
            if (form.Width <= area.Width && form.Height <= area.Height) return;
            var size = form.Size + new Size(SystemInformation.VerticalScrollBarWidth, 0);
            int width = form.Width;
            form.Bounds = ClipBounds(form.Location, size, area);
            int addedWidth = form.Width - width;
            if (addedWidth > 0)
            {
                if (form.AcceptButton is Control accept) accept.Left -= addedWidth;
                if (form.CancelButton is Control cancel) cancel.Left -= addedWidth;
            }
            ScrollToInputs(contents);
        };
    }

    private static void ScrollToInputs(ContentsPanel contents)
    {
        var inputs = contents.Controls.Cast<Control>()
            .SelectMany(control => control.Controls.Cast<Control>().Prepend(control)).ToList();
        foreach (var container in inputs.OfType<ContainerControl>())
        {
            foreach (var target in container.Controls.Cast<Control>().Prepend(container))
            {
                target.Enter += (_, _) => contents.ScrollControlIntoView(container);
            }
        }
        foreach (var input in inputs.Where(input => input is ComboBox or NumericUpDown))
        {
            input.MouseWheel += (_, e) =>
            {
                if (input is ComboBox { DroppedDown: true }) return;
                ((HandledMouseEventArgs)e).Handled = true;
                var position = contents.AutoScrollPosition;
                contents.AutoScrollPosition = new Point(-position.X, -position.Y - e.Delta);
            };
        }
    }

    private static Rectangle ClipBounds(Point position, Size size, Rectangle area)
    {
        size = new Size(Math.Min(size.Width, area.Width), Math.Min(size.Height, area.Height));
        return new Rectangle(
            Math.Clamp(position.X, area.Left, area.Right - size.Width),
            Math.Clamp(position.Y, area.Top, area.Bottom - size.Height),
            size.Width, size.Height);
    }

    #region リストボックス・コンボボックスなど

    public static void SetArray<T>(ListBox c, List<T> a) where T : ICloneable
    {
        InnerSetArray(c, a.ConvertAll(x => x.Clone()).ToArray());
    }
    static void InnerSetArray(ListBox c, object[] a)
    {
        int n = c.SelectedIndex;
        c.BeginUpdate();
        c.Items.Clear();
        c.Items.AddRange(a);
        if (0 < a.Length) c.SelectedIndex = Math.Min(Math.Max(n, 0), a.Length - 1);
        c.EndUpdate();
    }
    public static List<T> GetArray<T>(ListBox c)
    {
        List<T> array = [];
        foreach (object item in c.Items)
        {
            array.Add((T)item);
        }
        return array;
    }

    public static void Insert(ListBox listBox, object item)
    {
        System.Diagnostics.Debug.Assert(listBox.SelectionMode == SelectionMode.One);
        if (0 < listBox.Items.Count)
        {
            int i = Math.Min(Math.Max(listBox.SelectedIndex + 1, 0),
                listBox.Items.Count);
            listBox.Items.Insert(i, item);
        }
        else
        {
            listBox.Items.Add(item);
        }
        listBox.SelectedItem = item;
    }

    public static void UpSelected(ListBox listBox)
    {
        System.Diagnostics.Debug.Assert(listBox.SelectionMode == SelectionMode.One);
        int i = listBox.SelectedIndex;
        if (0 <= i - 1 && i < listBox.Items.Count)
        {
            object item = listBox.Items[i];
            listBox.Items[i] = listBox.Items[i - 1];
            listBox.Items[i - 1] = item;
            listBox.SelectedItem = item;
        }
    }

    public static void DownSelected(ListBox listBox)
    {
        System.Diagnostics.Debug.Assert(listBox.SelectionMode == SelectionMode.One);
        int i = listBox.SelectedIndex;
        if (0 <= i && i + 1 < listBox.Items.Count)
        {
            object item = listBox.Items[i];
            listBox.Items[i] = listBox.Items[i + 1];
            listBox.Items[i + 1] = item;
            listBox.SelectedItem = item;
        }
    }

    public static void RemoveSelected(ListBox listBox)
    {
        System.Diagnostics.Debug.Assert(listBox.SelectionMode == SelectionMode.One);
        int i = listBox.SelectedIndex;
        if (0 <= i && i < listBox.Items.Count)
        {
            listBox.Items.RemoveAt(i);
            int n = Math.Min(Math.Max(i, 0), listBox.Items.Count - 1);
            if (0 <= n && n < listBox.Items.Count)
            {
                listBox.SelectedIndex = n;
            }
        }
    }

    #endregion
}
