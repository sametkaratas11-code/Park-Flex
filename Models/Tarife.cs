using MySql.Data.MySqlClient;

namespace ParkFlex.Models
{
    internal class Tarife
    {
        /**
         * id INT PRIMARY KEY AUTO_INCREMENT,
         * arac_tipi VARCHAR(30) NOT NULL UNIQUE,
         * saat_ucreti DECIMAL(10,2) NOT NULL DEFAULT 0.00
         */
        public int Id { get; set; }
        public string AracTipi { get; set; } = "";
        public decimal SaatUcreti { get; set; } = 0.00m;

        public string OzetBilgi => $"{AracTipi} ({SaatUcreti:0.00} TL/saat)";

        public void Fill(MySqlDataReader reader)
        {
            Id = reader.GetInt32("id");
            AracTipi = reader.GetString("arac_tipi");
            SaatUcreti = reader.GetDecimal("saat_ucreti");
        }
    }
}
