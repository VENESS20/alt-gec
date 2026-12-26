# AltGeç

Windows için canlı önizlemeli, yazarak aranabilen Alt+Tab değiştirici. C#, .NET 8 ve WPF ile yazıldı; arayüzü Türkçedir.

*A fast Alt+Tab replacement for Windows with live previews and type-to-search. The interface is in Turkish.*

## Özellikler

- **Canlı önizleme:** pencerelerin o anki görüntüsü Windows'un kendi DWM küçük resimleriyle gösterilir.
- **Yazarak arama:** Alt basılıyken yazmaya başla, liste başlığa ve uygulama adına göre süzülür. `İ/ı`, `ş`, `ğ` gibi harfleri ayırt etmez.
- **Son kullanılan önce:** pencereler kullanım sırasına göre dizilir.
- **Aynı uygulama kipi:** yalnız öndeki uygulamanın pencereleri arasında gezinir.
- **Kibar kapatma:** seçili pencereye normal kapatma isteği gönderir, işlemi zorla sonlandırmaz.
- **Tam ekran koruması:** öndeki uygulama tam ekransa Windows'un kendi Alt+Tab'ı çalışır (ayarlardan kapatılabilir).
- **Çoklu monitör, koyu/açık tema, gizlenecek uygulamalar listesi, Windows ile başlatma.**

## Kısayollar

| Kısayol | İşlev |
|---|---|
| `Alt + Tab` / `Alt + Shift + Tab` | Geçişi açar, ileri / geri gider |
| `Alt` + 1'in solundaki tuş | Yalnız öndeki uygulamanın pencereleri |
| Yön tuşları | Izgarada gezinme |
| Alt'ı bırakmak, `Enter` veya sol tık | Seçili pencereye geçer |
| `Delete` veya orta tık | Pencereyi kapatır |
| Harf, rakam, boşluk | Arama |
| `Backspace` | Aramadan son karakteri siler |
| `Esc` | Aramayı temizler, arama yoksa vazgeçer |

## Kurulum

Windows 10 (1809+) veya Windows 11 ve [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) gerekir.

```powershell
git clone https://github.com/VENESS20/alt-gec.git
cd alt-gec
dotnet build AltGec.App -c Release
.\AltGec.App\bin\Release\net8.0-windows\AltGec.App.exe
```

Uygulama sistem tepsisinde çalışır; ayarlar ve çıkış simgenin sağ tık menüsündedir.

Klavye kancası olmadan denemek için `AltGec.App.exe --guvenli` ile başlat. Bu kipte Alt+Tab'a dokunulmaz, geçiş tepsiden açılır.

## Gizlilik ve güvenlik

- Ağ isteği ve telemetri yoktur.
- Alt+Tab'ı devralabilmek için düşük seviyeli bir klavye kancası kurar. Tuşlar kaydedilmez; pencere başlıkları ve aramalar diske yazılmaz.
- `Alt`, `Shift`, `Ctrl` ve `Win` tuşları hiçbir zaman yutulmaz.
- Yönetici yetkisi istemez. Ayarlar `%AppData%\AltGec\settings.json` dosyasındadır.

## Bilinen sınırlar

- Yönetici olarak çalışan bir pencere öndeyken Windows, AltGeç'e tuşları iletmez; o sırada sistemin kendi Alt+Tab'ı çalışır.
- Microsoft Store (UWP) uygulamaları tek bir ortak işlem altında görünür; aynı uygulama kipi ve gizleme listesi hepsine birden uygulanır.
- Askıya alınmış Store uygulamalarında önizleme boş kalabilir.

## Geliştirme

```powershell
dotnet test
```

| Klasör | İçerik |
|---|---|
| `AltGec.Core` | Windows'tan bağımsız mantık: tuş durum makinesi, arama, sıralama, ızgara, ayarlar |
| `AltGec.App` | WPF arayüzü, Win32/DWM çağrıları, klavye kancası, tepsi |
| `AltGec.Tests` | xUnit testleri |

Ayrıntılar: [çekirdek sözleşmesi](docs/CEKIRDEK.md), [şartname](docs/SPEC.md), [elle test listesi](docs/MANUEL-TEST.md).

## Lisans

[MIT](LICENSE)
