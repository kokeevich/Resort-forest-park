using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace Resort_forest_park.Views;

internal static class Controls
{
    public static Button Button(string caption, RoutedEventHandler handler, bool primary = false)
    {
        var button = new Button { Content = caption };
        if (primary)
            button.SetResourceReference(FrameworkElement.StyleProperty, "PrimaryButton");
        button.Click += handler;
        return button;
    }

    public static TextBlock Text(string text) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 3)
    };

    public static void Field(Panel panel, string label, Control input)
    {
        panel.Children.Add(new Label { Content = label, Target = input, Padding = new Thickness(0, 4, 0, 0) });
        panel.Children.Add(input);
    }

    public static DataGrid Grid(params (string Label, string Path, string? Format)[] columns)
    {
        var grid = new DataGrid();
        foreach (var (label, path, format) in columns)
        {
            grid.Columns.Add(new DataGridTextColumn
            {
                Header = label,
                Binding = new Binding(path) { StringFormat = format },
                Width = new DataGridLength(1, DataGridLengthUnitType.Star),
                MinWidth = 60
            });
        }
        return grid;
    }

    public static void Message(Window owner, Exception error)
    {
        var text = error is InvalidOperationException
            ? error.Message
            : "Не удалось обратиться к базе. Проверьте имя экземпляра SQL Server в connection.txt и права доступа к базе ResortForestPark, затем повторите действие.";
        MessageBox.Show(owner, text, "Курортный лесопарк", MessageBoxButton.OK, MessageBoxImage.Warning);
    }
}
