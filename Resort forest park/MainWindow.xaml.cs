using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Resort_forest_park.Data;
using Resort_forest_park.Logic;
using Resort_forest_park.Views;

namespace Resort_forest_park;

public partial class MainWindow : Window
{
    private readonly RentalStore store = new(RentalStore.DatabasePath());
    private readonly Authentication auth;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private RentalSession? session;
    private ClientDialog? clientDialog;
    private bool warned;
    private LoginGate gate = new(0, null);
    private TextBox login = null!;
    private PasswordBox password = null!;
    private TextBox visiblePassword = null!;
    private StackPanel captchaPanel = null!;
    private Canvas captchaImage = null!;
    private TextBox captchaAnswer = null!;
    private Button signIn = null!;
    private TextBlock lockNotice = null!;
    private string challenge = "";
    private bool authenticating;

    public MainWindow()
    {
        InitializeComponent();
        auth = new Authentication(store, Environment.MachineName);
        ShowLogin();
        Loaded += async (_, _) =>
        {
            await LoadGate();
            timer.Start();
        };
        timer.Tick += async (_, _) => await Tick();
        Closed += (_, _) => timer.Stop();
    }

    private async Task LoadGate()
    {
        try
        {
            gate = await Task.Run(auth.Gate);
            RefreshGate();
        }
        catch (Exception error)
        {
            Controls.Message(this, error);
        }
    }

    private void SetPage(string title)
    {
        PageTitle.Text = title;
        Title = $"Курортный лесопарк — {title.ToLowerInvariant()}";
    }

