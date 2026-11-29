using System.Windows;

namespace DeskFolders.Views;

public partial class InputDialog : Window
{
    private InputDialog(string title, string label, string initial)
    {
        InitializeComponent();
        Title = title;
        LabelText.Text = label;
        Input.Text = initial;
        Loaded += (_, _) =>
        {
            Input.Focus();
            Input.SelectAll();
        };
    }

    /// <summary>显示输入框，取消时返回 null。</summary>
    public static string? Show(Window? owner, string title, string label, string initial)
    {
        var dialog = new InputDialog(title, label, initial);
        if (owner is not null)
        {
            dialog.Owner = owner;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        return dialog.ShowDialog() == true ? dialog.Input.Text : null;
    }

    private void Ok_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
