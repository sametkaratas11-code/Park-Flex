using System.Data;
using MySql.Data.MySqlClient;

namespace ParkFlex.Data;

public static class Database
{
    private const string DefaultConnectionString =
        "Server=localhost;Port=3306;Database=parkflex_db;Uid=root;Pwd=;SslMode=None;ConnectionTimeout=5;";

    // Ayar verilmişse onu, verilmemişse yerel MySQL varsayılanını kullanır.
    private static string ConnectionString
    {
        get
        {
            var configuredConnectionString = Environment.GetEnvironmentVariable("PARKFLEX_CONNECTION_STRING");
            return string.IsNullOrWhiteSpace(configuredConnectionString)
                ? DefaultConnectionString
                : configuredConnectionString;
        }
    }

    public static string GetDatabaseName() => new MySqlConnectionStringBuilder(ConnectionString).Database;

    public static MySqlConnection GetConnection() => new(ConnectionString);

    // Veritabanı henüz oluşturulmamış olabilir; bu bağlantı belirli bir DB seçmez.
    public static MySqlConnection GetServerConnection()
    {
        var builder = new MySqlConnectionStringBuilder(ConnectionString)
        {
            Database = string.Empty
        };
        return new MySqlConnection(builder.ConnectionString);
    }

    // SELECT sonuçlarını DataTable olarak döndürür.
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

    // INSERT, UPDATE veya DELETE gibi sonuç satırı döndürmeyen sorguları çalıştırır.
    public static int ExecuteNonQuery(string query, params MySqlParameter[] parameters)
    {
        using var connection = GetConnection();
        connection.Open();
        using var command = new MySqlCommand(query, connection);
        command.Parameters.AddRange(parameters);
        return command.ExecuteNonQuery();
    }

    // COUNT veya LAST_INSERT_ID gibi tek bir değer döndüren sorguları çalıştırır.
    public static object? ExecuteScalar(string query, params MySqlParameter[] parameters)
    {
        using var connection = GetConnection();
        connection.Open();
        using var command = new MySqlCommand(query, connection);
        command.Parameters.AddRange(parameters);
        return command.ExecuteScalar();
    }
}
