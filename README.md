# ParkFlex

.NET 8.0, Avalonia UI ve MySQL kullanılarak geliştirilmiş otopark takip ve yönetim uygulamasıdır. Park alanlarının doluluk durumunu takip etmeyi, kayıt oluşturup yönetmeyi ve silmeyi amaçlar.

## Özellikler
- Park alanlarını ve park kayıtlarını takip etme
- Kayıt silme akışı (`DeleteService`)
- `Database/schema.sql` ile veritabanı ve örnek verilerin hazır oluşturulması

## Kurulum ve Çalıştırma
1. `Database/schema.sql` dosyasının içeriğini MySQL / phpMyAdmin SQL ekranına yapıştırıp çalıştırın (`parkflex_db` veritabanını ve tabloları oluşturur).
2. `ParkFlex.csproj` dosyasını Visual Studio'da açıp çalıştırın (varsayılan bağlantı `root` kullanıcı adı ve boş şifre kullanır; farklıysa `PARKFLEX_CONNECTION_STRING` ortam değişkenini ayarlayın).
