using System.Security.Cryptography;
using Resort_forest_park.Data;
using static Resort_forest_park.Data.RentalStore;

namespace Resort_forest_park.Logic;

public sealed record LoginResult(Employee? Employee, LoginGate Gate);

public sealed class Authentication(RentalStore store, string workstation)
{
    public const int CaptchaThreshold = 2;
    public static readonly TimeSpan SessionDuration = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan SessionWarning = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan SessionLock = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan FailureLock = TimeSpan.FromSeconds(10);
    private const string CaptchaAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public LoginGate Gate() => store.GetGate(workstation);

    public static string NewCaptcha() => string.Create(3, CaptchaAlphabet, (letters, alphabet) =>
    {
        for (var i = 0; i < letters.Length; i++)
            letters[i] = alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
    });

    public LoginResult SignIn(string enteredLogin, string password, string captcha, string challenge)
    {
        var login = enteredLogin.Trim().ToLowerInvariant();
        using var connection = store.Open();
        using var transaction = connection.BeginTransaction();
        var now = DateTimeOffset.UtcNow;
        var gate = ReadGate(connection, transaction, workstation);
        if (gate.BlockedUntil > now)
            return new LoginResult(null, gate);

        Employee? employee = null;
        using (var lookup = Command(connection, transaction, """
            SELECT id, role_id, full_name, login, password_hash, password_salt, photo
            FROM dbo.employees WHERE login = @login
            """, ("@login", login)))
        using (var reader = lookup.ExecuteReader())
        {
            if (reader.Read())
                employee = new Employee(reader.GetInt64(0), (Role)reader.GetInt32(1), reader.GetString(2),
                    reader.GetString(3), reader.GetString(4), reader.GetString(5),
                    reader.IsDBNull(6) ? null : reader.GetString(6));
        }

        var requiresCaptcha = gate.Failures >= CaptchaThreshold;
        var validCaptcha = challenge.Length == 3 &&
            string.Equals(challenge, captcha.Trim(), StringComparison.OrdinalIgnoreCase);
        var salt = employee is null ? new byte[16] : Convert.FromBase64String(employee.PasswordSalt);
        var expected = employee is null ? new byte[32] : Convert.FromBase64String(employee.PasswordHash);
        var digest = Rfc2898DeriveBytes.Pbkdf2(password, salt, 600_000, HashAlgorithmName.SHA256, 32);
        var success = CryptographicOperations.FixedTimeEquals(expected, digest) &&
            employee is not null && (!requiresCaptcha || validCaptcha);
        using var audit = Command(connection, transaction, """
            INSERT INTO dbo.login_attempts(employee_id, entered_login, attempted_at, succeeded)
            VALUES (@employee, @login, @now, @success)
            """, ("@employee", employee?.Id), ("@login", login), ("@now", now),
            ("@success", success));
        audit.ExecuteNonQuery();
        var nextGate = success
            ? new LoginGate(0, null)
            : new LoginGate(Math.Min(gate.Failures + 1, CaptchaThreshold), requiresCaptcha ? now + FailureLock : null);
        SaveGate(connection, transaction, workstation, nextGate);
        transaction.Commit();
        return new LoginResult(success ? employee : null, nextGate);
    }

    public LoginGate LockAfterSession()
    {
        using var connection = store.Open();
        using var transaction = connection.BeginTransaction();
        var gate = new LoginGate(0, DateTimeOffset.UtcNow + SessionLock);
        SaveGate(connection, transaction, workstation, gate);
        transaction.Commit();
        return gate;
    }
}
