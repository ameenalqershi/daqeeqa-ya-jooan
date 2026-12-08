using Microsoft.Extensions.Configuration;
using Npgsql;
namespace Daqeeqa.Infrastructure.Persistence;
public static class DatabaseConfiguration
{
    public static string BuildConnectionString(IConfiguration config, bool development)
    {
        string Required(string key) => config[$"Database:{key}"] is { } value && !string.IsNullOrWhiteSpace(value)
            ? value : throw new InvalidOperationException($"Required setting Database:{key} is missing.");
        var ssl = config["Database:SslMode"] ?? (development ? "Disable" : "VerifyFull");
        if (!Enum.TryParse<SslMode>(ssl, true, out var mode) || !Enum.IsDefined(mode) || (!development && mode != SslMode.VerifyFull))
            throw new InvalidOperationException("Database TLS must be VerifyFull outside Development.");
        if (!int.TryParse(config["Database:Port"] ?? "5432", out var port) || port is < 1 or > 65535)
            throw new InvalidOperationException("Invalid database port.");
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = Required("Host"), Port = port, Database = Required("Name"), Username = Required("User"),
            Password = Required("Password"), SslMode = mode, Timeout = 5, CommandTimeout = 10,
            IncludeErrorDetail = false, PersistSecurityInfo = false
        };
        if (!string.IsNullOrWhiteSpace(config["Database:RootCertificate"]))
            builder.RootCertificate = config["Database:RootCertificate"];
        return builder.ConnectionString;
    }
}
