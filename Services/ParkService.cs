using System.Data;
using MySql.Data.MySqlClient;
using ParkFlex.Data;
using ParkFlex.Models;
using ParkFlex.Validation;

namespace ParkFlex.Services;

// Park yeri, aktif giriş ve çıkış işlemlerini veritabanı transaction'larıyla yönetir.
public sealed class ParkService
{
    public const decimal HourlyRate = 50m;
    public const decimal WashFee = 200m;
    public const decimal ValetFee = 100m;

    public DataTable GetSlots()
    {
        return Database.ExecuteQuery("SELECT Id, SlotCode, IsOccupied FROM ParkSlots ORDER BY SlotCode;");
    }

    // Müşteri, araç, park yeri ve aktif kaydı birlikte yazar; abone kodu gerekiyorsa aynı işlemde üretir.
    public (string SlotCode, string? SubscriptionCode) EnterVehicle(
        string plate,
        string fullName,
        string phone,
        string brandModel,
        string color,
        bool isSubscriber,
        bool hasWash,
        bool hasValet,
        string? preferredSlotCode = null,
        string? subscriptionCode = null)
    {
        plate = plate.Trim().ToUpperInvariant();
        fullName = fullName.Trim();
        phone = ParkFlexValidator.NormalizePhoneNumber(phone);
        subscriptionCode = string.IsNullOrWhiteSpace(subscriptionCode)
            ? null
            : ParkFlexValidator.NormalizeSubscriptionCode(subscriptionCode);

        if (string.IsNullOrWhiteSpace(plate) ||
            string.IsNullOrWhiteSpace(fullName) ||
            string.IsNullOrWhiteSpace(phone))
        {
            throw new ArgumentException("Plaka, müşteri adı ve telefon alanları zorunludur.");
        }
        if (isSubscriber && subscriptionCode is not null &&
            !ParkFlexValidator.IsSubscriptionCodeValid(subscriptionCode))
        {
            throw new ArgumentException("Abone numarası AB-1001 veya PF-XXXXXXXX biçiminde olmalıdır.");
        }

        using var connection = Database.GetConnection();
        connection.Open();
        // Müşteri, araç, park yeri ve giriş kaydı tek işlemde tamamlanır; hata olursa hepsi geri alınır.
        using var transaction = connection.BeginTransaction();

        try
        {
            using (var checkActive = new MySqlCommand(
                       "SELECT COUNT(*) FROM ParkRecords WHERE Plate = @plate AND IsActive = 1;",
                       connection, transaction))
            {
                checkActive.Parameters.AddWithValue("@plate", plate);
                if (Convert.ToInt32(checkActive.ExecuteScalar()) > 0)
                {
                    throw new InvalidOperationException("Bu plaka için halen açık bir park kaydı bulunuyor.");
                }
            }

            var customerId = EnsureCustomer(connection, transaction, fullName, phone);
            var savedSubscriptionCode = SaveVehicle(
                connection, transaction, plate, brandModel, color, isSubscriber, subscriptionCode, customerId);
            var slotCode = FindAndOccupySlot(connection, transaction, preferredSlotCode);

            using (var insertRecord = new MySqlCommand(
                       """
                       INSERT INTO ParkRecords
                           (Plate, Phone, SlotCode, EntryTime, IsSubscriber, HasWash, HasValet, IsActive)
                       VALUES (@plate, @phone, @slotCode, @entryTime, @subscriber, @wash, @valet, 1);
                       """,
                       connection, transaction))
            {
                insertRecord.Parameters.AddWithValue("@plate", plate);
                insertRecord.Parameters.AddWithValue("@phone", phone);
                insertRecord.Parameters.AddWithValue("@slotCode", slotCode);
                insertRecord.Parameters.AddWithValue("@entryTime", DateTime.Now);
                insertRecord.Parameters.AddWithValue("@subscriber", isSubscriber);
                insertRecord.Parameters.AddWithValue("@wash", hasWash);
                insertRecord.Parameters.AddWithValue("@valet", hasValet);
                insertRecord.ExecuteNonQuery();
            }

            transaction.Commit();
            return (slotCode, savedSubscriptionCode);
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    // Plaka üzerinden aktif park kaydını, müşteri ve abone numarası bilgileriyle getirir.
    public ParkRecord? FindActiveRecord(string plate)
    {
        var table = Database.ExecuteQuery(
            """
            SELECT pr.Id, pr.Plate, pr.Phone, pr.SlotCode, pr.EntryTime, pr.ExitTime,
                   pr.IsSubscriber, pr.HasWash, pr.HasValet, pr.TotalFee, pr.IsActive,
                   c.FullName AS CustomerName, v.BrandModel, v.Color, v.SubscriptionCode
            FROM ParkRecords pr
            LEFT JOIN Vehicles v ON v.Plate = pr.Plate
            LEFT JOIN Customers c ON c.Id = v.CustomerId
            WHERE pr.Plate = @plate AND pr.IsActive = 1
            ORDER BY pr.EntryTime DESC
            LIMIT 1;
            """,
            new MySqlParameter("@plate", plate.Trim().ToUpperInvariant()));

        if (table.Rows.Count == 0)
        {
            return null;
        }

        return MapParkRecord(table.Rows[0]);
    }

    // Abone numarasının bağlı olduğu aracın yalnızca içerideki aktif park kaydını bulur.
    public ParkRecord? FindActiveRecordBySubscriptionCode(string code)
    {
        var normalizedCode = ParkFlexValidator.NormalizeSubscriptionCode(code);
        if (!ParkFlexValidator.IsSubscriptionCodeValid(normalizedCode))
        {
            throw new ArgumentException("Geçerli bir abone numarası girin (AB-1001 veya PF-XXXXXXXX).", nameof(code));
        }

        var table = Database.ExecuteQuery(
            """
            SELECT pr.Id, pr.Plate, pr.Phone, pr.SlotCode, pr.EntryTime, pr.ExitTime,
                   pr.IsSubscriber, pr.HasWash, pr.HasValet, pr.TotalFee, pr.IsActive,
                   c.FullName AS CustomerName, v.BrandModel, v.Color, v.SubscriptionCode
            FROM Vehicles v
            INNER JOIN ParkRecords pr ON pr.Plate = v.Plate
            LEFT JOIN Customers c ON c.Id = v.CustomerId
            WHERE v.SubscriptionCode = @code
              AND v.IsSubscriber = 1
              AND pr.IsActive = 1
            ORDER BY pr.EntryTime DESC
            LIMIT 1;
            """,
            new MySqlParameter("@code", normalizedCode));

        return table.Rows.Count == 0 ? null : MapParkRecord(table.Rows[0]);
    }

    public ParkRecord? FindActiveRecordBySlot(string slotCode)
    {
        var table = Database.ExecuteQuery(
            """
            SELECT pr.Id, pr.Plate, pr.Phone, pr.SlotCode, pr.EntryTime, pr.ExitTime,
                   pr.IsSubscriber, pr.HasWash, pr.HasValet, pr.TotalFee, pr.IsActive,
                   c.FullName AS CustomerName, v.BrandModel, v.Color, v.SubscriptionCode
            FROM ParkRecords pr
            LEFT JOIN Vehicles v ON v.Plate = pr.Plate
            LEFT JOIN Customers c ON c.Id = v.CustomerId
            WHERE pr.SlotCode = @slotCode AND pr.IsActive = 1
            ORDER BY pr.EntryTime DESC
            LIMIT 1;
            """,
            new MySqlParameter("@slotCode", slotCode));

        return table.Rows.Count == 0 ? null : MapParkRecord(table.Rows[0]);
    }

    public decimal CalculateFee(ParkRecord record, DateTime? exitTime = null)
    {
        var duration = (exitTime ?? DateTime.Now) - record.EntryTime;
        var billedHours = Math.Max(1, (int)Math.Ceiling(Math.Max(0, duration.TotalMinutes) / 60d));
        return billedHours * HourlyRate +
               (record.HasWash ? WashFee : 0m) +
               (record.HasValet ? ValetFee : 0m);
    }

    public decimal CompleteExit(string plate)
    {
        using var connection = Database.GetConnection();
        connection.Open();
        // Tahsilat kaydı ve park yerinin boşaltılması aynı işlemde güncellenir.
        using var transaction = connection.BeginTransaction();

        try
        {
            ParkRecord record;
            using (var select = new MySqlCommand(
                       """
                       SELECT Id, Plate, Phone, SlotCode, EntryTime, IsSubscriber, HasWash, HasValet
                       FROM ParkRecords
                       WHERE Plate = @plate AND IsActive = 1
                       ORDER BY EntryTime DESC
                       LIMIT 1 FOR UPDATE;
                       """,
                       connection, transaction))
            {
                select.Parameters.AddWithValue("@plate", plate.Trim().ToUpperInvariant());
                using var reader = select.ExecuteReader();
                if (!reader.Read())
                {
                    throw new InvalidOperationException("Bu plaka için aktif park kaydı bulunamadı.");
                }

                record = new ParkRecord
                {
                    Id = reader.GetInt32("Id"),
                    Plate = reader.GetString("Plate"),
                    SlotCode = reader.GetString("SlotCode"),
                    EntryTime = reader.GetDateTime("EntryTime"),
                    IsSubscriber = reader.GetBoolean("IsSubscriber"),
                    HasWash = reader.GetBoolean("HasWash"),
                    HasValet = reader.GetBoolean("HasValet")
                };
            }

            var exitTime = DateTime.Now;
            var totalFee = CalculateFee(record, exitTime);
            using (var updateRecord = new MySqlCommand(
                       """
                       UPDATE ParkRecords
                       SET ExitTime = @exitTime, TotalFee = @totalFee, IsActive = 0
                       WHERE Id = @id AND IsActive = 1;
                       """,
                       connection, transaction))
            {
                updateRecord.Parameters.AddWithValue("@exitTime", exitTime);
                updateRecord.Parameters.AddWithValue("@totalFee", totalFee);
                updateRecord.Parameters.AddWithValue("@id", record.Id);
                if (updateRecord.ExecuteNonQuery() != 1)
                {
                    throw new InvalidOperationException("Park kaydı güncellenemedi; tahsilat tamamlanmadı.");
                }
            }

            using (var updateSlot = new MySqlCommand(
                       "UPDATE ParkSlots SET IsOccupied = 0 WHERE SlotCode = @slotCode;",
                       connection, transaction))
            {
                updateSlot.Parameters.AddWithValue("@slotCode", record.SlotCode);
                updateSlot.ExecuteNonQuery();
            }

            transaction.Commit();
            return totalFee;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    public DataTable GetHistory(string searchText = "")
    {
        var normalizedSearch = searchText.Trim();
        return Database.ExecuteQuery(
            """
            SELECT pr.Id, pr.Plate, pr.Phone, pr.SlotCode, pr.EntryTime, pr.ExitTime,
                   pr.IsSubscriber, pr.HasWash, pr.HasValet, pr.TotalFee, pr.IsActive,
                   c.FullName AS CustomerName, v.BrandModel, v.Color
            FROM ParkRecords pr
            LEFT JOIN Vehicles v ON v.Plate = pr.Plate
            LEFT JOIN Customers c ON c.Id = v.CustomerId
            WHERE @search = ''
               OR pr.Plate LIKE @search
               OR pr.Phone LIKE @search
               OR pr.SlotCode LIKE @search
               OR c.FullName LIKE @search
               OR v.BrandModel LIKE @search
               OR v.Color LIKE @search
            ORDER BY pr.EntryTime DESC;
            """,
            new MySqlParameter("@search", normalizedSearch.Length == 0 ? string.Empty : $"%{normalizedSearch}%"));
    }

    public (decimal Revenue, int CompletedCount, int ActiveCount) GetReport()
    {
        var table = Database.ExecuteQuery(
            """
            SELECT COALESCE(SUM(CASE WHEN IsActive = 0 THEN TotalFee ELSE 0 END), 0) AS Revenue,
                   COALESCE(SUM(CASE WHEN IsActive = 0 THEN 1 ELSE 0 END), 0) AS CompletedCount,
                   COALESCE(SUM(CASE WHEN IsActive = 1 THEN 1 ELSE 0 END), 0) AS ActiveCount
            FROM ParkRecords;
            """);
        return (
            Convert.ToDecimal(table.Rows[0]["Revenue"]),
            Convert.ToInt32(table.Rows[0]["CompletedCount"]),
            Convert.ToInt32(table.Rows[0]["ActiveCount"]));
    }

    public DataTable GetMonthlyReport()
    {
        return Database.ExecuteQuery(
            """
            SELECT YEAR(EntryTime) AS ReportYear,
                   MONTH(EntryTime) AS ReportMonth,
                   COUNT(*) AS CompletedCount,
                   COALESCE(SUM(TotalFee), 0) AS Revenue
            FROM ParkRecords
            WHERE IsActive = 0
              AND EntryTime >= DATE_SUB(CURDATE(), INTERVAL 12 MONTH)
            GROUP BY YEAR(EntryTime), MONTH(EntryTime)
            ORDER BY ReportYear DESC, ReportMonth DESC;
            """);
    }

    private static int EnsureCustomer(
        MySqlConnection connection,
        MySqlTransaction transaction,
        string fullName,
        string phone)
    {
        // Telefon numarası zaten kayıtlıysa aynı müşteriyi bulur, değilse yeni müşteri oluşturur.
        using var command = new MySqlCommand(
            """
            INSERT INTO Customers (FullName, Phone) VALUES (@name, @phone)
            ON DUPLICATE KEY UPDATE Id = LAST_INSERT_ID(Id), FullName = @name;
            """,
            connection, transaction);
        command.Parameters.AddWithValue("@name", fullName);
        command.Parameters.AddWithValue("@phone", phone);
        command.ExecuteNonQuery();
        return Convert.ToInt32(command.LastInsertedId);
    }

    private static string? SaveVehicle(
        MySqlConnection connection,
        MySqlTransaction transaction,
        string plate,
        string brandModel,
        string color,
        bool isSubscriber,
        string? subscriptionCode,
        int customerId)
    {
        // Abone olmayan araçların kodu temizlenir; kodsuz abone için benzersiz sıra üretilir.
        if (!isSubscriber)
        {
            SaveVehicleRecord(connection, transaction, plate, brandModel, color, false, null, customerId);
            return null;
        }

        if (subscriptionCode is not null)
        {
            SaveVehicleRecord(connection, transaction, plate, brandModel, color, true, subscriptionCode, customerId);
            return subscriptionCode;
        }

        for (var attempt = 0; attempt < 10; attempt++)
        {
            var generatedCode = CustomerService.GenerateNextSubscriptionCode(connection, transaction);
            try
            {
                SaveVehicleRecord(connection, transaction, plate, brandModel, color, true, generatedCode, customerId);
                return generatedCode;
            }
            catch (MySqlException exception) when (exception.Number == 1062)
            {
                if (!SubscriptionCodeExists(connection, transaction, generatedCode))
                {
                    throw;
                }

                if (attempt == 9)
                {
                    throw new InvalidOperationException(
                        "Benzersiz abone numarası oluşturulamadı. Lütfen tekrar deneyin.",
                        exception);
                }
            }
        }

        throw new InvalidOperationException("Benzersiz abone numarası oluşturulamadı. Lütfen tekrar deneyin.");
    }

    private static void SaveVehicleRecord(
        MySqlConnection connection,
        MySqlTransaction transaction,
        string plate,
        string brandModel,
        string color,
        bool isSubscriber,
        string? subscriptionCode,
        int customerId)
    {
        int? vehicleId;
        // Plaka varsa aynı araç güncellenir, yoksa yeni satır eklenir; kod çakışması başka aracı ezmez.
        using (var findVehicle = new MySqlCommand(
                   "SELECT Id FROM Vehicles WHERE Plate = @plate LIMIT 1 FOR UPDATE;",
                   connection, transaction))
        {
            findVehicle.Parameters.AddWithValue("@plate", plate);
            var existingId = findVehicle.ExecuteScalar();
            vehicleId = existingId is null or DBNull ? null : Convert.ToInt32(existingId);
        }

        using var command = vehicleId.HasValue
            ? new MySqlCommand(
                """
                UPDATE Vehicles
                SET BrandModel = @brandModel, Color = @color, IsSubscriber = @subscriber,
                    SubscriptionCode = @subscriptionCode, CustomerId = @customerId
                WHERE Id = @id;
                """,
                connection, transaction)
            : new MySqlCommand(
                """
                INSERT INTO Vehicles
                    (Plate, BrandModel, Color, IsSubscriber, SubscriptionCode, CustomerId)
                VALUES (@plate, @brandModel, @color, @subscriber, @subscriptionCode, @customerId);
                """,
                connection, transaction);
        if (!vehicleId.HasValue)
        {
            command.Parameters.AddWithValue("@plate", plate);
        }
        command.Parameters.AddWithValue("@brandModel", brandModel.Trim());
        command.Parameters.AddWithValue("@color", color.Trim());
        command.Parameters.AddWithValue("@subscriber", isSubscriber);
        command.Parameters.AddWithValue("@subscriptionCode", subscriptionCode is null
            ? DBNull.Value
            : subscriptionCode);
        command.Parameters.AddWithValue("@customerId", customerId);
        if (vehicleId.HasValue)
        {
            command.Parameters.AddWithValue("@id", vehicleId.Value);
        }

        command.ExecuteNonQuery();
    }

    private static bool SubscriptionCodeExists(
        MySqlConnection connection,
        MySqlTransaction transaction,
        string code)
    {
        // Yalnızca çakışan kod gerçekten kayıtlıysa üretim döngüsü yeni numarayla tekrar eder.
        using var command = new MySqlCommand(
            "SELECT Id FROM Vehicles WHERE SubscriptionCode = @code LIMIT 1 FOR UPDATE;",
            connection, transaction);
        command.Parameters.AddWithValue("@code", code);
        return command.ExecuteScalar() is not null;
    }

    private static ParkRecord MapParkRecord(DataRow row) => new()
    {
        Id = Convert.ToInt32(row["Id"]),
        Plate = Convert.ToString(row["Plate"]) ?? string.Empty,
        SubscriptionCode = row["SubscriptionCode"] == DBNull.Value
            ? string.Empty
            : Convert.ToString(row["SubscriptionCode"]) ?? string.Empty,
        Phone = Convert.ToString(row["Phone"]) ?? string.Empty,
        CustomerName = row["CustomerName"] == DBNull.Value ? string.Empty : Convert.ToString(row["CustomerName"]) ?? string.Empty,
        BrandModel = row["BrandModel"] == DBNull.Value ? string.Empty : Convert.ToString(row["BrandModel"]) ?? string.Empty,
        Color = row["Color"] == DBNull.Value ? string.Empty : Convert.ToString(row["Color"]) ?? string.Empty,
        SlotCode = Convert.ToString(row["SlotCode"]) ?? string.Empty,
        EntryTime = Convert.ToDateTime(row["EntryTime"]),
        ExitTime = row["ExitTime"] == DBNull.Value ? null : Convert.ToDateTime(row["ExitTime"]),
        IsSubscriber = Convert.ToBoolean(row["IsSubscriber"]),
        HasWash = Convert.ToBoolean(row["HasWash"]),
        HasValet = Convert.ToBoolean(row["HasValet"]),
        TotalFee = Convert.ToDecimal(row["TotalFee"]),
        IsActive = Convert.ToBoolean(row["IsActive"])
    };

    private static string FindAndOccupySlot(
        MySqlConnection connection,
        MySqlTransaction transaction,
        string? preferredSlotCode)
    {
        // Satır kilidi, aynı boş park yerinin eşzamanlı iki girişe verilmesini engeller.
        string? slotCode;
        using (var selectSlot = new MySqlCommand(
                   preferredSlotCode is null
                       ? "SELECT SlotCode FROM ParkSlots WHERE IsOccupied = 0 ORDER BY SlotCode LIMIT 1 FOR UPDATE;"
                       : "SELECT SlotCode FROM ParkSlots WHERE SlotCode = @slotCode AND IsOccupied = 0 FOR UPDATE;",
                   connection, transaction))
        {
            if (preferredSlotCode is not null)
            {
                selectSlot.Parameters.AddWithValue("@slotCode", preferredSlotCode.Trim().ToUpperInvariant());
            }
            slotCode = Convert.ToString(selectSlot.ExecuteScalar());
        }

        if (string.IsNullOrEmpty(slotCode))
        {
            throw new InvalidOperationException(preferredSlotCode is null
                ? "Boş park yeri bulunmuyor."
                : $"Seçilen {preferredSlotCode} park yeri artık boş değil. Haritayı yenileyip tekrar deneyin.");
        }

        using var updateSlot = new MySqlCommand(
            "UPDATE ParkSlots SET IsOccupied = 1 WHERE SlotCode = @slotCode AND IsOccupied = 0;",
            connection, transaction);
        updateSlot.Parameters.AddWithValue("@slotCode", slotCode);
        if (updateSlot.ExecuteNonQuery() != 1)
        {
            throw new InvalidOperationException("Park yeri başka bir işlem tarafından alındı. Tekrar deneyin.");
        }

        return slotCode;
    }
}
