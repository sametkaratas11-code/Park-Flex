using MySql.Data.MySqlClient;
using ParkFlex.Data;

namespace ParkFlex.Services;

public sealed class DeleteService
{
    public void DeleteCompletedParkRecord(int recordId)
    {
        using var connection = Database.GetConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();

        try
        {
            // Satırı kilitleyerek eşzamanlı çıkış işlemi sırasında aktif kaydın silinmesini önler.
            bool isActive;
            using (var select = new MySqlCommand(
                       "SELECT IsActive FROM ParkRecords WHERE Id = @id FOR UPDATE;",
                       connection,
                       transaction))
            {
                select.Parameters.AddWithValue("@id", recordId);
                var result = select.ExecuteScalar();
                if (result is null || result == DBNull.Value)
                {
                    throw new InvalidOperationException("Silinecek park kaydı bulunamadı.");
                }

                isActive = Convert.ToBoolean(result);
            }

            if (isActive)
            {
                throw new InvalidOperationException(
                    "Aktif park kaydı silinemez. Aracı önce çıkış/tahsilat işlemiyle tamamlayın.");
            }

            // Yalnızca tamamlanmış park geçmişini siler; müşteri ve araç kayıtlarına dokunmaz.
            using (var delete = new MySqlCommand(
                       "DELETE FROM ParkRecords WHERE Id = @id AND IsActive = 0;",
                       connection,
                       transaction))
            {
                delete.Parameters.AddWithValue("@id", recordId);
                if (delete.ExecuteNonQuery() != 1)
                {
                    throw new InvalidOperationException("Park kaydı silinemedi.");
                }
            }

            transaction.Commit();
        }
        catch
        {
            // Silme tamamlanmazsa değişiklikleri geri alır ve hatayı çağırana iletir.
            transaction.Rollback();
            throw;
        }
    }
}
