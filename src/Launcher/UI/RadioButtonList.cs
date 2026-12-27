using System.Collections;
using System.ComponentModel;

namespace Launcher.UI;

[DefaultProperty("Items")]
public partial class RadioButtonList : UserControl
{
    object lockObject = new();
    int selectedIndex;
    List<RadioButton> items = [];
    int columnCount = 1;

    [DefaultValue(1)]
    public int ColumnCount
    {
        get => columnCount;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            columnCount = value;
            UpdateLayout();
        }
    }

    public RadioButtonList()
    {
        InitializeComponent();
    }

    void radioButton_CheckedChanged(object? sender, EventArgs e)
    {
        RadioButton r = (RadioButton)sender!;
        if (r.Checked)
        {
            selectedIndex = items.IndexOf(r);
        }
    }

    [DefaultValue(0)]
    public int SelectedIndex
    {
        get { return selectedIndex; }
        set
        {
            lock (lockObject)
            {
                if (selectedIndex != value)
                {
                    if (value == -1)
                    {
                        items[selectedIndex].Checked = false;
                    }
                    else
                    {
                        items[value].Checked = true;
                    }
                }
            }
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public object? SelectedItem
    {
        get
        {
            lock (lockObject)
            {
                if (0 <= selectedIndex && selectedIndex < items.Count)
                {
                    return items[selectedIndex].Tag;
                }
            }
            return null;
        }
        set
        {
            lock (lockObject)
            {
                SelectedIndex = items.FindIndex(delegate (RadioButton r) { return r.Tag?.Equals(value) == true; });
            }
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public object?[] Items
    {
        get
        {
            object?[] array = new object?[items.Count];
            new ObjectCollection(this).CopyTo(array, 0);
            return array;
        }
        set
        {
            lock (lockObject)
            {
                items.Clear();
                new ObjectCollection(this).AddRange(value);
            }
        }
    }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string?[] StringItems
    {
        get { return Array.ConvertAll(Items, x => x?.ToString()); }
        set { Items = value!; }
    }

    protected override void ScaleControl(SizeF factor, BoundsSpecified specified)
    {
        base.ScaleControl(factor, specified & ~BoundsSpecified.Size);
        UpdateLayout();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        UpdateLayout();
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        UpdateLayout();
    }

    void UpdateLayout()
    {
        lock (lockObject)
        {
            SuspendLayout();
            Controls.Clear();
            foreach (var r in items)
            {
                Controls.Add(r);
            }
            int gap = LogicalToDeviceUnits(4);
            int minSize = LogicalToDeviceUnits(8);
            int[] widths = new int[columnCount];
            int rowHeight = 0;
            for (int i = 0; i < items.Count; i++)
            {
                var r = items[i];
                widths[i % columnCount] = Math.Max(widths[i % columnCount], r.PreferredSize.Width);
                rowHeight = Math.Max(rowHeight, r.PreferredSize.Height);
            }
            int x = 0;
            for (int i = 0; i < items.Count; i++)
            {
                if (i % columnCount == 0) x = 0;
                var r = items[i];
                r.TabIndex = i;
                r.Location = new Point(x, i / columnCount * rowHeight);
                x += widths[i % columnCount] + gap;
            }
            ClientSize = new Size(Math.Max(minSize, widths.Sum() + (columnCount - 1) * gap),
                Math.Max(minSize, (items.Count + columnCount - 1) / columnCount * rowHeight));
            ResumeLayout(true);
        }
    }

    [ListBindable(false)]
    public class ObjectCollection : IList, ICollection, IEnumerable
    {
        RadioButtonList owner;

        public ObjectCollection(RadioButtonList owner)
        {
            this.owner = owner;
        }

        public int Count
        {
            get { return owner.items.Count; }
        }

        public bool IsReadOnly
        {
            get { return false; }
        }

        [DesignerSerializationVisibility(0)]
        [Browsable(false)]
        public virtual object? this[int index]
        {
            get
            {
                lock (owner.lockObject)
                {
                    if (index < 0 || owner.items.Count <= index)
                        throw new ArgumentOutOfRangeException(nameof(index));
                    return owner.items[index].Tag;
                }
            }
            set
            {
                lock (owner.lockObject)
                {
                    if (index < 0 || owner.items.Count <= index)
                        throw new ArgumentOutOfRangeException(nameof(index));
                    owner.items[index].Tag = value!;
                    owner.items[index].Text = value?.ToString() ?? "";
                }
            }
        }

        public int Add(object? item)
        {
            ArgumentNullException.ThrowIfNull(item);
            lock (owner.lockObject)
            {
                owner.items.Add(CreateRadioButton(item));
                owner.UpdateLayout();
                return owner.items.Count - 1;
            }
        }

        public void AddRange(object?[] items)
        {
            foreach (object? v in items)
            {
                Add(v);
            }
        }

        public virtual void Clear()
        {
            lock (owner.lockObject)
            {
                foreach (RadioButton r in owner.items) r.Dispose();
                owner.items.Clear();
            }
        }

        public bool Contains(object? value)
        {
            return owner.items.Exists(delegate (RadioButton r) { return r.Tag?.Equals(value) == true; });
        }

        public void CopyTo(object?[] destination, int arrayIndex)
        {
            for (int i = 0; i < owner.items.Count; i++)
            {
                destination[arrayIndex + i] = owner.items[i].Tag;
            }
        }

        public IEnumerator GetEnumerator()
        {
            foreach (RadioButton item in owner.items)
            {
                yield return item.Tag;
            }
        }

        public int IndexOf(object? value)
        {
            ArgumentNullException.ThrowIfNull(value);

            return owner.items.FindIndex(delegate (RadioButton r) { return r.Tag?.Equals(value) == true; });
        }

        public void Insert(int index, object? item)
        {
            ArgumentNullException.ThrowIfNull(item);
            lock (owner.lockObject)
            {
#pragma warning disable CA2000
                owner.items.Insert(index, CreateRadioButton(item));
#pragma warning restore CA2000
                owner.UpdateLayout();
            }
        }

        public void Remove(object? value)
        {
            Remove(IndexOf(value));
        }

        public void RemoveAt(int index)
        {
            lock (owner.lockObject)
            {
                owner.items.RemoveAt(index);
                owner.UpdateLayout();
            }
        }

        #region IList メンバ

        bool IList.IsFixedSize
        {
            get { return false; }
        }

        #endregion

        #region ICollection メンバ

        void ICollection.CopyTo(Array array, int index)
        {
            for (int i = 0; i < owner.items.Count; i++)
            {
                array.SetValue(owner.items[i].Tag, index + i);
            }
        }

        bool ICollection.IsSynchronized
        {
            get { return true; }
        }

        object ICollection.SyncRoot
        {
            get { return owner.lockObject; }
        }

        #endregion

        private RadioButton CreateRadioButton(object item)
        {
            var r = new RadioButton();
            r.Tag = item;
            r.Text = item.ToString() ?? "";
            r.Checked = owner.items.Count == owner.selectedIndex;
            r.AutoSize = true;
            r.UseVisualStyleBackColor = true;
            r.TabStop = true;
            r.CheckedChanged += new EventHandler(owner.radioButton_CheckedChanged);
            return r;
        }
    }
}
