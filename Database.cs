using System.Data;
using Microsoft.Data.SqlClient;

namespace Marketplace;

public sealed class Database(IConfiguration settings)
{
    public bool IsConfigured => !string.IsNullOrWhiteSpace(settings.GetConnectionString("Marketplace"));

    private async Task<SqlConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new SqlConnection(settings.GetConnectionString("Marketplace"));
        try
        {
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    public async Task<List<Row>> QueryAsync(string query, CancellationToken ct, params SqlParameter[] parameters)
    {
        await using var connection = await OpenAsync(ct);
        await using var command = new SqlCommand(query, connection);
        command.Parameters.AddRange(parameters);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var rows = new List<Row>();
        while (await reader.ReadAsync(ct))
        {
            var row = new Row();
            for (int i = 0; i < reader.FieldCount; i++)
                row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
            rows.Add(row);
        }
        return rows;
    }

    public async Task<int> ExecuteAsync(string procedure, CancellationToken ct, params SqlParameter[] parameters)
    {
        await using var connection = await OpenAsync(ct);
        await using var command = new SqlCommand(procedure, connection) { CommandType = CommandType.StoredProcedure };
        command.Parameters.AddRange(parameters);
        var result = command.Parameters.Add("@return_value", SqlDbType.Int);
        result.Direction = ParameterDirection.ReturnValue;
        await command.ExecuteNonQueryAsync(ct);
        return (int)result.Value;
    }

    public static SqlParameter Text(string name, string? value, int size, bool fixedLength = false) =>
        new(name, fixedLength ? SqlDbType.Char : SqlDbType.VarChar, size) { Value = string.IsNullOrEmpty(value) ? DBNull.Value : value };
    public static SqlParameter Int(string name, int value) => new(name, SqlDbType.Int) { Value = value };
    public static SqlParameter Date(string name, DateOnly? value) => new(name, SqlDbType.Date) { Value = (object?)value ?? DBNull.Value };
    public static SqlParameter Flag(string name, bool value) => new(name, SqlDbType.Bit) { Value = value };
}

public sealed class Row : Dictionary<string, object?>
{
    public string Text(string key) => Convert.ToString(this.GetValueOrDefault(key), System.Globalization.CultureInfo.InvariantCulture) ?? "";
    public int Number(string key) => Convert.ToInt32(this.GetValueOrDefault(key));
    public bool Flag(string key) => Convert.ToBoolean(this.GetValueOrDefault(key));
}
