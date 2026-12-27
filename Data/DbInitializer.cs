using System.Diagnostics;
using MySql.Data.MySqlClient;
using ParkFlex.Services;

namespace ParkFlex.Data;

// Uygulama açılışında veritabanı şemasını ve tekrarlanabilir başlangıç verilerini hazırlar.
public static class DbInitializer
{
    // Başlatma başarısız olduğunda arayüzde gösterilebilecek son veritabanı hatası.
    public static string? LastInitializationError { get; private set; }

    // Veritabanını oluşturur, eski şemaları günceller ve eksik örnek verileri ekler.
    public static bool Initialize()
    {
        LastInitializationError = null;
        try
        {
            // Önce veritabanını, ardından uygulamanın tablolarını ve başlangıç verilerini hazırlar.
            using (var serverConnection = Database.GetServerConnection())
            {
                serverConnection.Open();
                var databaseName = Database.GetDatabaseName();
                if (string.IsNullOrWhiteSpace(databaseName))
                {
                    throw new InvalidOperationException(
                        "PARKFLEX_CONNECTION_STRING içinde bir Database adı belirtilmelidir.");
                }

                var escapedDatabaseName = databaseName.Replace("`", "``", StringComparison.Ordinal);
                using var createDatabase = new MySqlCommand(
                    $"CREATE DATABASE IF NOT EXISTS `{escapedDatabaseName}` CHARACTER SET utf8mb4 COLLATE utf8mb4_turkish_ci;",
                    serverConnection);
                createDatabase.ExecuteNonQuery();
            }

            using var connection = Database.GetConnection();
            connection.Open();
            // Bu tablo tanımları, uygulamanın kullandığı temel veri yapısını oluşturur.
            var statements = new[]
            {
                """
                CREATE TABLE IF NOT EXISTS Users (
                    Id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
                    Username VARCHAR(50) NOT NULL UNIQUE,
                    Password VARCHAR(255) NOT NULL,
                    Role VARCHAR(20) NOT NULL
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
                """,
                """
                CREATE TABLE IF NOT EXISTS Customers (
                    Id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
                    FullName VARCHAR(120) NOT NULL,
                    Phone VARCHAR(30) NOT NULL UNIQUE
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
                """,
                """
                CREATE TABLE IF NOT EXISTS Vehicles (
                    Id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
                    Plate VARCHAR(20) NOT NULL UNIQUE,
                    BrandModel VARCHAR(100) NOT NULL DEFAULT '',
                    Color VARCHAR(50) NOT NULL DEFAULT '',
                    IsSubscriber TINYINT(1) NOT NULL DEFAULT 0,
                    SubscriptionCode VARCHAR(20) NULL UNIQUE,
                    CustomerId INT NULL,
                    CONSTRAINT FK_Vehicles_Customers FOREIGN KEY (CustomerId)
                        REFERENCES Customers(Id) ON DELETE SET NULL
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
                """,
                """
                CREATE TABLE IF NOT EXISTS ParkSlots (
                    Id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
                    SlotCode VARCHAR(5) NOT NULL UNIQUE,
                    IsOccupied TINYINT(1) NOT NULL DEFAULT 0
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
                """,
                """
                CREATE TABLE IF NOT EXISTS ParkRecords (
                    Id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
                    Plate VARCHAR(20) NOT NULL,
                    Phone VARCHAR(30) NOT NULL,
                    SlotCode VARCHAR(5) NOT NULL,
                    EntryTime DATETIME NOT NULL,
                    ExitTime DATETIME NULL,
                    IsSubscriber TINYINT(1) NOT NULL DEFAULT 0,
                    HasWash TINYINT(1) NOT NULL DEFAULT 0,
                    HasValet TINYINT(1) NOT NULL DEFAULT 0,
                    TotalFee DECIMAL(10,2) NOT NULL DEFAULT 0,
                    IsActive TINYINT(1) NOT NULL DEFAULT 1,
                    INDEX IX_ParkRecords_ActivePlate (Plate, IsActive),
                    INDEX IX_ParkRecords_EntryTime (EntryTime)
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
                """,
                """
                CREATE TABLE IF NOT EXISTS AppMetadata (
                    `Key` VARCHAR(100) NOT NULL PRIMARY KEY,
                    `Value` VARCHAR(255) NOT NULL
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
                """
            };

            foreach (var sql in statements)
            {
                using var command = new MySqlCommand(sql, connection);
                command.ExecuteNonQuery();
            }

            EnsureSubscriptionSchema(connection);

            // Başlangıç verileri tekrar tekrar eklenmesin diye seed metotları metadata işaretlerini kontrol eder.
            SeedSlots(connection);
            SeedUsers(connection);
            SeedSampleData(connection);
            // Eski demo verisi olan kurulumları sürüm işaretleriyle bir defa günceller.
            SeedMatureDemoData(connection);
            // Örnek geçmişi ve aktif araç sayısını hedef değerlere tamamlar.
            SeedDemoShowcase(connection);
            // Örnek aboneler her açılışta güvenle kontrol edilir; var olan kayıtlar silinmez.
            SeedSubscribers(connection);
            // Seed işlemlerinin eklediği aboneler dahil tüm eksik kodları tamamlar.
            EnsureSubscriptionCodes(connection);
            return true;
        }
        catch (MySqlException exception)
        {
            LastInitializationError = exception.Message;
            Debug.WriteLine($"MySQL initialization error: {exception.Message}");
            return false;
        }
        catch (InvalidOperationException exception)
        {
            LastInitializationError = exception.Message;
            Debug.WriteLine($"Database initialization error: {exception.Message}");
            return false;
        }
        catch (ArgumentException exception)
        {
            LastInitializationError = exception.Message;
            Debug.WriteLine($"Database connection configuration error: {exception.Message}");
            return false;
        }
    }

