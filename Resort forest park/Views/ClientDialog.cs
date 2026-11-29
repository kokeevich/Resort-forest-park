using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Resort_forest_park.Data;
using Resort_forest_park.Logic;

namespace Resort_forest_park.Views;

internal sealed class ClientDialog : Window
{
    public Client? Client { get; private set; }

    public ClientDialog(Window owner, RentalSession session)
    {
        Owner = owner;
        Title = "Курортный лесопарк — новый клиент";
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Style = (Style)FindResource(typeof(Window));
        Width = 500;
        MinWidth = 420;
        MinHeight = 450;
        Height = 690;
        var layout = new DockPanel();
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        header.SetResourceReference(Panel.BackgroundProperty, "Secondary");
        var logo = new Image
        {
            Width = 42, Height = 42, Margin = new Thickness(12, 8, 12, 8),
            Source = new BitmapImage(new Uri("pack://application:,,,/Assets/logo.png"))
        };
        header.Children.Add(logo);
        header.Children.Add(new TextBlock { Text = "Новый клиент", VerticalAlignment = VerticalAlignment.Center, FontSize = 20 });
        DockPanel.SetDock(header, Dock.Top);
        layout.Children.Add(header);

        var fields = new StackPanel { Margin = new Thickness(20, 0, 20, 12) };
        var code = Add("Код клиента", 18);
        var email = Add("Электронная почта", 254);
        var name = Add("ФИО", 160);
        var address = Add("Адрес", 250);
        var birth = new DatePicker { DisplayDateEnd = DateTime.Today };
        Controls.Field(fields, "Дата рождения", birth);
        var series = Add("Серия паспорта", 4);
        var number = Add("Номер паспорта", 6);
        var phone = Add("Телефон", 26);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        var save = Controls.Button("Сохранить", async (_, _) =>
        {
            var values = new[] { code, name, email, address, series, number, phone }
                .Select(input => input.Text.Trim()).ToArray();
            var date = birth.SelectedDate;
            fields.IsEnabled = false;
            try
            {
                Client = await Task.Run(() => session.AddClient(values[0], values[1], values[2], values[3],
                    date, values[4], values[5], values[6]));
                if (IsVisible)
                    DialogResult = true;
            }
            catch (Exception error)
            {
                if (IsVisible)
                    Controls.Message(this, error);
            }
            finally
            {
                fields.IsEnabled = true;
            }
        }, true);
        save.IsDefault = true;
        buttons.Children.Add(save);
        buttons.Children.Add(new Button { Content = "Отмена", IsCancel = true });
        fields.Children.Add(buttons);
        layout.Children.Add(new ScrollViewer { Content = fields, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = layout;
        Loaded += (_, _) => code.Focus();

        TextBox Add(string label, int length)
        {
            var field = new TextBox { MaxLength = length };
            Controls.Field(fields, label, field);
            return field;
        }
    }
}
