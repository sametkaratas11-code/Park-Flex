using System.Text.RegularExpressions;

namespace ParkFlex.Validation;

// Form ve servis katmanlarının paylaştığı biçim denetimi ve normalleştirme kuralları.
public static class ParkFlexValidator
{
    // Türkiye il kodu, plaka harfleri ve sonundaki rakam grubunu denetler.
    private static readonly Regex PlatePattern = new(
        @"^(0[1-9]|[1-7][0-9]|8[01])[A-Z]{1,3}[0-9]{2,4}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    // Ulusal 0'lı veya +90/90 önekli cep ve sabit hat numaralarını kabul eder.
    private static readonly Regex PhonePattern = new(
        @"^(?:0(?:5[0-9]{9}|[2-4][0-9]{9})|\+?90(?:5[0-9]{9}|[2-4][0-9]{9}))$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    // Yeni kısa AB kodlarını ve eski PF kodlarını birlikte kabul ederek mevcut kayıtları korur.
    private static readonly Regex SubscriptionCodePattern = new(
        @"^(?:AB-[0-9]{4,17}|PF-[A-Z0-9]{8})$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    // Plaka boşluklarını kaldırıp büyük harfe çevirerek biçim kontrolü yapar.
    public static bool IsPlateValid(string? plate) =>
        PlatePattern.IsMatch((plate ?? string.Empty).Replace(" ", string.Empty).ToUpperInvariant());

    // Telefonu yalnızca biçim kontrolü öncesinde boşluk ve tirelerden arındırır.
    public static bool IsPhoneValid(string? phone) =>
        PhonePattern.IsMatch(RemovePhoneSeparators(phone));

    // En az iki sözcük ister; ad içindeki Türkçe harf ve yaygın ayraçlara izin verir.
    public static bool IsFullNameValid(string? fullName)
    {
        var value = (fullName ?? string.Empty).Trim();
        var words = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Length >= 2 &&
               words.All(word => word.Any(char.IsLetter)) &&
               value.All(character =>
                   char.IsLetter(character) ||
                   char.IsWhiteSpace(character) ||
                   character is '-' or '\'' or '’' or '.');
    }

    // Abone kodunu standart biçime getirip kısa ve eski kod desenlerine göre doğrular.
    public static bool IsSubscriptionCodeValid(string? code) =>
        SubscriptionCodePattern.IsMatch(NormalizeSubscriptionCode(code));

    // +90 ve 90 biçimlerini veritabanında kullanılan yerel 0'lı biçime dönüştürür.
    public static string NormalizePhoneNumber(string? phone)
    {
        var value = RemovePhoneSeparators(phone);
        if (value.StartsWith("+90", StringComparison.Ordinal))
        {
            return $"0{value[3..]}";
        }

        if (value.StartsWith("90", StringComparison.Ordinal))
        {
            return $"0{value[2..]}";
        }

        return value;
    }

    // Kod karşılaştırmalarının büyük/küçük harf farkından etkilenmesini önler.
    public static string NormalizeSubscriptionCode(string? code) =>
        (code ?? string.Empty).Trim().ToUpperInvariant();

    private static string RemovePhoneSeparators(string? phone) =>
        Regex.Replace(phone ?? string.Empty, @"[\s-]", string.Empty);
}
