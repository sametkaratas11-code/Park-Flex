-- ParkFlex MySQL 8 schema and fresh-install seed data.
-- ParkSlots is the parking-space table; ParkRecords stores parking sessions.
-- Tariff values are currently constants in Services/ParkService.cs, not a table.

CREATE DATABASE IF NOT EXISTS `parkflex_db`
    CHARACTER SET utf8mb4
    COLLATE utf8mb4_turkish_ci;
USE `parkflex_db`;
SET NAMES utf8mb4;

CREATE TABLE IF NOT EXISTS `Users` (
    `Id` INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `Username` VARCHAR(50) NOT NULL UNIQUE,
    `Password` VARCHAR(255) NOT NULL,
    `Role` VARCHAR(20) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `Customers` (
    `Id` INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `FullName` VARCHAR(120) NOT NULL,
    `Phone` VARCHAR(30) NOT NULL UNIQUE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `Vehicles` (
    `Id` INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `Plate` VARCHAR(20) NOT NULL UNIQUE,
    `BrandModel` VARCHAR(100) NOT NULL DEFAULT '',
    `Color` VARCHAR(50) NOT NULL DEFAULT '',
    `IsSubscriber` TINYINT(1) NOT NULL DEFAULT 0,
    -- NULL abone olmayan araçlara izin verir; UNIQUE her kodun tek araca ait olmasını sağlar.
    `SubscriptionCode` VARCHAR(20) NULL UNIQUE,
    `CustomerId` INT NULL,
    CONSTRAINT `FK_Vehicles_Customers` FOREIGN KEY (`CustomerId`)
        REFERENCES `Customers` (`Id`) ON DELETE SET NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `ParkSlots` (
    `Id` INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `SlotCode` VARCHAR(5) NOT NULL UNIQUE,
    `IsOccupied` TINYINT(1) NOT NULL DEFAULT 0
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `ParkRecords` (
    `Id` INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `Plate` VARCHAR(20) NOT NULL,
    `Phone` VARCHAR(30) NOT NULL,
    `SlotCode` VARCHAR(5) NOT NULL,
    `EntryTime` DATETIME NOT NULL,
    `ExitTime` DATETIME NULL,
    `IsSubscriber` TINYINT(1) NOT NULL DEFAULT 0,
    `HasWash` TINYINT(1) NOT NULL DEFAULT 0,
    `HasValet` TINYINT(1) NOT NULL DEFAULT 0,
    `TotalFee` DECIMAL(10,2) NOT NULL DEFAULT 0,
    `IsActive` TINYINT(1) NOT NULL DEFAULT 1,
    INDEX `IX_ParkRecords_ActivePlate` (`Plate`, `IsActive`),
    INDEX `IX_ParkRecords_EntryTime` (`EntryTime`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `AppMetadata` (
    `Key` VARCHAR(100) NOT NULL PRIMARY KEY,
    `Value` VARCHAR(255) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Same default logins as DbInitializer. Demo credentials only.
INSERT IGNORE INTO `Users` (`Username`, `Password`, `Role`) VALUES
    ('admin', '123', 'Admin'),
    ('gise', '123', 'Gise');

-- The initializer creates the A1-D5 parking-space set.
INSERT IGNORE INTO `ParkSlots` (`SlotCode`, `IsOccupied`) VALUES
    ('A1', 0), ('A2', 0), ('A3', 0), ('A4', 0), ('A5', 0),
    ('B1', 0), ('B2', 0), ('B3', 0), ('B4', 0), ('B5', 0),
    ('C1', 0), ('C2', 0), ('C3', 0), ('C4', 0), ('C5', 0),
    ('D1', 0), ('D2', 0), ('D3', 0), ('D4', 0), ('D5', 0);

-- Temporary source for the same sample customers and vehicles used by
-- DbInitializer's 240 + 360 generated historical records and active examples.
CREATE TEMPORARY TABLE `_ParkFlexSeedVehicles` (
    `HistoryIndex` TINYINT NULL UNIQUE,
    `FullName` VARCHAR(120) NOT NULL,
    `Phone` VARCHAR(30) NOT NULL,
    `Plate` VARCHAR(20) NOT NULL,
    `BrandModel` VARCHAR(100) NOT NULL,
    `Color` VARCHAR(50) NOT NULL,
    `IsSubscriber` TINYINT(1) NOT NULL,
    `SubscriptionCode` VARCHAR(20) NULL,
    `HasWash` TINYINT(1) NOT NULL,
    `HasValet` TINYINT(1) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

INSERT INTO `_ParkFlexSeedVehicles`
    (`HistoryIndex`, `FullName`, `Phone`, `Plate`, `BrandModel`, `Color`,
     `IsSubscriber`, `SubscriptionCode`, `HasWash`, `HasValet`)
VALUES
    (NULL, 'Ahmet Yılmaz', '05551000001', '28 ABC 123', 'Toyota Corolla', 'Beyaz', 0, NULL, 0, 0),
    (NULL, 'Ayşe Demir', '05551000002', '28 GZ 028', 'Renault Clio', 'Gri', 1, 'AB-2001', 1, 0),
    (NULL, 'Mehmet Kaya', '05551000003', '34 PF 2026', 'Fiat Egea', 'Siyah', 0, NULL, 0, 1),
    (NULL, 'Zeynep Şahin', '05551000004', '28 AB 456', 'Honda Civic', 'Mavi', 0, NULL, 1, 0),
    (NULL, 'Mustafa Arslan', '05551000005', '61 TS 061', 'Volkswagen Polo', 'Kırmızı', 1, 'AB-2002', 0, 1),
    (NULL, 'Elif Çelik', '05551000006', '28 GF 777', 'Hyundai i20', 'Gümüş', 0, NULL, 0, 0),
    (0, 'Deniz Aydın', '05552000001', '28 DA 101', 'Toyota Corolla', 'Beyaz', 0, NULL, 0, 0),
    (1, 'Ece Yıldız', '05552000002', '28 EY 202', 'Renault Megane', 'Gri', 1, 'AB-2003', 0, 0),
    (2, 'Can Öztürk', '05552000003', '28 CO 303', 'Ford Focus', 'Mavi', 0, NULL, 1, 0),
    (3, 'Selin Koç', '05552000004', '28 SK 404', 'Fiat Egea', 'Siyah', 0, NULL, 0, 1),
    (4, 'Emre Aslan', '05552000005', '28 EA 505', 'Hyundai i20', 'Kırmızı', 1, 'AB-2004', 1, 0),
    (5, 'Derya Kurt', '05552000006', '28 DK 606', 'Honda Civic', 'Gümüş', 0, NULL, 0, 0),
    (6, 'Burak Polat', '05552000007', '28 BP 707', 'Volkswagen Golf', 'Beyaz', 0, NULL, 0, 0),
    (7, 'Seda Güneş', '05552000008', '28 SG 808', 'Dacia Duster', 'Turuncu', 1, 'AB-2005', 0, 1),
    (8, 'Okan Yalçın', '05552000009', '28 OY 909', 'Opel Astra', 'Lacivert', 0, NULL, 1, 0),
    (9, 'Buse Arı', '05552000010', '28 BA 110', 'Peugeot 208', 'Beyaz', 0, NULL, 0, 0),
    (10, 'Kaan Erdem', '05552000011', '28 KE 211', 'Skoda Octavia', 'Gri', 1, 'AB-2006', 0, 0),
    (11, 'İrem Doğan', '05552000012', '28 ID 312', 'Nissan Qashqai', 'Yeşil', 0, NULL, 0, 1),
    (12, 'Mert Çetin', '05552000013', '28 MC 413', 'Kia Sportage', 'Siyah', 0, NULL, 1, 0),
    (13, 'Aslı Kılıç', '05552000014', '28 AK 514', 'Seat Ibiza', 'Mavi', 0, NULL, 0, 0),
    (14, 'Onur Şen', '05552000015', '28 OS 615', 'BMW 1 Serisi', 'Siyah', 1, 'AB-2007', 0, 0),
    (15, 'Gizem Öz', '05552000016', '28 GO 716', 'Mercedes A Serisi', 'Gümüş', 0, NULL, 0, 1),
    (16, 'Tolga Işık', '05552000017', '28 TI 817', 'Toyota Yaris', 'Sarı', 0, NULL, 0, 0),
    (17, 'Ceren Aksoy', '05552000018', '28 CA 918', 'Citroen C3', 'Beyaz', 1, 'AB-2008', 1, 0),
    (18, 'Umut Karaca', '05552000019', '28 UK 119', 'Renault Clio', 'Kırmızı', 0, NULL, 0, 0),
    (19, 'Pınar Taş', '05552000020', '28 PT 220', 'Ford Puma', 'Gri', 0, NULL, 0, 1),
    (20, 'Eren Yavuz', '05552000021', '28 EY 321', 'Hyundai Tucson', 'Lacivert', 1, 'AB-2009', 0, 0),
    (21, 'Lale Demir', '05552000022', '28 LD 422', 'Opel Corsa', 'Turuncu', 0, NULL, 1, 0),
    (22, 'Barış Akın', '05552000023', '28 BA 523', 'Volkswagen Passat', 'Beyaz', 0, NULL, 0, 0),
    (23, 'Nihan Erol', '05552000024', '28 NE 624', 'Peugeot 3008', 'Mavi', 1, 'AB-2010', 0, 1),
    (NULL, 'Fırat Özdemir', '05553000001', '28 FO 801', 'Toyota C-HR', 'Gri', 0, NULL, 1, 0),
    (NULL, 'Melis Korkmaz', '05553000002', '28 MK 802', 'Renault Captur', 'Turuncu', 1, 'AB-2011', 0, 0),
    (NULL, 'Serkan Uçar', '05553000003', '28 SU 803', 'Ford Focus', 'Lacivert', 0, NULL, 0, 1),
    (NULL, 'Nazlı Bilgin', '05553000004', '28 NB 804', 'Hyundai Bayon', 'Beyaz', 0, NULL, 0, 0),
    (NULL, 'Kerem Toprak', '05553000005', '28 KT 805', 'Skoda Kamiq', 'Yeşil', 1, 'AB-2012', 1, 0);

INSERT IGNORE INTO `Customers` (`FullName`, `Phone`)
SELECT `FullName`, `Phone` FROM `_ParkFlexSeedVehicles`;

INSERT IGNORE INTO `Vehicles`
    (`Plate`, `BrandModel`, `Color`, `IsSubscriber`, `SubscriptionCode`, `CustomerId`)
SELECT seed.`Plate`, seed.`BrandModel`, seed.`Color`, seed.`IsSubscriber`,
       seed.`SubscriptionCode`, customer.`Id`
FROM `_ParkFlexSeedVehicles` AS seed
JOIN `Customers` AS customer ON customer.`Phone` = seed.`Phone`;

SET @ParkFlexSeedNow = NOW();

-- Six original sample records: three active and three completed.
INSERT INTO `ParkRecords`
    (`Plate`, `Phone`, `SlotCode`, `EntryTime`, `ExitTime`, `IsSubscriber`,
     `HasWash`, `HasValet`, `TotalFee`, `IsActive`)
SELECT sample.`Plate`, sample.`Phone`, sample.`SlotCode`, sample.`EntryTime`,
       sample.`ExitTime`, sample.`IsSubscriber`, sample.`HasWash`, sample.`HasValet`,
       sample.`TotalFee`, sample.`IsActive`
FROM (
    SELECT '28 ABC 123' AS `Plate`, '05551000001' AS `Phone`, 'A1' AS `SlotCode`,
           TIMESTAMPADD(MINUTE, -150, @ParkFlexSeedNow) AS `EntryTime`,
           NULL AS `ExitTime`, 0 AS `IsSubscriber`, 0 AS `HasWash`, 0 AS `HasValet`,
           0.00 AS `TotalFee`, 1 AS `IsActive`
    UNION ALL SELECT '28 GZ 028', '05551000002', 'A2',
           TIMESTAMPADD(HOUR, -1, @ParkFlexSeedNow), NULL, 1, 1, 0, 0.00, 1
    UNION ALL SELECT '34 PF 2026', '05551000003', 'B1',
           TIMESTAMPADD(MINUTE, -35, @ParkFlexSeedNow), NULL, 0, 0, 1, 0.00, 1
    UNION ALL SELECT '28 AB 456', '05551000004', 'C1',
           TIMESTAMPADD(HOUR, -4, TIMESTAMPADD(DAY, -1, @ParkFlexSeedNow)),
           TIMESTAMPADD(HOUR, -2, TIMESTAMPADD(DAY, -1, @ParkFlexSeedNow)),
           0, 1, 0, 300.00, 0
    UNION ALL SELECT '61 TS 061', '05551000005', 'C2',
           TIMESTAMPADD(HOUR, -3, TIMESTAMPADD(DAY, -2, @ParkFlexSeedNow)),
           TIMESTAMPADD(HOUR, -1, TIMESTAMPADD(DAY, -2, @ParkFlexSeedNow)),
           1, 0, 1, 200.00, 0
    UNION ALL SELECT '28 GF 777', '05551000006', 'D1',
           TIMESTAMPADD(HOUR, -5, TIMESTAMPADD(DAY, -3, @ParkFlexSeedNow)),
           TIMESTAMPADD(HOUR, -2, TIMESTAMPADD(DAY, -3, @ParkFlexSeedNow)),
           0, 0, 0, 150.00, 0
) AS sample
WHERE NOT EXISTS (
    SELECT 1 FROM `AppMetadata` WHERE `Key` = 'demo-history-v1'
);

-- The first batch generated by DbInitializer (240 completed history rows).
INSERT INTO `ParkRecords`
    (`Plate`, `Phone`, `SlotCode`, `EntryTime`, `ExitTime`, `IsSubscriber`,
     `HasWash`, `HasValet`, `TotalFee`, `IsActive`)
WITH RECURSIVE sequence_numbers (`n`) AS (
    SELECT 0
    UNION ALL SELECT `n` + 1 FROM sequence_numbers WHERE `n` < 239
),
entry_data AS (
    SELECT `n`,
           35 + MOD(`n` * 47, 205) AS `DurationMinutes`,
           TIMESTAMPADD(
               MINUTE,
               MOD(`n` * 17, 60),
               TIMESTAMPADD(
                   HOUR,
                   7 + MOD(`n` * 7, 14),
                   TIMESTAMPADD(
                       DAY,
                       -(1 + FLOOR(`n` * 364 / 239)),
                       CURRENT_DATE()
                   )
               )
           ) AS `EntryTime`
    FROM sequence_numbers
)
SELECT vehicle.`Plate`, vehicle.`Phone`,
       CONCAT(CHAR(65 + MOD(entry_data.`n`, 4)),
              1 + MOD(entry_data.`n` * 7, 5)),
       entry_data.`EntryTime`,
       TIMESTAMPADD(MINUTE, entry_data.`DurationMinutes`, entry_data.`EntryTime`),
       vehicle.`IsSubscriber`,
       IF(vehicle.`HasWash` = 1 AND MOD(entry_data.`n`, 3) <> 0, 1, 0),
       IF(vehicle.`HasValet` = 1 AND MOD(entry_data.`n`, 4) = 0, 1, 0),
       CEILING(entry_data.`DurationMinutes` / 60) * 50
           + IF(vehicle.`HasWash` = 1 AND MOD(entry_data.`n`, 3) <> 0, 200, 0)
           + IF(vehicle.`HasValet` = 1 AND MOD(entry_data.`n`, 4) = 0, 100, 0),
       0
FROM entry_data
JOIN `_ParkFlexSeedVehicles` AS vehicle
    ON vehicle.`HistoryIndex` = MOD(entry_data.`n`, 24)
WHERE NOT EXISTS (
    SELECT 1 FROM `AppMetadata` WHERE `Key` = 'demo-history-v1'
);

-- Five active examples added by the mature demo seed.
INSERT INTO `ParkRecords`
    (`Plate`, `Phone`, `SlotCode`, `EntryTime`, `ExitTime`, `IsSubscriber`,
     `HasWash`, `HasValet`, `TotalFee`, `IsActive`)
SELECT sample.`Plate`, sample.`Phone`, sample.`SlotCode`, sample.`EntryTime`,
       NULL, sample.`IsSubscriber`, sample.`HasWash`, sample.`HasValet`, 0, 1
FROM (
    SELECT '28 FO 801' AS `Plate`, '05553000001' AS `Phone`, 'A3' AS `SlotCode`,
           TIMESTAMPADD(MINUTE, -84, @ParkFlexSeedNow) AS `EntryTime`,
           0 AS `IsSubscriber`, 1 AS `HasWash`, 0 AS `HasValet`
    UNION ALL SELECT '28 MK 802', '05553000002', 'A4',
           TIMESTAMPADD(MINUTE, -48, @ParkFlexSeedNow), 1, 0, 0
    UNION ALL SELECT '28 SU 803', '05553000003', 'B2',
           TIMESTAMPADD(MINUTE, -192, @ParkFlexSeedNow), 0, 0, 1
    UNION ALL SELECT '28 NB 804', '05553000004', 'C3',
           TIMESTAMPADD(MINUTE, -22, @ParkFlexSeedNow), 0, 0, 0
    UNION ALL SELECT '28 KT 805', '05553000005', 'D2',
           TIMESTAMPADD(MINUTE, -126, @ParkFlexSeedNow), 1, 1, 0
) AS sample
WHERE NOT EXISTS (
    SELECT 1 FROM `AppMetadata` WHERE `Key` = 'demo-history-v2'
);

-- The additional 360 completed history rows from DbInitializer.
INSERT INTO `ParkRecords`
    (`Plate`, `Phone`, `SlotCode`, `EntryTime`, `ExitTime`, `IsSubscriber`,
     `HasWash`, `HasValet`, `TotalFee`, `IsActive`)
WITH RECURSIVE sequence_numbers (`n`) AS (
    SELECT 0
    UNION ALL SELECT `n` + 1 FROM sequence_numbers WHERE `n` < 359
),
entry_data AS (
    SELECT `n`,
           35 + MOD(`n` * 47, 205) AS `DurationMinutes`,
           TIMESTAMPADD(
               MINUTE,
               MOD(`n` * 17, 60),
               TIMESTAMPADD(
                   HOUR,
                   7 + MOD(`n` * 7, 14),
                   TIMESTAMPADD(
                       DAY,
                       -(1 + FLOOR(`n` * 364 / 359)),
                       CURRENT_DATE()
                   )
               )
           ) AS `EntryTime`
    FROM sequence_numbers
)
SELECT vehicle.`Plate`, vehicle.`Phone`,
       CONCAT(CHAR(65 + MOD(entry_data.`n`, 4)),
              1 + MOD(entry_data.`n` * 7, 5)),
       entry_data.`EntryTime`,
       TIMESTAMPADD(MINUTE, entry_data.`DurationMinutes`, entry_data.`EntryTime`),
       vehicle.`IsSubscriber`,
       IF(vehicle.`HasWash` = 1 AND MOD(entry_data.`n`, 3) <> 0, 1, 0),
       IF(vehicle.`HasValet` = 1 AND MOD(entry_data.`n`, 4) = 0, 1, 0),
       CEILING(entry_data.`DurationMinutes` / 60) * 50
           + IF(vehicle.`HasWash` = 1 AND MOD(entry_data.`n`, 3) <> 0, 200, 0)
           + IF(vehicle.`HasValet` = 1 AND MOD(entry_data.`n`, 4) = 0, 100, 0),
       0
FROM entry_data
JOIN `_ParkFlexSeedVehicles` AS vehicle
    ON vehicle.`HistoryIndex` = MOD(entry_data.`n`, 24)
WHERE NOT EXISTS (
    SELECT 1 FROM `AppMetadata` WHERE `Key` = 'demo-history-v2'
);

-- Keep the slot occupancy consistent with the eight active sample records.
UPDATE `ParkSlots`
SET `IsOccupied` = 1
WHERE `SlotCode` IN ('A1', 'A2', 'B1', 'A3', 'A4', 'B2', 'C3', 'D2')
  AND NOT EXISTS (
      SELECT 1 FROM `AppMetadata` WHERE `Key` = 'demo-history-v3'
  );

-- Prevent the application initializer from adding the same demo data again.
INSERT IGNORE INTO `AppMetadata` (`Key`, `Value`) VALUES
    ('demo-history-v1', 'seeded'),
    ('demo-history-v2', 'seeded'),
    ('demo-history-v3', 'seeded');

DROP TEMPORARY TABLE `_ParkFlexSeedVehicles`;
