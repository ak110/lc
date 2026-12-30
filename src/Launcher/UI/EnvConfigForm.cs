using Launcher.Core;

namespace Launcher.UI;

public partial class EnvConfigForm : Form
{
    List<string> replaceEnv;

    public List<string> ReplaceEnv
    {
        get { return replaceEnv; }
    }

    public EnvConfigForm(List<string> replaceEnv, DraftNode draft)
    {
        InitializeComponent();
        this.ScaleWithInitialFont();

        this.replaceEnv = [.. replaceEnv];
        DialogDraft.Attach(this, draft, buttonCancel, this.replaceEnv, ShowValue,
            () => FormsHelper.GetArray<string>(listBox2));
    }

    private void ShowValue(List<string> names)
    {
        FormsHelper.SetArray(listBox2, names);

        listBox1.Items.Clear();
        foreach (System.Collections.DictionaryEntry p in Environment.GetEnvironmentVariables())
        {
            string? value = p.Value?.ToString();
            if (value is not null && (Directory.Exists(value) || File.Exists(value)))
            {
                string? name = p.Key?.ToString();
                if (name is not null && !names.Contains(name))
                {
                    listBox1.Items.Add(name);
                }
            }
        }
    }

    private void buttonOk_Click(object? sender, EventArgs e)
    {
        replaceEnv = FormsHelper.GetArray<string>(listBox2);
    }

    private void button1_Click(object? sender, EventArgs e)
    {
        string? item = listBox1.SelectedItem as string;
        if (item is not null)
        {
            FormsHelper.RemoveSelected(listBox1);
            listBox2.Items.Add(item);
        }
    }

    private void button2_Click(object? sender, EventArgs e)
    {
        string? item = listBox2.SelectedItem as string;
        if (item is not null)
        {
            FormsHelper.RemoveSelected(listBox2);
            listBox1.Items.Add(item);
        }
    }
}
