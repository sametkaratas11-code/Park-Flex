using System.Data;
using MySql.Data.MySqlClient;

namespace ParkFlex.Data;

public static class Database
{
    private const string DefaultConnectionString =
        "Server=localhost;Port=3306;Database=parkflex_db;Uid=root;Pwd=;SslMode=None;ConnectionTimeout=5;";

    private static string ConnectionString =>
        Environment.GetEnvironmentVariable("PARKFLEX_CONNECTION_STRING") ?? DefaultConnectionString;

    public static MySqlConnection GetConnection() => new(ConnectionString);

    public static MySqlConnection GetServerConnection()
    {
        var builder = new MySqlConnectionStringBuilder(ConnectionString)
        {
            Database = string.Empty
        };
        return new MySqlConnection(builder.ConnectionString);
    }

    public static DataTable ExecuteQuery(string query, params MySqlParameter[] parameters)
    {
        using var connection = GetConnection();
        using var command = new MySqlCommand(query, connection);
        command.Parameters.AddRange(parameters);
        using var adapter = new MySqlDataAdapter(command);
        var table = new DataTable();
        adapter.Fill(table);
        return table;
    }

    public static int ExecuteNonQuery(string query, params MySqlParameter[] parameters)
    {
        using var connection = GetConnection();
        connection.Open();
        using var command = new MySqlCommand(query, connection);
        command.Parameters.AddRange(parameters);
        return command.ExecuteNonQuery();
    }

    public static object? ExecuteScalar(string query, params MySqlParameter[] parameters)
    {
        using var connection = GetConnection();
        connection.Open();
        using var command = new MySqlCommand(query, connection);
        command.Parameters.AddRange(parameters);
        return command.ExecuteScalar();
    }
}
