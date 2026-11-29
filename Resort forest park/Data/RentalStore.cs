using System.Globalization;
using System.IO;
using Microsoft.Data.Sqlite;

namespace Resort_forest_park.Data;

public sealed class RentalStore(string path)
{
    public static string DatabasePath()
    {
        var configured = Environment.GetEnvironmentVariable("RESORT_DB");
        if (!string.IsNullOrWhiteSpace(configured))
            return Path.GetFullPath(configured);

        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "database", "resort.sqlite");
            if (File.Exists(candidate))
                return candidate;
        }

        return Path.Combine(AppContext.BaseDirectory, "resort.sqlite");
    }

    internal SqliteConnection Open()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadWrite,
            ForeignKeys = true,
            DefaultTimeout = 5
        }.ToString());
        try
        {
            connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    internal static SqliteCommand Command(SqliteConnection connection, SqliteTransaction? transaction,
        string sql, params (string Name, object? Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return command;
    }

    internal static string Stamp(DateTimeOffset time) =>
        time.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture);

    internal static DateTimeOffset ParseTime(string time) =>
        DateTimeOffset.Parse(time, CultureInfo.InvariantCulture);

    public LoginGate GetGate(string workstation)
    {
        using var connection = Open();
        return ReadGate(connection, null, workstation);
    }

    internal static LoginGate ReadGate(SqliteConnection connection, SqliteTransaction? transaction, string workstation)
    {
        using var command = Command(connection, transaction,
            "SELECT failures, blocked_until FROM login_gate WHERE workstation = $key", ("$key", workstation));
        using var reader = command.ExecuteReader();
        return reader.Read()
            ? new LoginGate(reader.GetInt32(0), reader.IsDBNull(1) ? null : ParseTime(reader.GetString(1)))
            : new LoginGate(0, null);
    }

    public static void SaveGate(SqliteConnection connection, SqliteTransaction transaction, string workstation, LoginGate gate)
    {
        using var command = Command(connection, transaction, """
            INSERT INTO login_gate VALUES ($key, $failures, $until)
            ON CONFLICT(workstation) DO UPDATE SET failures = excluded.failures, blocked_until = excluded.blocked_until
            """, ("$key", workstation), ("$failures", gate.Failures),
            ("$until", gate.BlockedUntil is { } until ? Stamp(until) : null));
        command.ExecuteNonQuery();
    }

    public IReadOnlyList<LoginAttempt> History(string login, bool newestFirst)
    {
        using var connection = Open();
        var direction = newestFirst ? "DESC" : "ASC";
        using var command = Command(connection, null, $"""
            SELECT entered_login, attempted_at, succeeded FROM login_attempts
            WHERE instr(entered_login, $login) > 0 OR $login = ''
            ORDER BY julianday(attempted_at) {direction}, id {direction}
            """, ("$login", login.Trim().ToLowerInvariant()));
        using var reader = command.ExecuteReader();
        var attempts = new List<LoginAttempt>();
        while (reader.Read())
            attempts.Add(new LoginAttempt(reader.GetString(0), ParseTime(reader.GetString(1)), reader.GetBoolean(2)));
        return attempts;
    }

    public IReadOnlyList<Client> Clients()
    {
        using var connection = Open();
        using var command = Command(connection, null, """
            SELECT code, full_name, email, address, birth_date, passport_series, passport_number, phone
            FROM clients ORDER BY full_name, code
            """);
        using var reader = command.ExecuteReader();
        var clients = new List<Client>();
        while (reader.Read())
            clients.Add(new Client(reader.GetInt64(0), reader.GetString(1), reader.GetString(2),
                reader.GetString(3), reader.GetString(4), reader.GetString(5), reader.GetString(6),
                reader.IsDBNull(7) ? null : reader.GetString(7)));
        return clients;
    }

    public void AddClient(Client client)
    {
        using var connection = Open();
        using var command = Command(connection, null, """
            INSERT INTO clients VALUES ($code, $name, $email, $address, $birth, $series, $number, $phone)
            ON CONFLICT(code) DO NOTHING
            """, ("$code", client.Code), ("$name", client.FullName), ("$email", client.Email),
            ("$address", client.Address), ("$birth", client.BirthDate), ("$series", client.PassportSeries),
            ("$number", client.PassportNumber), ("$phone", client.Phone));
        if (command.ExecuteNonQuery() == 0)
            throw new InvalidOperationException("Клиент с таким кодом уже существует.");
    }

    public IReadOnlyList<Service> Services()
    {
        using var connection = Open();
        using var command = Command(connection, null, """
            SELECT id, code, name, hourly_kopecks FROM services WHERE name IS NOT NULL ORDER BY name, code
            """);
        using var reader = command.ExecuteReader();
        var services = new List<Service>();
        while (reader.Read())
            services.Add(new Service(reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetInt64(3)));
        return services;
    }

    public long AddOrder(long employeeId, long clientCode, IReadOnlyList<Service> services, int minutes)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using var order = Command(connection, transaction, """
            INSERT INTO orders(client_code, employee_id, created_at, duration_minutes, status)
            VALUES ($client, $employee, $now, $minutes, 'Новая') RETURNING id
            """, ("$client", clientCode), ("$employee", employeeId),
            ("$now", Stamp(DateTimeOffset.UtcNow)), ("$minutes", minutes));
        var orderId = (long)(order.ExecuteScalar() ?? throw new InvalidOperationException());
        for (var index = 0; index < services.Count; index++)
        {
            using var item = Command(connection, transaction, """
                INSERT INTO order_items
                SELECT $order, $line, id, hourly_kopecks
                FROM services WHERE id = $service AND hourly_kopecks = $price
                """, ("$order", orderId), ("$line", index + 1),
                ("$service", services[index].Id), ("$price", services[index].HourlyKopecks));
            if (item.ExecuteNonQuery() != 1)
                throw new InvalidOperationException("Тариф услуги изменился. Откройте форму заказа заново.");
        }
        transaction.Commit();
        return orderId;
    }

    public IReadOnlyList<OrderSummary> Orders()
    {
        using var connection = Open();
        using var command = Command(connection, null, """
            SELECT orders.id, clients.full_name, created_at, status, duration_minutes
            FROM orders JOIN clients ON clients.code = orders.client_code
            ORDER BY created_at DESC, orders.id DESC
            """);
        using var reader = command.ExecuteReader();
        var orders = new List<OrderSummary>();
        while (reader.Read())
            orders.Add(new OrderSummary(reader.GetInt64(0), reader.GetString(1),
                ParseTime(reader.GetString(2)), reader.GetString(3), reader.GetInt32(4)));
        return orders;
    }
}
