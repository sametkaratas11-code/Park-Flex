namespace ParkFlex.Models;

// Oturum açan kullanıcıyı ve uygulamadaki rolünü temsil eder.
public sealed class User
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string Role { get; set; } = "Gise";

    // Rol karşılaştırması büyük/küçük harften bağımsız olarak yönetici yetkisini belirler.
    public bool IsAdmin => string.Equals(Role, "Admin", StringComparison.OrdinalIgnoreCase);
}
