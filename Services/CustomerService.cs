using System.Data;
using MySql.Data.MySqlClient;
using ParkFlex.Data;
using ParkFlex.Models;
using ParkFlex.Validation;

namespace ParkFlex.Services;

// Müşteri ve araç kayıtlarını arayan, oluşturan, güncelleyen ve silen veri servisidir.
public sealed class CustomerService
{
    // İsim veya telefonla müşteri arar ve her müşterinin araç sayısını da döndürür.
    public DataTable SearchCustomers(string searchText = "")
    {
        return Database.ExecuteQuery(
            """
            SELECT c.Id, c.FullName, c.Phone, COUNT(v.Id) AS VehicleCount
            FROM Customers c
            LEFT JOIN Vehicles v ON v.CustomerId = c.Id
            WHERE c.FullName LIKE @search OR c.Phone LIKE @search
            GROUP BY c.Id, c.FullName, c.Phone
            ORDER BY c.FullName;
            """,
            new MySqlParameter("@search", $"%{searchText.Trim()}%"));
    }

    public int SaveCustomer(Customer customer)
    {
        if (string.IsNullOrWhiteSpace(customer.FullName) || string.IsNullOrWhiteSpace(customer.Phone))
        {
            throw new ArgumentException("Müşteri adı ve telefon alanları zorunludur.");
        }

        // Id sıfırsa yeni kayıt, doluysa mevcut kaydın güncellemesi yapılır.
        if (customer.Id == 0)
        {
            Database.ExecuteNonQuery(
                "INSERT INTO Customers (FullName, Phone) VALUES (@name, @phone);",
                new MySqlParameter("@name", customer.FullName.Trim()),
                new MySqlParameter("@phone", customer.Phone.Trim()));
            return Convert.ToInt32(Database.ExecuteScalar("SELECT LAST_INSERT_ID();"));
        }

        Database.ExecuteNonQuery(
            "UPDATE Customers SET FullName = @name, Phone = @phone WHERE Id = @id;",
            new MySqlParameter("@name", customer.FullName.Trim()),
            new MySqlParameter("@phone", customer.Phone.Trim()),
            new MySqlParameter("@id", customer.Id));
        return customer.Id;
    }

    public void DeleteCustomer(int id)
    {
        // Veritabanı ilişkisi, müşteri silinince araç kaydını koruyup müşteri bağlantısını boşaltır.
        Database.ExecuteNonQuery("DELETE FROM Customers WHERE Id = @id;", new MySqlParameter("@id", id));
    }

    // Plaka, araç bilgisi veya bağlı müşterinin iletişim bilgileriyle araç arar.
    public DataTable SearchVehicles(string searchText = "")
    {
        return Database.ExecuteQuery(
            """
            SELECT v.Id, v.Plate, v.BrandModel, v.Color, v.IsSubscriber, v.SubscriptionCode,
                   c.FullName, c.Phone, v.CustomerId
            FROM Vehicles v
            LEFT JOIN Customers c ON c.Id = v.CustomerId
            WHERE v.Plate LIKE @search OR v.BrandModel LIKE @search
               OR v.Color LIKE @search OR c.FullName LIKE @search OR c.Phone LIKE @search
            ORDER BY v.Plate;
            """,
            new MySqlParameter("@search", $"%{searchText.Trim()}%"));
    }

    public int SaveVehicle(Vehicle vehicle)
    {
        if (string.IsNullOrWhiteSpace(vehicle.Plate))
        {
            throw new ArgumentException("Araç plakası zorunludur.");
        }

        // Yeni araç ekler ya da Id üzerinden mevcut araç bilgilerini günceller.
        if (vehicle.Id == 0)
        {
            Database.ExecuteNonQuery(
                """
                INSERT INTO Vehicles (Plate, BrandModel, Color, IsSubscriber, SubscriptionCode, CustomerId)
                VALUES (@plate, @brandModel, @color, @subscriber, @subscriptionCode, @customerId);
                """,
                VehicleParameters(vehicle));
            return Convert.ToInt32(Database.ExecuteScalar("SELECT LAST_INSERT_ID();"));
        }

        var parameters = VehicleParameters(vehicle).ToList();
        parameters.Add(new MySqlParameter("@id", vehicle.Id));
        Database.ExecuteNonQuery(
            """
            UPDATE Vehicles
            SET Plate = @plate, BrandModel = @brandModel, Color = @color,
                IsSubscriber = @subscriber, SubscriptionCode = @subscriptionCode, CustomerId = @customerId
            WHERE Id = @id;
            """,
            parameters.ToArray());
        return vehicle.Id;
    }

    // Abone koduyla etkin üyeliğin müşteri ve araç alanlarını döndürür.
    public DataTable GetSubscriptionByCode(string code)
    {
        var normalizedCode = ParkFlexValidator.NormalizeSubscriptionCode(code);
        if (!ParkFlexValidator.IsSubscriptionCodeValid(normalizedCode))
        {
            throw new ArgumentException("Abone numarası AB-1001 veya PF-XXXXXXXX biçiminde olmalıdır.", nameof(code));
        }

        return Database.ExecuteQuery(
            """
            SELECT c.FullName, c.Phone, v.Plate, v.BrandModel, v.Color,
                   v.IsSubscriber, v.SubscriptionCode
            FROM Vehicles v
            INNER JOIN Customers c ON c.Id = v.CustomerId
            WHERE v.SubscriptionCode = @code AND v.IsSubscriber = 1
            LIMIT 1;
            """,
            new MySqlParameter("@code", normalizedCode));
    }

