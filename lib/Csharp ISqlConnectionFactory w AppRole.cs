using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using SmartFormat;
using System.Data;

public interface ISqlConnectionFactory
{
    SqlConnection OpenConnection();
    Task<SqlConnection> OpenConnectionAsync();
}

public sealed class AppRoleConnectionFactory : ISqlConnectionFactory
{
    private readonly AppSettings _settings;

	// Microsoft’s documented guidance is that app roles and connection pooling don’t mix.
    private string GetConnectionString() => Smart.Format(
        "Server={SQLServerName};Database={SQLDatabaseName};"
        + "Integrated Security=True;TrustServerCertificate=True; Pooling=False;",
        _settings);

    public AppRoleConnectionFactory(IOptions<AppSettings> _options)
    {
        _settings = _options.Value;
    }

    public SqlConnection OpenConnection()
    {
        var connection = new SqlConnection(GetConnectionString());
        connection.Open();
        ApplyAppRole(connection);
        return connection;
    }

    public async Task<SqlConnection> OpenConnectionAsync()
    {
        var connection = new SqlConnection(GetConnectionString());
        await connection.OpenAsync();
        await ApplyAppRoleAsync(connection);
        return connection;
    }

    private void ApplyAppRole(SqlConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "sp_setapprole";
        command.CommandType = CommandType.StoredProcedure;
        command.Parameters.AddWithValue("@rolename", _settings.SQLAppRoleName);
        command.Parameters.AddWithValue("@password", _settings.SQLAppRolePassword);
        command.ExecuteNonQuery();
    }

    private async Task ApplyAppRoleAsync(SqlConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "sp_setapprole";
        command.CommandType = CommandType.StoredProcedure;
        command.Parameters.AddWithValue("@rolename", _settings.SQLAppRoleName);
        command.Parameters.AddWithValue("@password", _settings.SQLAppRolePassword);

        // Exception occurs the second time this runs
        // Microsoft.Data.SqlClient.SqlException
        // HResult = 0x80131904
        // Message = A severe error occurred on the current command.
        await command.ExecuteNonQueryAsync();
    }
}