using System.Globalization;
using System.Net.Mail;
using System.Text.RegularExpressions;
using Resort_forest_park.Data;

namespace Resort_forest_park.Logic;

public sealed class RentalSession(RentalStore store, Employee employee)
{
    private readonly DateTimeOffset started = DateTimeOffset.UtcNow;

    public Employee Employee => employee;
    public TimeSpan Remaining => Authentication.SessionDuration - (DateTimeOffset.UtcNow - started);
    public bool CanCreateOrder => Employee.Role is Role.Seller or Role.Supervisor;
    public bool CanReadHistory => Employee.Role == Role.Administrator;
    public bool CanReadOrders => Employee.Role is Role.Supervisor or Role.Administrator;

    private void Require(bool allowed)
    {
        if (Remaining <= TimeSpan.Zero)
            throw new InvalidOperationException("Сеанс завершён.");
        if (!allowed)
            throw new InvalidOperationException("Недостаточно прав для этой операции.");
    }

    public IReadOnlyList<LoginAttempt> History(string login, bool newestFirst)
    {
        Require(CanReadHistory);
        return store.History(login, newestFirst);
    }

    public IReadOnlyList<OrderSummary> Orders()
    {
        Require(CanReadOrders);
        return store.Orders();
    }

    public IReadOnlyList<Client> Clients()
    {
        Require(CanCreateOrder);
        return store.Clients();
    }

    public IReadOnlyList<Service> Services()
    {
        Require(CanCreateOrder);
        return store.Services();
    }

    public Client AddClient(string code, string name, string email, string address, DateTime? birthDate,
        string series, string number, string phone)
    {
        Require(CanCreateOrder);
        if (!long.TryParse(code, NumberStyles.None, CultureInfo.InvariantCulture, out var parsedCode) || parsedCode <= 0)
            throw new InvalidOperationException("Введите положительный числовой код клиента.");
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(address))
            throw new InvalidOperationException("Введите ФИО и адрес клиента.");
        if (!MailAddress.TryCreate(email, out var mail) || mail.Address != email)
            throw new InvalidOperationException("Введите корректный адрес электронной почты.");
        if (birthDate is null || birthDate.Value.Date > DateTime.Today)
            throw new InvalidOperationException("Укажите корректную дату рождения.");
        if (!Regex.IsMatch(series, @"\A[0-9]{4}\z") || !Regex.IsMatch(number, @"\A[0-9]{6}\z"))
            throw new InvalidOperationException("Серия паспорта должна состоять из 4 цифр, номер — из 6.");
        if (!Regex.IsMatch(phone, @"\A\+?[0-9 ()-]+\z") || phone.Count(char.IsAsciiDigit) is < 10 or > 15)
            throw new InvalidOperationException("Номер телефона должен содержать от 10 до 15 цифр.");
        var client = new Client(parsedCode, name, email, address,
            birthDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), series, number, phone);
        store.AddClient(client);
        return client;
    }

    public long AddOrder(Client? client, IReadOnlyList<Service> positions, int? minutes)
    {
        Require(CanCreateOrder);
        if (client is null || positions.Count == 0)
            throw new InvalidOperationException("Выберите клиента и добавьте хотя бы одну услугу.");
        if (minutes is null or <= 0)
            throw new InvalidOperationException("Введите положительное целое число минут.");
        return store.AddOrder(Employee.Id, client.Code, positions, minutes.Value);
    }

    public static decimal Total(IReadOnlyList<Service> services, int minutes) =>
        Math.Round(services.Sum(service => service.HourlyPrice) * minutes / 60m, 2, MidpointRounding.AwayFromZero);
}
