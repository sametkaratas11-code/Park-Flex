using System;
using MySql.Data.MySqlClient;

namespace ParkFlex.Models
{
    internal class OtoparkKaydi
    {
        /**
         * id INT PRIMARY KEY AUTO_INCREMENT,
         * plaka VARCHAR(20) NOT NULL,
         * park_alani_id INT NOT NULL,
         * tarife_id INT NOT NULL,
         * giris_zamani DATETIME NOT NULL,
         * cikis_zamani DATETIME NULL,
         * odenen_tutar DECIMAL(10,2) NULL,
         * aktif_mi TINYINT(1) NOT NULL DEFAULT 1
         */
        public int Id { get; set; }
        public string Plaka { get; set; } = "";
        public int ParkAlaniId { get; set; }
        public int TarifeId { get; set; }
        public DateTime GirisZamani { get; set; } = DateTime.MinValue;
        public DateTime? CikisZamani { get; set; }
        public decimal? OdenenTutar { get; set; }
        public bool AktifMi { get; set; } = true;

        public string DurumMetni => AktifMi ? "İçeride" : "Çıkış Yaptı";

        public void Fill(MySqlDataReader reader)
        {
            Id = reader.GetInt32("id");
            Plaka = reader.GetString("plaka");
            ParkAlaniId = reader.GetInt32("park_alani_id");
            TarifeId = reader.GetInt32("tarife_id");
            GirisZamani = reader.GetDateTime("giris_zamani");
            CikisZamani = reader["cikis_zamani"] == DBNull.Value ? null : reader.GetDateTime("cikis_zamani");
            OdenenTutar = reader["odenen_tutar"] == DBNull.Value ? null : reader.GetDecimal("odenen_tutar");
            AktifMi = reader.GetBoolean("aktif_mi");
        }
    }
}
