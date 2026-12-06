using MySql.Data.MySqlClient;
using ParkFlex.Data;
using ParkFlex.Models;

namespace ParkFlex.Services;

// Kullanıcı bilgilerini doğrular; veritabanı yoksa demo hesabı ile çevrimdışı girişi dener.
public sealed class AuthService
{
    public bool Login(string username, string password, out User? user, out string message)
    {
        user = null;
        message = string.Empty;

        try
        {
            var table = Database.ExecuteQuery(
                "SELECT Id, Username, Password, Role FROM Users WHERE Username = @username LIMIT 1;",
                new MySqlParameter("@username", username.Trim()));

            if (table.Rows.Count == 0)
            {
                message = "Kullanıcı adı veya parola hatalı.";
                return false;
            }

            var row = table.Rows[0];
            if (!string.Equals(Convert.ToString(row["Password"]), password, StringComparison.Ordinal))
            {
                message = "Kullanıcı adı veya parola hatalı.";
                return false;
            }

            user = new User
            {
                Id = Convert.ToInt32(row["Id"]),
                Username = Convert.ToString(row["Username"]) ?? string.Empty,
                Role = Convert.ToString(row["Role"]) ?? "Gise"
            };
            return true;
        }
        catch (MySqlException)
        {
            return TryOfflineLogin(username, password, out user, out message);
        }
        catch (InvalidOperationException)
        {
            return TryOfflineLogin(username, password, out user, out message);
        }
    }

    private static bool TryOfflineLogin(string username, string password, out User? user, out string message)
    {
        // Veritabanı erişilemediğinde yalnızca uygulamanın sabit demo hesaplarını kabul eder.
        user = null;
        message = "Veritabanına bağlanılamadı. Yedek demo girişi kullanılıyor.";
        var normalizedUsername = username.Trim();

        if (password != "123" ||
            (normalizedUsername != "admin" && normalizedUsername != "gise"))
        {
            message += " Demo bilgileri: admin/123 veya gise/123.";
            return false;
        }

        user = new User
        {
            Id = normalizedUsername == "admin" ? 1 : 2,
            Username = normalizedUsername,
            Role = normalizedUsername == "admin" ? "Admin" : "Gise"
        };
        return true;
    }
}