    private void ShowLogin()
    {
        SetPage("Вход сотрудника");
        EmployeeLabel.Text = "";
        SessionClock.Text = "";
        EmployeePhoto.Source = null;
        SignOutButton.Visibility = Visibility.Collapsed;
        var form = new StackPanel { Width = 365, HorizontalAlignment = HorizontalAlignment.Center };
        form.Children.Add(new TextBlock
        {
            Text = "Вход сотрудника точки проката", FontSize = 21,
            FontWeight = FontWeights.Bold, Margin = new Thickness(0, 8, 0, 14)
        });
        login = new TextBox { MaxLength = 100 };
        Controls.Field(form, "_Логин", login);
        password = new PasswordBox { MaxLength = 200 };
        visiblePassword = new TextBox { MaxLength = 200, Visibility = Visibility.Collapsed };
        Controls.Field(form, "_Пароль", password);
        form.Children.Add(visiblePassword);
        var showPassword = new CheckBox { Content = "Показать пароль", Margin = new Thickness(0, 0, 0, 8) };
        showPassword.Checked += (_, _) =>
        {
            visiblePassword.Text = password.Password;
            password.Clear();
            password.Visibility = Visibility.Collapsed;
            visiblePassword.Visibility = Visibility.Visible;
            visiblePassword.Focus();
        };
        showPassword.Unchecked += (_, _) =>
        {
            password.Password = visiblePassword.Text;
            visiblePassword.Clear();
            visiblePassword.Visibility = Visibility.Collapsed;
            password.Visibility = Visibility.Visible;
            password.Focus();
        };
        form.Children.Add(showPassword);
        captchaPanel = new StackPanel();
        captchaImage = new Canvas { Width = 170, Height = 55, HorizontalAlignment = HorizontalAlignment.Left,
            Background = (Brush)FindResource("Secondary"), ClipToBounds = true };
        captchaPanel.Children.Add(captchaImage);
        captchaPanel.Children.Add(Controls.Button("Обновить изображение", (_, _) => RefreshCaptcha()));
        captchaAnswer = new TextBox { MaxLength = 3 };
        Controls.Field(captchaPanel, "Три символа с изображения", captchaAnswer);
        form.Children.Add(captchaPanel);
        signIn = Controls.Button("Войти", async (_, _) => await SignIn(), true);
        signIn.IsDefault = true;
        form.Children.Add(signIn);
        lockNotice = Controls.Text("");
        form.Children.Add(lockNotice);
        Workspace.Content = new ScrollViewer { Content = form, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        challenge = "";
        RefreshGate();
        login.Focus();
    }

    private void RefreshCaptcha()
    {
        challenge = Authentication.NewCaptcha();
        captchaAnswer.Clear();
        captchaImage.Children.Clear();
        for (var i = 0; i < challenge.Length; i++)
        {
            var character = new TextBlock
            {
                Text = challenge[i].ToString(), FontSize = 29, FontWeight = FontWeights.Bold,
                RenderTransform = new RotateTransform(Random.Shared.Next(-17, 18))
            };
            Canvas.SetLeft(character, 22 + 44 * i);
            Canvas.SetTop(character, i == 1 ? 1 : 13);
            captchaImage.Children.Add(character);
        }
        for (var i = 0; i < 4; i++)
            captchaImage.Children.Add(new Line { X1 = 0, X2 = 170, Y1 = Random.Shared.Next(10, 46),
                Y2 = Random.Shared.Next(10, 46), Stroke = Brushes.DarkSlateGray, StrokeThickness = 1 });
    }

    private void RefreshGate()
    {
        var blocked = gate.BlockedUntil - DateTimeOffset.UtcNow;
        signIn.IsEnabled = !authenticating && !(blocked > TimeSpan.Zero);
        var requiresCaptcha = gate.Failures >= Authentication.CaptchaThreshold;
        captchaPanel.Visibility = requiresCaptcha ? Visibility.Visible : Visibility.Collapsed;
        if (requiresCaptcha && challenge.Length == 0)
            RefreshCaptcha();
        lockNotice.Text = blocked > TimeSpan.Zero
            ? $"Вход заблокирован. Осталось {Math.Ceiling(blocked.Value.TotalSeconds):0} с."
            : "";
    }

    private async Task SignIn()
    {
        var enteredLogin = login.Text;
        var enteredPassword = visiblePassword.IsVisible ? visiblePassword.Text : password.Password;
        if (string.IsNullOrWhiteSpace(enteredLogin) || enteredPassword.Length == 0)
        {
            Notice.Text = "Введите логин и пароль.";
            return;
        }
        var answer = captchaAnswer.Text;
        var currentChallenge = challenge;
        authenticating = true;
        Workspace.IsEnabled = false;
        RefreshGate();
        try
        {
            var result = await Task.Run(() => auth.SignIn(enteredLogin, enteredPassword, answer, currentChallenge));
            gate = result.Gate;
            if (result.Employee is { } employee)
            {
                session = new RentalSession(store, employee);
                warned = false;
                Notice.Text = "";
                ShowSession(employee);
            }
            else
            {
                Notice.Text = "Вход не выполнен. Проверьте логин, пароль и символы с изображения.";
                password.Clear();
                visiblePassword.Clear();
                if (gate.Failures >= Authentication.CaptchaThreshold)
                    RefreshCaptcha();
            }
        }
        catch (Exception error)
        {
            Controls.Message(this, error);
        }
        finally
        {
            authenticating = false;
            Workspace.IsEnabled = true;
            if (session is null)
                RefreshGate();
        }
    }

    private void ShowSession(Employee employee)
    {
        var roleName = employee.Role switch
        {
            Role.Seller => "Продавец",
            Role.Supervisor => "Старший смены",
            _ => "Администратор"
        };
        EmployeeLabel.Text = $"{employee.FullName} · {roleName}";
        if (employee.Photo is not null)
        {
            try
            {
                EmployeePhoto.Source = new BitmapImage(new Uri(
                    $"pack://application:,,,/Assets/Employees/{Uri.EscapeDataString(employee.Photo)}"));
            }
            catch (System.IO.IOException)
            {
                EmployeePhoto.Source = null;
            }
        }
        SignOutButton.Visibility = Visibility.Visible;
        ShowHome();
        _ = Tick();
    }

    private async Task Tick()
    {
        if (session is null)
        {
            RefreshGate();
            return;
        }
        var remaining = session.Remaining;
        if (remaining <= TimeSpan.Zero)
        {
            session = null;
            if (clientDialog is { IsVisible: true } dialog)
                dialog.Close();
            gate = new LoginGate(0, DateTimeOffset.UtcNow + Authentication.SessionLock);
            Notice.Text = "Время сеанса истекло.";
            ShowLogin();
            try
            {
                gate = await Task.Run(auth.LockAfterSession);
                RefreshGate();
            }
            catch (Exception error)
            {
                Controls.Message(this, error);
            }
            return;
        }
        SessionClock.Text = $"До конца сеанса {remaining:hh\\:mm\\:ss}";
        if (!warned && remaining <= Authentication.SessionWarning)
        {
            warned = true;
            Notice.Text = "До окончания сеанса осталось 5 минут. Сохраните заказ.";
        }
    }

    private void SignOut(object sender, RoutedEventArgs args)
    {
        session = null;
        Notice.Text = "";
        ShowLogin();
    }

    private void ShowHome()
    {
        if (session is not { } active)
            return;
        SetPage("Рабочее место");
        var menu = new StackPanel { Width = 320, HorizontalAlignment = HorizontalAlignment.Left };
        if (active.CanCreateOrder)
            menu.Children.Add(Controls.Button("Оформление заказа", async (_, _) => await OpenOrder(active), true));
        if (active.CanReadHistory)
            menu.Children.Add(Controls.Button("История входа", (_, _) => OpenHistory(active), true));
        if (active.CanReadOrders)
            menu.Children.Add(Controls.Button("Заказы точки проката", async (_, _) => await OpenOrders(active)));
        Workspace.Content = menu;
    }

    private DockPanel Page(out StackPanel tools)
    {
        var page = new DockPanel();
        tools = new StackPanel { Orientation = Orientation.Horizontal };
        tools.Children.Add(Controls.Button("Назад", (_, _) => ShowHome()));
        DockPanel.SetDock(tools, Dock.Top);
        page.Children.Add(tools);
        Workspace.Content = page;
        return page;
    }

    private async void OpenHistory(RentalSession active)
    {
        SetPage("История входа");
        var page = Page(out var tools);
        tools.Children.Add(Controls.Text("Логин"));
        var query = new TextBox { Width = 220, Margin = new Thickness(8, 4, 12, 4) };
        tools.Children.Add(query);
        var sorting = new ComboBox { Width = 160, Margin = new Thickness(0, 4, 12, 4) };
        sorting.Items.Add("Сначала новые");
        sorting.Items.Add("Сначала старые");
        sorting.SelectedIndex = 0;
        tools.Children.Add(sorting);
        var status = Controls.Text("");
        DockPanel.SetDock(status, Dock.Bottom);
        page.Children.Add(status);
        var grid = Controls.Grid(("Время", "Time", "dd.MM.yyyy HH:mm:ss"),
            ("Логин", "Login", null), ("Результат", "Outcome", null));
        page.Children.Add(grid);
        var revision = 0;

        async Task Refresh()
        {
            var request = ++revision;
            var filter = query.Text;
            var descending = sorting.SelectedIndex == 0;
            try
            {
                var results = await Task.Run(() => active.History(filter, descending));
                if (request != revision || Workspace.Content != page)
                    return;
                grid.ItemsSource = results.Select(row => new
                {
                    Time = row.Time.ToLocalTime(), row.Login,
                    Outcome = row.Success ? "Успешно" : "Неуспешно"
                }).ToArray();
                status.Text = results.Count == 0 ? "Попытки входа не найдены." : $"Записей: {results.Count}";
            }
            catch (Exception error)
            {
                if (Workspace.Content == page)
                    Controls.Message(this, error);
            }
        }

        query.TextChanged += async (_, _) => await Refresh();
        sorting.SelectionChanged += async (_, _) => await Refresh();
        await Refresh();
    }

    private async Task OpenOrders(RentalSession active)
    {
        SetPage("Заказы точки проката");
        var page = Page(out _);
        var grid = Controls.Grid(("Номер", "Number", null), ("Клиент", "Client", null),
            ("Создан", "CreatedAt", "dd.MM.yyyy HH:mm"), ("Статус", "Status", null), ("Минуты", "Minutes", null));
        page.Children.Add(grid);
        try
        {
            var orders = await Task.Run(active.Orders);
            grid.ItemsSource = orders.Select(order => order with { CreatedAt = order.CreatedAt.ToLocalTime() });
        }
        catch (Exception error)
        {
            if (Workspace.Content == page)
                Controls.Message(this, error);
        }
    }

    private async Task OpenOrder(RentalSession active)
    {
        var origin = Workspace.Content;
        try
        {
            var catalogs = await Task.Run(() => (active.Clients(), active.Services()));
            if (session != active || Workspace.Content != origin)
                return;
            SetPage("Оформление заказа");
            var page = Page(out _);
            page.Children.Add(new OrderForm(this, active, catalogs.Item1, catalogs.Item2,
                dialog => clientDialog = dialog));
        }
        catch (Exception error)
        {
            if (session == active)
                Controls.Message(this, error);
        }
    }
}
