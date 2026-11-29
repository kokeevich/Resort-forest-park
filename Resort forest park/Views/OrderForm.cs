using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using Resort_forest_park.Data;
using Resort_forest_park.Logic;

namespace Resort_forest_park.Views;

internal sealed class OrderForm : Grid
{
    public OrderForm(Window owner, RentalSession session, IReadOnlyList<Client> clients,
        IReadOnlyList<Service> services, Action<ClientDialog?> setDialog)
    {
        ColumnDefinitions.Add(new ColumnDefinition());
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        ColumnDefinitions.Add(new ColumnDefinition());
        RowDefinitions.Add(new RowDefinition());
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var directory = new DockPanel();
        Children.Add(directory);
        var searchClient = new TextBox { MaxLength = 250 };
        var clientTools = new StackPanel();
        SetDock(clientTools, Dock.Top);
        directory.Children.Add(clientTools);
        Controls.Field(clientTools, "Поиск клиента", searchClient);
        var selectedClient = Controls.Text("Клиент не выбран.");
        var clientStatus = Controls.Text("");
        SetDock(clientStatus, Dock.Bottom);
        directory.Children.Add(clientStatus);
        var clientGrid = Controls.Grid(("Код", "Code", null), ("ФИО", "FullName", null),
            ("Почта", "Email", null), ("Телефон", "Phone", null));
        var addClient = Controls.Button("Новый клиент", async (_, _) =>
        {
            var dialog = new ClientDialog(owner, session);
            setDialog(dialog);
            try
            {
                if (dialog.ShowDialog() == true && dialog.Client is { } created)
                {
                    clients = await Task.Run(session.Clients);
                    searchClient.Clear();
                    RefreshClients();
                    clientGrid.SelectedItem = clients.FirstOrDefault(x => x.Code == created.Code);
                    if (clientGrid.SelectedItem is { } selected)
                        clientGrid.ScrollIntoView(selected);
                }
            }
            catch (Exception error)
            {
                Controls.Message(owner, error);
            }
            finally
            {
                setDialog(null);
            }
        });
        clientTools.Children.Add(addClient);
        clientTools.Children.Add(selectedClient);
        directory.Children.Add(clientGrid);
        Client? client = null;
        clientGrid.SelectionChanged += (_, _) =>
        {
            if (clientGrid.SelectedItem is Client selection)
                client = selection;
            selectedClient.Text = client is null ? "Клиент не выбран." : $"Клиент: {client.FullName} · {client.Code}";
        };
        searchClient.TextChanged += (_, _) => RefreshClients();
        RefreshClients();

        var catalog = new DockPanel();
        SetColumn(catalog, 2);
        Children.Add(catalog);
        var serviceTools = new StackPanel();
        SetDock(serviceTools, Dock.Top);
        catalog.Children.Add(serviceTools);
        var searchService = new TextBox { MaxLength = 180 };
        Controls.Field(serviceTools, "Поиск услуги", searchService);
        var serviceStatus = Controls.Text("");
        serviceTools.Children.Add(serviceStatus);
        var serviceGrid = Controls.Grid(("Код", "Code", null), ("Услуга", "Name", null), ("Руб./ч", "HourlyPrice", "N2"));
        var positions = new ObservableCollection<Service>();
        var positionsGrid = Controls.Grid(("Услуга в заказе", "Name", null), ("Руб./ч", "HourlyPrice", "N2"));
        positionsGrid.ItemsSource = positions;
        var serviceActions = new StackPanel { Orientation = Orientation.Horizontal };
        var addService = Controls.Button("Добавить услугу", (_, _) =>
        {
            if (serviceGrid.SelectedItem is Service service)
                positions.Add(service);
        });
        var removeService = Controls.Button("Убрать позицию", (_, _) =>
        {
            if (positionsGrid.SelectedIndex >= 0)
                positions.RemoveAt(positionsGrid.SelectedIndex);
        });
        addService.IsEnabled = false;
        removeService.IsEnabled = false;
        serviceGrid.SelectionChanged += (_, _) => addService.IsEnabled = serviceGrid.SelectedItem is Service;
        positionsGrid.SelectionChanged += (_, _) => removeService.IsEnabled = positionsGrid.SelectedIndex >= 0;
        serviceActions.Children.Add(addService);
        serviceActions.Children.Add(removeService);
        var tables = new Grid();
        tables.RowDefinitions.Add(new RowDefinition());
        tables.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        tables.RowDefinitions.Add(new RowDefinition());
        SetRow(serviceActions, 1);
        SetRow(positionsGrid, 2);
        tables.Children.Add(serviceGrid);
        tables.Children.Add(serviceActions);
        tables.Children.Add(positionsGrid);
        catalog.Children.Add(tables);
        searchService.TextChanged += (_, _) => RefreshServices();
        RefreshServices();

        var footer = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
        SetRow(footer, 1);
        SetColumnSpan(footer, 3);
        Children.Add(footer);
        var checkout = new StackPanel { Orientation = Orientation.Horizontal };
        footer.Children.Add(checkout);
        checkout.Children.Add(Controls.Text("Срок проката, мин."));
        var duration = new TextBox { Text = "60", Width = 75, MaxLength = 8, Margin = new Thickness(8, 3, 12, 2) };
        checkout.Children.Add(duration);
        var total = Controls.Text("");
        total.Margin = new Thickness(0, 3, 14, 3);
        checkout.Children.Add(total);
        var feedback = Controls.Text("");
        footer.Children.Add(feedback);
        checkout.Children.Add(Controls.Button("Сохранить заказ", async (_, _) =>
        {
            var selectedClientRecord = client;
            var selectedServices = positions.ToArray();
            var minutes = Minutes();
            IsEnabled = false;
            try
            {
                var orderNumber = await Task.Run(() => session.AddOrder(selectedClientRecord, selectedServices, minutes));
                feedback.Text = $"Заказ № {orderNumber} сохранён.";
                positions.Clear();
                client = null;
                clientGrid.UnselectAll();
                selectedClient.Text = "Клиент не выбран.";
            }
            catch (Exception error)
            {
                Controls.Message(owner, error);
            }
            finally
            {
                IsEnabled = true;
            }
        }, true));
        duration.TextChanged += (_, _) => RefreshTotal();
        positions.CollectionChanged += (_, _) => RefreshTotal();
        RefreshTotal();

        int? Minutes() => int.TryParse(duration.Text, out var value) && value > 0 ? value : null;

        void RefreshTotal() => total.Text = Minutes() is { } minutes
            ? $"Итого: {RentalSession.Total(positions, minutes):N2} ₽" : "Итого: —";

        void RefreshClients()
        {
            var query = searchClient.Text.Trim();
            var matches = clients.Where(item => Search(query, item.Code.ToString(), item.FullName, item.Email,
                item.Address, item.BirthDate, item.PassportSeries, item.PassportNumber,
                $"{item.PassportSeries} {item.PassportNumber}", item.Phone)).ToArray();
            clientGrid.ItemsSource = matches;
            clientStatus.Text = matches.Length == 0 ? "Клиенты не найдены." : $"Клиентов: {matches.Length}";
        }

        void RefreshServices()
        {
            var query = searchService.Text.Trim();
            var matches = services.Where(item => Search(query, item.Id.ToString(), item.Code,
                item.Name, item.HourlyPrice.ToString(), item.HourlyPrice.ToString("N2"))).ToArray();
            serviceGrid.ItemsSource = matches;
            serviceStatus.Text = matches.Length == 0 ? "Услуги не найдены." : $"Услуг: {matches.Length}";
        }
    }

    private static bool Search(string query, params string?[] fields) =>
        query.Length == 0 || fields.Any(field => field?.Contains(query, StringComparison.CurrentCultureIgnoreCase) == true);

    private static void SetDock(UIElement element, Dock dock) => DockPanel.SetDock(element, dock);
}
