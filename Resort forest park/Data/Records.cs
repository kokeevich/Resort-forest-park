namespace Resort_forest_park.Data;

public enum Role { Seller = 1, Supervisor = 2, Administrator = 3 }

public sealed record Employee(long Id, Role Role, string FullName, string Login,
    string PasswordHash, string PasswordSalt, string? Photo);

public sealed record LoginAttempt(string Login, DateTimeOffset Time, bool Success);
public sealed record LoginGate(int Failures, DateTimeOffset? BlockedUntil);
public sealed record Client(long Code, string FullName, string Email, string Address,
    string BirthDate, string PassportSeries, string PassportNumber, string? Phone);
public sealed record Service(long Id, string Code, string Name, long HourlyKopecks)
{
    public decimal HourlyPrice => HourlyKopecks / 100m;
}
public sealed record OrderSummary(long Number, string Client, DateTimeOffset CreatedAt,
    string Status, int Minutes);
