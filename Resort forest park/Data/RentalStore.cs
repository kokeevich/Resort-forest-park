using System.Globalization;
using System.IO;
using Microsoft.Data.SqlClient;

namespace Resort_forest_park.Data;

public sealed class RentalStore
{
    internal SqlConnection Open()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "connection.txt");
        var connectionString = File.ReadAllText(path).Trim();
        var connection = new SqlConnection(connectionString);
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

    internal static SqlCommand Command(SqlConnection connection, SqlTransaction? transaction,
        string sql, params (string Name, object? Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return command;
    }

    public LoginGate GetGate(string workstation)
    {
        using var connection = Open();
        return ReadGate(connection, null, workstation);
    }

    internal static LoginGate ReadGate(SqlConnection connection, SqlTransaction? transaction, string workstation)
    {
        var sql = transaction is null
            ? "SELECT failures, blocked_until FROM dbo.login_gate WHERE workstation = @key"
            : "SELECT failures, blocked_until FROM dbo.login_gate WITH (UPDLOCK, HOLDLOCK) WHERE workstation = @key";
        using var command = Command(connection, transaction, sql, ("@key", workstation));
        using var reader = command.ExecuteReader();
        return reader.Read()
            ? new LoginGate(reader.GetInt32(0), reader.IsDBNull(1) ? null : reader.GetDateTimeOffset(1))
            : new LoginGate(0, null);
    }

    public static void SaveGate(SqlConnection connection, SqlTransaction transaction, string workstation, LoginGate gate)
    {
        using var command = Command(connection, transaction, """
            UPDATE dbo.login_gate WITH (UPDLOCK, HOLDLOCK)
            SET failures = @failures, blocked_until = @until
            WHERE workstation = @key;
            IF @@ROWCOUNT = 0
                INSERT INTO dbo.login_gate (workstation, failures, blocked_until)
                VALUES (@key, @failures, @until);
            """, ("@key", workstation), ("@failures", gate.Failures),
            ("@until", gate.BlockedUntil));
        command.ExecuteNonQuery();
    }

    public IReadOnlyList<LoginAttempt> History(string login, bool newestFirst)
    {
        using var connection = Open();
        var direction = newestFirst ? "DESC" : "ASC";
        using var command = Command(connection, null, $"""
            SELECT entered_login, attempted_at, succeeded FROM dbo.login_attempts
            WHERE CHARINDEX(@login, entered_login) > 0 OR @login = N''
            ORDER BY attempted_at {direction}, id {direction}
            """, ("@login", login.Trim().ToLowerInvariant()));
        using var reader = command.ExecuteReader();
        var attempts = new List<LoginAttempt>();
        while (reader.Read())
            attempts.Add(new LoginAttempt(reader.GetString(0), reader.GetDateTimeOffset(1), reader.GetBoolean(2)));
        return attempts;
    }

    public IReadOnlyList<Client> Clients()
    {
        using var connection = Open();
        using var command = Command(connection, null, """
            SELECT code, full_name, email, address, birth_date, passport_series, passport_number, phone
            FROM dbo.clients ORDER BY full_name, code
            """);
        using var reader = command.ExecuteReader();
        var clients = new List<Client>();
        while (reader.Read())
            clients.Add(new Client(reader.GetInt64(0), reader.GetString(1), reader.GetString(2),
                reader.GetString(3), reader.GetDateTime(4).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), reader.GetString(5), reader.GetString(6),
                reader.IsDBNull(7) ? null : reader.GetString(7)));
        return clients;
    }

    public void AddClient(Client client)
    {
        using var connection = Open();
        using var command = Command(connection, null, """
            INSERT INTO dbo.clients (code, full_name, email, address, birth_date, passport_series, passport_number, phone)
            SELECT @code, @name, @email, @address, @birth, @series, @number, @phone
            WHERE NOT EXISTS (SELECT 1 FROM dbo.clients WITH (UPDLOCK, HOLDLOCK) WHERE code = @code)
            """, ("@code", client.Code), ("@name", client.FullName), ("@email", client.Email),
            ("@address", client.Address), ("@birth", client.BirthDate), ("@series", client.PassportSeries),
            ("@number", client.PassportNumber), ("@phone", client.Phone));
        if (command.ExecuteNonQuery() == 0)
            throw new InvalidOperationException("Клиент с таким кодом уже существует.");
    }

    public IReadOnlyList<Service> Services()
    {
        using var connection = Open();
        using var command = Command(connection, null, """
            SELECT id, code, name, hourly_kopecks FROM dbo.services WHERE name IS NOT NULL ORDER BY name, code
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
            INSERT INTO dbo.orders (client_code, employee_id, created_at, duration_minutes, status)
            OUTPUT INSERTED.id
            VALUES (@client, @employee, @now, @minutes, N'Новая')
            """, ("@client", clientCode), ("@employee", employeeId),
            ("@now", DateTimeOffset.UtcNow), ("@minutes", minutes));
        var orderId = (long)(order.ExecuteScalar() ?? throw new InvalidOperationException());
        for (var index = 0; index < services.Count; index++)
        {
            using var item = Command(connection, transaction, """
                INSERT INTO dbo.order_items (order_id, line_number, service_id, charged_hourly_kopecks)
                SELECT @order, @line, id, hourly_kopecks
                FROM dbo.services WHERE id = @service AND hourly_kopecks = @price
                """, ("@order", orderId), ("@line", index + 1),
                ("@service", services[index].Id), ("@price", services[index].HourlyKopecks));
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
            FROM dbo.orders JOIN dbo.clients ON clients.code = orders.client_code
            ORDER BY created_at DESC, orders.id DESC
            """);
        using var reader = command.ExecuteReader();
        var orders = new List<OrderSummary>();
        while (reader.Read())
            orders.Add(new OrderSummary(reader.GetInt64(0), reader.GetString(1),
                reader.GetDateTimeOffset(2), reader.GetString(3), reader.GetInt32(4)));
        return orders;
    }
}
