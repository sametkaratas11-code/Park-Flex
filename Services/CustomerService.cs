using System.Data;
using MySql.Data.MySqlClient;
using ParkFlex.Data;
using ParkFlex.Models;

namespace ParkFlex.Services;

public sealed class CustomerService
{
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
        Database.ExecuteNonQuery("DELETE FROM Customers WHERE Id = @id;", new MySqlParameter("@id", id));
    }

    public DataTable SearchVehicles(string searchText = "")
    {
        return Database.ExecuteQuery(
            """
            SELECT v.Id, v.Plate, v.BrandModel, v.Color, v.IsSubscriber,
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

        if (vehicle.Id == 0)
        {
            Database.ExecuteNonQuery(
                """
                INSERT INTO Vehicles (Plate, BrandModel, Color, IsSubscriber, CustomerId)
                VALUES (@plate, @brandModel, @color, @subscriber, @customerId);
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
                IsSubscriber = @subscriber, CustomerId = @customerId
            WHERE Id = @id;
            """,
            parameters.ToArray());
        return vehicle.Id;
    }

    public void DeleteVehicle(int id)
    {
        Database.ExecuteNonQuery("DELETE FROM Vehicles WHERE Id = @id;", new MySqlParameter("@id", id));
    }

    private static MySqlParameter[] VehicleParameters(Vehicle vehicle) =>
    [
        new("@plate", vehicle.Plate.Trim().ToUpperInvariant()),
        new("@brandModel", vehicle.BrandModel.Trim()),
        new("@color", vehicle.Color.Trim()),
        new("@subscriber", vehicle.IsSubscriber),
        new("@customerId", vehicle.CustomerId.HasValue ? vehicle.CustomerId.Value : DBNull.Value)
    ];
}
