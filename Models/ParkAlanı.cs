using MySql.Data.MySqlClient;

namespace ParkFlex.Models
{
    internal class ParkAlani
    {
        /**
         * id INT PRIMARY KEY AUTO_INCREMENT,
         * alan_kodu VARCHAR(20) NOT NULL UNIQUE,
         * kat_bilgisi VARCHAR(30) NOT NULL,
         * musait_mi TINYINT(1) NOT NULL DEFAULT 1
         */
        public int Id { get; set; }
        public string AlanKodu { get; set; } = "";
        public string KatBilgisi { get; set; } = "";
        public bool MusaitMi { get; set; } = true;

        public string DurumMetni => MusaitMi ? "Müsait" : "Dolu";
        public string AlanOzeti => $"{AlanKodu} - {KatBilgisi} ({DurumMetni})";

        public void Fill(MySqlDataReader reader)
        {
            Id = reader.GetInt32("id");
            AlanKodu = reader.GetString("alan_kodu");
            KatBilgisi = reader.GetString("kat_bilgisi");
            MusaitMi = reader.GetBoolean("musait_mi");
        }
    }
}