    private static void EnsureSubscriptionSchema(MySqlConnection connection)
    {
        // Eski kurulumlarda kod alanı veya benzersiz indeksi yoksa yalnızca eksik olanı ekler.
        using (var columnCheck = new MySqlCommand(
                   """
                   SELECT COUNT(*) FROM information_schema.COLUMNS
                   WHERE TABLE_SCHEMA = DATABASE()
                     AND TABLE_NAME = 'Vehicles'
                     AND COLUMN_NAME = 'SubscriptionCode';
                   """,
                   connection))
        {
            if (Convert.ToInt32(columnCheck.ExecuteScalar()) == 0)
            {
                using var addColumn = new MySqlCommand(
                    "ALTER TABLE Vehicles ADD COLUMN SubscriptionCode VARCHAR(20) NULL;",
                    connection);
                addColumn.ExecuteNonQuery();
            }

        }

        using var indexCheck = new MySqlCommand(
            """
            SELECT COUNT(*) FROM information_schema.STATISTICS
            WHERE TABLE_SCHEMA = DATABASE()
              AND TABLE_NAME = 'Vehicles'
              AND COLUMN_NAME = 'SubscriptionCode'
              AND NON_UNIQUE = 0;
            """,
            connection);
        if (Convert.ToInt32(indexCheck.ExecuteScalar()) == 0)
        {
            using var addIndex = new MySqlCommand(
                "CREATE UNIQUE INDEX UX_Vehicles_SubscriptionCode ON Vehicles (SubscriptionCode);",
                connection);
            addIndex.ExecuteNonQuery();
        }
    }

