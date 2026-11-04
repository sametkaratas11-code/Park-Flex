# ParkFlex - Akıllı Otopark ve Gişe Otomasyonu

.NET 8 ve Avalonia ile macOS ve Windows'ta çalışabilen masaüstü uygulaması. Veri erişimi yalnızca MySQL Connector/NET (`MySql.Data`) ve parametreli ADO.NET SQL sorguları ile yapılır; ORM kullanılmaz.

## Gereksinimler

- .NET 8 SDK
- MySQL Server 8.0 (yerel veya erişilebilir sunucu)
- macOS 12+ veya Windows 10/11
- Visual Studio 2022 (Windows) veya VS Code ve C# eklentisi

Arayüz Avalonia'ya taşındığından uygulama macOS üzerinde yerel olarak çalışabilir. Aynı kaynak kod Windows'ta Visual Studio 2022 ile de açılıp çalıştırılabilir.

## Kurulum ve çalıştırma

1. .NET 8 SDK'yı yükleyin. Mac'te MySQL kullanacaksanız MySQL Server'ı da yükleyip başlatın. Homebrew ile:

   ```sh
   brew install mysql
   brew services start mysql
   ```

2. MySQL bağlantı bilgilerini gerekirse `PARKFLEX_CONNECTION_STRING` ortam değişkenine verin. Varsayılan bağlantı:
   `Server=localhost;Port=3306;Database=parkflex_db;Uid=root;Pwd=;SslMode=None;ConnectionTimeout=5;`
   MySQL kullanıcı/parolanız farklıysa örneğin terminal oturumunda:

   ```sh
   export PARKFLEX_CONNECTION_STRING='Server=localhost;Port=3306;Database=parkflex_db;Uid=root;Pwd=MYSQL_PAROLANIZ;SslMode=None;ConnectionTimeout=5;'
   ```

3. Terminalde proje klasöründe şu komutları çalıştırın:

   ```sh
   dotnet restore
   dotnet run
   ```

Windows'ta Visual Studio ile `ParkFlex.csproj` dosyasını açıp F5'e basarak da çalıştırabilirsiniz.

İlk açılışta `parkflex_db` veritabanı, tablolar, A1-D5 (20 adet) park yeri ve varsayılan kullanıcılar otomatik oluşturulur. Demo görünümü için veritabanında 600 tamamlanmış park işlemi (yaklaşık son 12 aya dağıtılmış) ve 8 aktif araç hedeflenir. Yeni boş veritabanında bu örnekler ilk kurulumda eklenir; önceki demo verisi bulunan kurulumlarda eksik kayıtlar bir defa tamamlanır. Mevcut geçmiş 600 veya fazlaysa eski kayıtların üstüne ekleme yapılmaz; aktif araç sayısı 8'e kadar tamamlanır (boş park yeri sayısı ile sınırlı). Ciro raporu toplam ciroyu, aylık ciro/işlem geçmişini ve aktif araç sayısını gösterir. Bu kayıtlar demo amacıyla üretilmiş örnek verilerdir; gerçek işletme geçmişi değildir. Otomatik demo paketi, örnek geçmiş işareti bulunmayan dolu veritabanına da örnek kayıt ekleyebilir. Tekrar açılışlarda çoğalmaz. MySQL erişilemezse uygulama çökmez; ana menüde bağlantı hatası görünür ve veritabanı işlemleri kullanılamaz.

## Demo hesapları ve roller

| Kullanıcı adı | Parola | Rol |
|---|---|---|
| `admin` | `123` | Tüm sayfalar |
| `gise` | `123` | Park haritası, araç girişi/çıkışı ve geçmiş |

Bu hesaplar yalnızca ders/demo kullanımı içindir. Gerçek kullanım öncesinde parolalar ve parola saklama yöntemi güvenli bir tasarımla değiştirilmelidir.

## Ücret kuralı

Park ücreti başlayan her saat için ₺50, minimum ücret bir saattir. Yıkama ₺200 ve vale ₺100 eklenir. Abonelik bilgisi kaydedilir fakat özel bir indirim kuralı istenmediğinden fiyatı değiştirmez. Saatlik ücret ve ek hizmet ücretleri `Services/ParkService.cs` içindeki sabitlerden düzenlenebilir.

Park haritasında dolu bir yere tıklayınca araç, müşteri, giriş zamanı ve ek hizmet bilgileri görünür. Bilgilerin altındaki çıkış butonu, seçilen plaka ile çıkış sayfasını açar ve aktif kaydı/ücreti otomatik sorgular. Tahsilat tamamlanınca uygulama ilgili plaka aranmış Park Geçmişi sayfasına geçer; araç/renk, müşteri, telefon, park yeri, giriş-çıkış saatleri, park süresi, abonelik, ek hizmetler, tahsilat ve durum birlikte listelenir. Boş yere tıklayınca araç giriş sayfası seçilen park yeriyle açılır; giriş kaydı bu yeri kullanır ve yer işlem sırasında dolmuşsa kayıt reddedilir.