    // Araç kaydına AB kodu atar; eşzamanlı üretimde UNIQUE ihlali olursa yeni sıra dener.
    public string CreateSubscriptionCode(int vehicleId)
    {
        if (vehicleId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(vehicleId), "Geçerli bir araç kaydı seçilmelidir.");
        }

        using var connection = Database.GetConnection();
        connection.Open();
        for (var attempt = 0; attempt < 10; attempt++)
        {
            using var transaction = connection.BeginTransaction();
            try
            {
                // Kod üretimi ve araç güncellemesi aynı transaction'da olduğundan yarım kayıt kalmaz.
                var code = GenerateNextSubscriptionCode(connection, transaction);
                using var update = new MySqlCommand(
                    "UPDATE Vehicles SET IsSubscriber = 1, SubscriptionCode = @code WHERE Id = @id;",
                    connection, transaction);
                update.Parameters.AddWithValue("@code", code);
                update.Parameters.AddWithValue("@id", vehicleId);
                var updated = update.ExecuteNonQuery();
                if (updated != 1)
                {
                    throw new InvalidOperationException("Abone numarası atanacak araç kaydı bulunamadı.");
                }

                transaction.Commit();
                return code;
            }
            catch (MySqlException exception) when (exception.Number == 1062)
            {
                transaction.Rollback();
                if (attempt == 9)
                {
                    throw new InvalidOperationException(
                        "Benzersiz abone numarası oluşturulamadı. Lütfen tekrar deneyin.",
                        exception);
                }
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        }

        throw new InvalidOperationException("Benzersiz abone numarası oluşturulamadı. Lütfen tekrar deneyin.");
    }

    // Abone araçlarını listeler; arama müşteri, iletişim, plaka ve kod alanlarında yapılır.
    public DataTable SearchSubscribers(string searchText = "")
    {
        var normalizedSearch = searchText.Trim();
        return Database.ExecuteQuery(
            """
            SELECT c.FullName, c.Phone, v.Plate,
                   COALESCE(NULLIF(UPPER(TRIM(v.SubscriptionCode)), ''), '-') AS SubscriptionCode,
                   CASE WHEN v.IsSubscriber = 1 THEN 'Aktif' ELSE 'Pasif' END AS Status
            FROM Vehicles v
            LEFT JOIN Customers c ON c.Id = v.CustomerId
            WHERE v.IsSubscriber = 1
              AND (@search = ''
                   OR c.FullName LIKE @search
                   OR c.Phone LIKE @search
                   OR v.Plate LIKE @search
                   OR v.SubscriptionCode LIKE @search)
            ORDER BY c.FullName, v.Plate;
            """,
            new MySqlParameter("@search", normalizedSearch.Length == 0 ? string.Empty : $"%{normalizedSearch}%"));
    }

    public void DeleteVehicle(int id)
    {
        Database.ExecuteNonQuery("DELETE FROM Vehicles WHERE Id = @id;", new MySqlParameter("@id", id));
    }

    // SQL parametrelerini tek noktada hazırlayarak plaka biçimini de standartlaştırır.
    private static MySqlParameter[] VehicleParameters(Vehicle vehicle) =>
    [
        new("@plate", vehicle.Plate.Trim().ToUpperInvariant()),
        new("@brandModel", vehicle.BrandModel.Trim()),
        new("@color", vehicle.Color.Trim()),
        new("@subscriber", vehicle.IsSubscriber),
        new("@subscriptionCode", vehicle.IsSubscriber && !string.IsNullOrWhiteSpace(vehicle.SubscriptionCode)
            ? ParkFlexValidator.NormalizeSubscriptionCode(vehicle.SubscriptionCode)
            : DBNull.Value),
        new("@customerId", vehicle.CustomerId.HasValue ? vehicle.CustomerId.Value : DBNull.Value)
    ];

    internal static string GenerateNextSubscriptionCode(
        MySqlConnection connection,
        MySqlTransaction transaction)
    {
        // Kilitlemeli okuma sıradaki AB numarasını seçer; UNIQUE çakışmasında çağıran yeni deneme yapar.
        using var command = new MySqlCommand(
            """
            SELECT CAST(SUBSTRING(SubscriptionCode, 4) AS UNSIGNED)
            FROM Vehicles
            WHERE SubscriptionCode REGEXP '^AB-[0-9]+$'
            ORDER BY CAST(SUBSTRING(SubscriptionCode, 4) AS UNSIGNED) DESC
            LIMIT 1
            FOR UPDATE;
            """,
            connection, transaction);
        var largestNumber = Convert.ToInt64(command.ExecuteScalar() ?? 1000L);
        return $"AB-{checked(largestNumber + 1)}";
    }
}