    private static void EnsureSubscriptionCodes(MySqlConnection connection)
    {
        // Eksik kodları tek bir transaction'da kilitleyip sırayla doldurur.
        // UNIQUE çakışması olursa transaction'ı geri alıp yeni kodla yeniden dener.
        for (var attempt = 0; attempt < 10; attempt++)
        {
            using var transaction = connection.BeginTransaction();
            try
            {
                var missingIds = new List<int>();
                using (var selectMissing = new MySqlCommand(
                           """
                           SELECT Id
                           FROM Vehicles
                           WHERE IsSubscriber = 1
                             AND (SubscriptionCode IS NULL OR TRIM(SubscriptionCode) = '')
                           ORDER BY Id
                           FOR UPDATE;
                           """,
                           connection,
                           transaction))
                using (var reader = selectMissing.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        missingIds.Add(reader.GetInt32(0));
                    }
                }

                foreach (var vehicleId in missingIds)
                {
                    var code = CustomerService.GenerateNextSubscriptionCode(connection, transaction);
                    using var update = new MySqlCommand(
                        """
                        UPDATE Vehicles
                        SET SubscriptionCode = @code
                        WHERE Id = @id
                          AND IsSubscriber = 1
                          AND (SubscriptionCode IS NULL OR TRIM(SubscriptionCode) = '');
                        """,
                        connection,
                        transaction);
                    update.Parameters.AddWithValue("@code", code);
                    update.Parameters.AddWithValue("@id", vehicleId);
                    if (update.ExecuteNonQuery() != 1)
                    {
                        throw new InvalidOperationException(
                            "Abone numarası eksik olan araç kaydı güncellenemedi.");
                    }
                }

                transaction.Commit();
                return;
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
    }

    private static void SeedSlots(MySqlConnection connection)
    {
        // A1-D5 arasındaki 20 park yerini eksik olanları ekleyerek hazırlar.
        using var command = new MySqlCommand(
            "INSERT IGNORE INTO ParkSlots (SlotCode, IsOccupied) VALUES (@code, 0);",
            connection);

        var codeParameter = command.Parameters.Add("@code", MySqlDbType.VarChar, 5);
        for (var row = 'A'; row <= 'D'; row++)
        {
            for (var number = 1; number <= 5; number++)
            {
                codeParameter.Value = $"{row}{number}";
                command.ExecuteNonQuery();
            }
        }
    }

    private static void SeedUsers(MySqlConnection connection)
    {
        // Demo/yönetim ve gişe kullanıcılarını mevcut kayıtları ezmeden ekler.
        using var command = new MySqlCommand(
            """
            INSERT IGNORE INTO Users (Username, Password, Role)
            VALUES ('admin', '123', 'Admin'), ('gise', '123', 'Gise');
            """,
            connection);
        command.ExecuteNonQuery();
    }

    private static void SeedSampleData(MySqlConnection connection)
    {
        // Eski demo kurulumlarını tanır; gerçek veya farklı kayıtları otomatik örneklerle değiştirmez.
        using (var seededCommand = new MySqlCommand(
                   "SELECT COUNT(*) FROM AppMetadata WHERE `Key` = 'demo-history-v1';",
                   connection))
        {
            if (Convert.ToInt64(seededCommand.ExecuteScalar()) > 0)
            {
                return;
            }
        }

        long recordCount;
        using (var countCommand = new MySqlCommand("SELECT COUNT(*) FROM ParkRecords;", connection))
        {
            recordCount = Convert.ToInt64(countCommand.ExecuteScalar());
        }

        var isLegacyDemoData = false;
        if (recordCount > 0)
        {
            using var legacyCommand = new MySqlCommand(
                """
                SELECT COUNT(*), COUNT(DISTINCT Plate),
                       SUM(Plate IN ('28 ABC 123', '28 GZ 028', '34 PF 2026',
                                     '28 AB 456', '61 TS 061', '28 GF 777'))
                FROM ParkRecords;
                """,
                connection);
            using var reader = legacyCommand.ExecuteReader();
            if (reader.Read())
            {
                isLegacyDemoData =
                    recordCount == 6 &&
                    Convert.ToInt32(reader.GetValue(0)) == 6 &&
                    Convert.ToInt32(reader.GetValue(1)) == 6 &&
                    Convert.ToInt32(reader.GetValue(2)) == 6;
            }

            if (!isLegacyDemoData)
            {
                return;
            }
        }

        var now = DateTime.Now;
        var samples = recordCount == 0
            ? new[]
            {
                new SampleVehicle("Ahmet Yılmaz", "05551000001", "28 ABC 123", "Toyota Corolla", "Beyaz", "A1", now.AddHours(-2.5), null, false, false, false),
                new SampleVehicle("Ayşe Demir", "05551000002", "28 GZ 028", "Renault Clio", "Gri", "A2", now.AddHours(-1), null, true, true, false),
                new SampleVehicle("Mehmet Kaya", "05551000003", "34 PF 2026", "Fiat Egea", "Siyah", "B1", now.AddMinutes(-35), null, false, false, true),
                new SampleVehicle("Zeynep Şahin", "05551000004", "28 AB 456", "Honda Civic", "Mavi", "C1", now.AddDays(-1).AddHours(-4), now.AddDays(-1).AddHours(-2), false, true, false),
                new SampleVehicle("Mustafa Arslan", "05551000005", "61 TS 061", "Volkswagen Polo", "Kırmızı", "C2", now.AddDays(-2).AddHours(-3), now.AddDays(-2).AddHours(-1), true, false, true),
                new SampleVehicle("Elif Çelik", "05551000006", "28 GF 777", "Hyundai i20", "Gümüş", "D1", now.AddDays(-3).AddHours(-5), now.AddDays(-3).AddHours(-2), false, false, false)
            }
            : Array.Empty<SampleVehicle>();

        using var transaction = connection.BeginTransaction();
        try
        {
            foreach (var sample in samples)
            {
                var customerId = GetOrCreateSampleCustomer(connection, transaction, sample.FullName, sample.Phone);
                SaveSampleVehicle(connection, transaction, sample, customerId);
                var isActive = sample.ExitTime is null;
                var totalFee = isActive
                    ? 0m
                    : (decimal)Math.Max(1, (int)Math.Ceiling((sample.ExitTime!.Value - sample.EntryTime).TotalMinutes / 60d)) * 50m
                      + (sample.HasWash ? 200m : 0m)
                      + (sample.HasValet ? 100m : 0m);

                using var recordCommand = new MySqlCommand(
                    """
                    INSERT INTO ParkRecords
                        (Plate, Phone, SlotCode, EntryTime, ExitTime, IsSubscriber,
                         HasWash, HasValet, TotalFee, IsActive)
                    VALUES
                        (@plate, @phone, @slotCode, @entryTime, @exitTime, @subscriber,
                         @wash, @valet, @totalFee, @isActive);
                    """,
                    connection,
                    transaction);
                recordCommand.Parameters.AddWithValue("@plate", sample.Plate);
                recordCommand.Parameters.AddWithValue("@phone", sample.Phone);
                recordCommand.Parameters.AddWithValue("@slotCode", sample.SlotCode);
                recordCommand.Parameters.AddWithValue("@entryTime", sample.EntryTime);
                recordCommand.Parameters.AddWithValue("@exitTime", sample.ExitTime is null ? DBNull.Value : sample.ExitTime.Value);
                recordCommand.Parameters.AddWithValue("@subscriber", sample.IsSubscriber);
                recordCommand.Parameters.AddWithValue("@wash", sample.HasWash);
                recordCommand.Parameters.AddWithValue("@valet", sample.HasValet);
                recordCommand.Parameters.AddWithValue("@totalFee", totalFee);
                recordCommand.Parameters.AddWithValue("@isActive", isActive);
                recordCommand.ExecuteNonQuery();

                if (isActive)
                {
                    using var slotCommand = new MySqlCommand(
                        "UPDATE ParkSlots SET IsOccupied = 1 WHERE SlotCode = @slotCode;",
                        connection,
                        transaction);
                    slotCommand.Parameters.AddWithValue("@slotCode", sample.SlotCode);
                    slotCommand.ExecuteNonQuery();
                }
            }

            SeedHistoricalRecords(connection, transaction, now);
            using (var markerCommand = new MySqlCommand(
                       "INSERT INTO AppMetadata (`Key`, `Value`) VALUES ('demo-history-v1', 'seeded');",
                       connection,
                       transaction))
            {
                markerCommand.ExecuteNonQuery();
            }

            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    private static void SeedHistoricalRecords(
        MySqlConnection connection,
        MySqlTransaction transaction,
        DateTime now)
    {
        // Demo raporlarında kullanılmak üzere son 12 aya yayılan tamamlanmış kayıtlar ekler.
        var vehicles = GetHistoricalVehicles(now);

        for (var index = 0; index < vehicles.Length; index++)
        {
            var vehicle = vehicles[index];
            var customerId = GetOrCreateSampleCustomer(connection, transaction, vehicle.FullName, vehicle.Phone);
            SaveSampleVehicle(connection, transaction, vehicle, customerId);
        }

        SeedHistoricalRecords(connection, transaction, now, vehicles, 240);
    }

    private static SampleVehicle[] GetHistoricalVehicles(DateTime now) =>
    [
            new SampleVehicle("Deniz Aydın", "05552000001", "28 DA 101", "Toyota Corolla", "Beyaz", "", now, now, false, false, false),
            new SampleVehicle("Ece Yıldız", "05552000002", "28 EY 202", "Renault Megane", "Gri", "", now, now, true, false, false),
            new SampleVehicle("Can Öztürk", "05552000003", "28 CO 303", "Ford Focus", "Mavi", "", now, now, false, true, false),
            new SampleVehicle("Selin Koç", "05552000004", "28 SK 404", "Fiat Egea", "Siyah", "", now, now, false, false, true),
            new SampleVehicle("Emre Aslan", "05552000005", "28 EA 505", "Hyundai i20", "Kırmızı", "", now, now, true, true, false),
            new SampleVehicle("Derya Kurt", "05552000006", "28 DK 606", "Honda Civic", "Gümüş", "", now, now, false, false, false),
            new SampleVehicle("Burak Polat", "05552000007", "28 BP 707", "Volkswagen Golf", "Beyaz", "", now, now, false, false, false),
            new SampleVehicle("Seda Güneş", "05552000008", "28 SG 808", "Dacia Duster", "Turuncu", "", now, now, true, false, true),
            new SampleVehicle("Okan Yalçın", "05552000009", "28 OY 909", "Opel Astra", "Lacivert", "", now, now, false, true, false),
            new SampleVehicle("Buse Arı", "05552000010", "28 BA 110", "Peugeot 208", "Beyaz", "", now, now, false, false, false),
            new SampleVehicle("Kaan Erdem", "05552000011", "28 KE 211", "Skoda Octavia", "Gri", "", now, now, true, false, false),
            new SampleVehicle("İrem Doğan", "05552000012", "28 ID 312", "Nissan Qashqai", "Yeşil", "", now, now, false, false, true),
            new SampleVehicle("Mert Çetin", "05552000013", "28 MC 413", "Kia Sportage", "Siyah", "", now, now, false, true, false),
            new SampleVehicle("Aslı Kılıç", "05552000014", "28 AK 514", "Seat Ibiza", "Mavi", "", now, now, false, false, false),
            new SampleVehicle("Onur Şen", "05552000015", "28 OS 615", "BMW 1 Serisi", "Siyah", "", now, now, true, false, false),
            new SampleVehicle("Gizem Öz", "05552000016", "28 GO 716", "Mercedes A Serisi", "Gümüş", "", now, now, false, false, true),
            new SampleVehicle("Tolga Işık", "05552000017", "28 TI 817", "Toyota Yaris", "Sarı", "", now, now, false, false, false),
            new SampleVehicle("Ceren Aksoy", "05552000018", "28 CA 918", "Citroen C3", "Beyaz", "", now, now, true, true, false),
            new SampleVehicle("Umut Karaca", "05552000019", "28 UK 119", "Renault Clio", "Kırmızı", "", now, now, false, false, false),
            new SampleVehicle("Pınar Taş", "05552000020", "28 PT 220", "Ford Puma", "Gri", "", now, now, false, false, true),
            new SampleVehicle("Eren Yavuz", "05552000021", "28 EY 321", "Hyundai Tucson", "Lacivert", "", now, now, true, false, false),
            new SampleVehicle("Lale Demir", "05552000022", "28 LD 422", "Opel Corsa", "Turuncu", "", now, now, false, true, false),
            new SampleVehicle("Barış Akın", "05552000023", "28 BA 523", "Volkswagen Passat", "Beyaz", "", now, now, false, false, false),
            new SampleVehicle("Nihan Erol", "05552000024", "28 NE 624", "Peugeot 3008", "Mavi", "", now, now, true, false, true)
    ];

    private static void SeedHistoricalRecords(
        MySqlConnection connection,
        MySqlTransaction transaction,
        DateTime now,
        SampleVehicle[] vehicles,
        int recordCount)
    {
        for (var index = 0; index < recordCount; index++)
        {
            var vehicle = vehicles[index % vehicles.Length];
            var daysAgo = 1 + (index * 364 / Math.Max(1, recordCount - 1));
            var entryTime = now.Date.AddDays(-daysAgo)
                .AddHours(7 + (index * 7 % 14))
                .AddMinutes((index * 17) % 60);
            var durationMinutes = 35 + (index * 47 % 205);
            var exitTime = entryTime.AddMinutes(durationMinutes);
            var subscriber = vehicle.IsSubscriber;
            var hasWash = vehicle.HasWash && index % 3 != 0;
            var hasValet = vehicle.HasValet && index % 4 == 0;
            var billedHours = Math.Max(1, (int)Math.Ceiling(durationMinutes / 60d));
            var totalFee = billedHours * 50m +
                           (hasWash ? 200m : 0m) +
                           (hasValet ? 100m : 0m);
            var slotCode = $"{(char)('A' + index % 4)}{1 + index * 7 % 5}";

            using var recordCommand = new MySqlCommand(
                """
                INSERT INTO ParkRecords
                    (Plate, Phone, SlotCode, EntryTime, ExitTime, IsSubscriber,
                     HasWash, HasValet, TotalFee, IsActive)
                VALUES
                    (@plate, @phone, @slotCode, @entryTime, @exitTime, @subscriber,
                     @wash, @valet, @totalFee, 0);
                """,
                connection,
                transaction);
            recordCommand.Parameters.AddWithValue("@plate", vehicle.Plate);
            recordCommand.Parameters.AddWithValue("@phone", vehicle.Phone);
            recordCommand.Parameters.AddWithValue("@slotCode", slotCode);
            recordCommand.Parameters.AddWithValue("@entryTime", entryTime);
            recordCommand.Parameters.AddWithValue("@exitTime", exitTime);
            recordCommand.Parameters.AddWithValue("@subscriber", subscriber);
            recordCommand.Parameters.AddWithValue("@wash", hasWash);
            recordCommand.Parameters.AddWithValue("@valet", hasValet);
            recordCommand.Parameters.AddWithValue("@totalFee", totalFee);
            recordCommand.ExecuteNonQuery();
        }
    }

    private static void SeedMatureDemoData(MySqlConnection connection)
    {
        if (!MetadataExists(connection, "demo-history-v1") ||
            MetadataExists(connection, "demo-history-v2"))
        {
            return;
        }

        var now = DateTime.Now;
        var activeVehicles = new[]
        {
            new SampleVehicle("Fırat Özdemir", "05553000001", "28 FO 801", "Toyota C-HR", "Gri", "A3", now.AddHours(-1.4), null, false, true, false),
            new SampleVehicle("Melis Korkmaz", "05553000002", "28 MK 802", "Renault Captur", "Turuncu", "A4", now.AddMinutes(-48), null, true, false, false),
            new SampleVehicle("Serkan Uçar", "05553000003", "28 SU 803", "Ford Focus", "Lacivert", "B2", now.AddHours(-3.2), null, false, false, true),
            new SampleVehicle("Nazlı Bilgin", "05553000004", "28 NB 804", "Hyundai Bayon", "Beyaz", "C3", now.AddMinutes(-22), null, false, false, false),
            new SampleVehicle("Kerem Toprak", "05553000005", "28 KT 805", "Skoda Kamiq", "Yeşil", "D2", now.AddHours(-2.1), null, true, true, false)
        };

        using var transaction = connection.BeginTransaction();
        try
        {
            foreach (var vehicle in activeVehicles)
            {
                AddActiveSampleVehicle(connection, transaction, vehicle);
            }

            SeedHistoricalRecords(connection, transaction, now, GetHistoricalVehicles(now), 360);
            AddMetadata(connection, transaction, "demo-history-v2");
            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    private static void SeedDemoShowcase(MySqlConnection connection)
    {
        if (MetadataExists(connection, "demo-history-v3"))
        {
            return;
        }

        var completedCount = 0;
        var activeCount = 0;
        using (var command = new MySqlCommand(
                   """
                   SELECT COALESCE(SUM(CASE WHEN IsActive = 0 THEN 1 ELSE 0 END), 0) AS CompletedCount,
                          COALESCE(SUM(CASE WHEN IsActive = 1 THEN 1 ELSE 0 END), 0) AS ActiveCount
                   FROM ParkRecords;
                   """,
                   connection))
        using (var reader = command.ExecuteReader())
        {
            if (reader.Read())
            {
                completedCount = Convert.ToInt32(reader["CompletedCount"]);
                activeCount = Convert.ToInt32(reader["ActiveCount"]);
            }
        }

        var now = DateTime.Now;
        var vehicles = GetHistoricalVehicles(now);
        var historyToAdd = Math.Max(0, 600 - completedCount);
        var activeVehicles = new[]
        {
            new SampleVehicle("Fırat Özdemir", "05553000001", "28 FO 801", "Toyota C-HR", "Gri", "", now.AddHours(-1.4), null, false, true, false),
            new SampleVehicle("Melis Korkmaz", "05553000002", "28 MK 802", "Renault Captur", "Turuncu", "", now.AddMinutes(-48), null, true, false, false),
            new SampleVehicle("Serkan Uçar", "05553000003", "28 SU 803", "Ford Focus", "Lacivert", "", now.AddHours(-3.2), null, false, false, true),
            new SampleVehicle("Nazlı Bilgin", "05553000004", "28 NB 804", "Hyundai Bayon", "Beyaz", "", now.AddMinutes(-22), null, false, false, false),
            new SampleVehicle("Kerem Toprak", "05553000005", "28 KT 805", "Skoda Kamiq", "Yeşil", "", now.AddHours(-2.1), null, true, true, false),
            new SampleVehicle("Eylül Aktaş", "05553000006", "28 EA 806", "Peugeot 2008", "Gri", "", now.AddMinutes(-65), null, false, false, false),
            new SampleVehicle("Alp Sönmez", "05553000007", "28 AS 807", "Volkswagen T-Roc", "Siyah", "", now.AddHours(-2.7), null, false, true, false),
            new SampleVehicle("Mina Yüksel", "05553000008", "28 MY 808", "Opel Mokka", "Beyaz", "", now.AddMinutes(-18), null, true, false, true)
        };

        using var transaction = connection.BeginTransaction();
        try
        {
            if (historyToAdd > 0)
            {
                foreach (var vehicle in vehicles)
                {
                    var customerId = GetOrCreateSampleCustomer(connection, transaction, vehicle.FullName, vehicle.Phone);
                    SaveSampleVehicle(connection, transaction, vehicle, customerId);
                }

                SeedHistoricalRecords(connection, transaction, now, vehicles, historyToAdd);
            }

            var activeToAdd = Math.Min(Math.Max(0, 8 - activeCount), activeVehicles.Length);
            for (var index = 0; index < activeToAdd; index++)
            {
                var slotCode = GetFirstFreeSlot(connection, transaction);
                if (slotCode is null)
                {
                    break;
                }

                AddActiveSampleVehicle(
                    connection,
                    transaction,
                    activeVehicles[index] with { SlotCode = slotCode });
            }

            AddMetadata(connection, transaction, "demo-history-v3");
            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    private static bool MetadataExists(MySqlConnection connection, string key)
    {
        using var command = new MySqlCommand(
            "SELECT COUNT(*) FROM AppMetadata WHERE `Key` = @key;",
            connection);
        command.Parameters.AddWithValue("@key", key);
        return Convert.ToInt64(command.ExecuteScalar()) > 0;
    }

    private static void AddMetadata(
        MySqlConnection connection,
        MySqlTransaction transaction,
        string key)
    {
        using var command = new MySqlCommand(
            "INSERT INTO AppMetadata (`Key`, `Value`) VALUES (@key, 'seeded');",
            connection,
            transaction);
        command.Parameters.AddWithValue("@key", key);
        command.ExecuteNonQuery();
    }

    private static void SeedSubscribers(MySqlConnection connection)
    {
        // Sabit örnek kodlar, sonraki çalıştırmalarda INSERT IGNORE sayesinde yinelenmez.
        var samples = new[]
        {
            (FullName: "Ahmet Yılmaz", Phone: "05559991001", Plate: "34 AB 1001", BrandModel: "Toyota Corolla", Color: "Beyaz", Code: "AB-1001"),
            (FullName: "Elif Kaya", Phone: "05559991002", Plate: "06 CD 1002", BrandModel: "Renault Clio", Color: "Gri", Code: "AB-1002"),
            (FullName: "Mehmet Demir", Phone: "05559991003", Plate: "35 EF 1003", BrandModel: "Fiat Egea", Color: "Siyah", Code: "AB-1003")
        };

        using var transaction = connection.BeginTransaction();
        try
        {
            foreach (var sample in samples)
            {
                using (var insertCustomer = new MySqlCommand(
                           "INSERT IGNORE INTO Customers (FullName, Phone) VALUES (@name, @phone);",
                           connection, transaction))
                {
                    insertCustomer.Parameters.AddWithValue("@name", sample.FullName);
                    insertCustomer.Parameters.AddWithValue("@phone", sample.Phone);
                    insertCustomer.ExecuteNonQuery();
                }

                using (var updatePlaceholder = new MySqlCommand(
                           """
                           UPDATE Customers
                           SET FullName = @name
                           WHERE Phone = @phone AND FullName LIKE 'Örnek Abone%';
                           """,
                           connection, transaction))
                {
                    // Yalnızca bu örnek telefonlara bağlı eski yer tutucu adlar değiştirilir.
                    updatePlaceholder.Parameters.AddWithValue("@name", sample.FullName);
                    updatePlaceholder.Parameters.AddWithValue("@phone", sample.Phone);
                    updatePlaceholder.ExecuteNonQuery();
                }

                int customerId;
                using (var findCustomer = new MySqlCommand(
                           "SELECT Id FROM Customers WHERE Phone = @phone;",
                           connection, transaction))
                {
                    findCustomer.Parameters.AddWithValue("@phone", sample.Phone);
                    customerId = Convert.ToInt32(findCustomer.ExecuteScalar());
                }

                // INSERT IGNORE, plaka veya abone kodu zaten kullanılıyorsa mevcut araca dokunmaz.
                using var insertVehicle = new MySqlCommand(
                    """
                    INSERT IGNORE INTO Vehicles
                        (Plate, BrandModel, Color, IsSubscriber, SubscriptionCode, CustomerId)
                    VALUES
                        (@plate, @brandModel, @color, 1, @subscriptionCode, @customerId);
                    """,
                    connection, transaction);
                insertVehicle.Parameters.AddWithValue("@plate", sample.Plate);
                insertVehicle.Parameters.AddWithValue("@brandModel", sample.BrandModel);
                insertVehicle.Parameters.AddWithValue("@color", sample.Color);
                insertVehicle.Parameters.AddWithValue("@subscriptionCode", sample.Code);
                insertVehicle.Parameters.AddWithValue("@customerId", customerId);
                insertVehicle.ExecuteNonQuery();
            }

            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    private static void AddActiveSampleVehicle(
        MySqlConnection connection,
        MySqlTransaction transaction,
        SampleVehicle vehicle)
    {
        var customerId = GetOrCreateSampleCustomer(connection, transaction, vehicle.FullName, vehicle.Phone);
        SaveSampleVehicle(connection, transaction, vehicle, customerId);

        using (var command = new MySqlCommand(
                   """
                   INSERT INTO ParkRecords
                       (Plate, Phone, SlotCode, EntryTime, IsSubscriber, HasWash, HasValet, IsActive)
                   VALUES
                       (@plate, @phone, @slotCode, @entryTime, @subscriber, @wash, @valet, 1);
                   """,
                   connection,
                   transaction))
        {
            command.Parameters.AddWithValue("@plate", vehicle.Plate);
            command.Parameters.AddWithValue("@phone", vehicle.Phone);
            command.Parameters.AddWithValue("@slotCode", vehicle.SlotCode);
            command.Parameters.AddWithValue("@entryTime", vehicle.EntryTime);
            command.Parameters.AddWithValue("@subscriber", vehicle.IsSubscriber);
            command.Parameters.AddWithValue("@wash", vehicle.HasWash);
            command.Parameters.AddWithValue("@valet", vehicle.HasValet);
            command.ExecuteNonQuery();
        }

        using var slotCommand = new MySqlCommand(
            "UPDATE ParkSlots SET IsOccupied = 1 WHERE SlotCode = @slotCode AND IsOccupied = 0;",
            connection,
            transaction);
        slotCommand.Parameters.AddWithValue("@slotCode", vehicle.SlotCode);
        if (slotCommand.ExecuteNonQuery() != 1)
        {
            throw new InvalidOperationException($"Park yeri {vehicle.SlotCode} örnek araç için alınamadı.");
        }
    }

    private static string? GetFirstFreeSlot(
        MySqlConnection connection,
        MySqlTransaction transaction)
    {
        using var command = new MySqlCommand(
            "SELECT SlotCode FROM ParkSlots WHERE IsOccupied = 0 ORDER BY SlotCode LIMIT 1 FOR UPDATE;",
            connection,
            transaction);
        return Convert.ToString(command.ExecuteScalar());
    }

    private static int GetOrCreateSampleCustomer(
        MySqlConnection connection,
        MySqlTransaction transaction,
        string fullName,
        string phone)
    {
        using var command = new MySqlCommand(
            """
            INSERT INTO Customers (FullName, Phone)
            VALUES (@name, @phone)
            ON DUPLICATE KEY UPDATE Id = LAST_INSERT_ID(Id), FullName = @name;
            """,
            connection,
            transaction);
        command.Parameters.AddWithValue("@name", fullName);
        command.Parameters.AddWithValue("@phone", phone);
        command.ExecuteNonQuery();
        return checked((int)command.LastInsertedId);
    }

    private static void SaveSampleVehicle(
        MySqlConnection connection,
        MySqlTransaction transaction,
        SampleVehicle sample,
        int customerId)
    {
        using var command = new MySqlCommand(
            """
            INSERT INTO Vehicles (Plate, BrandModel, Color, IsSubscriber, CustomerId)
            VALUES (@plate, @brandModel, @color, @subscriber, @customerId)
            ON DUPLICATE KEY UPDATE BrandModel = @brandModel, Color = @color,
                IsSubscriber = @subscriber, CustomerId = @customerId;
            """,
            connection,
            transaction);
        command.Parameters.AddWithValue("@plate", sample.Plate);
        command.Parameters.AddWithValue("@brandModel", sample.BrandModel);
        command.Parameters.AddWithValue("@color", sample.Color);
        command.Parameters.AddWithValue("@subscriber", sample.IsSubscriber);
        command.Parameters.AddWithValue("@customerId", customerId);
        command.ExecuteNonQuery();
    }

    private sealed record SampleVehicle(
        string FullName,
        string Phone,
        string Plate,
        string BrandModel,
        string Color,
        string SlotCode,
        DateTime EntryTime,
        DateTime? ExitTime,
        bool IsSubscriber,
        bool HasWash,
        bool HasValet);
}
