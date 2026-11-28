# Antigravity'ye verilecek

İş bölümü: **Claude** `AltGec.Core` + `AltGec.Tests` + `CONTRACT.md` + `AltGec.sln` kısmını yazdı (derlenmemiş halde!). **Antigravity** `AltGec.App` (WPF/Win32), arayüze özel testler, README ve MANUEL-TEST kısmını yapar.

Antigravity'yi bu klasörde aç (`Desktop\Dev\alt-gec`). Önce `kur.bat`'ı bir kez çalıştır. Sonra aşağıdakini tek mesaj olarak yapıştır.

```
Bu proje iki kişi tarafından yapılıyor: Claude çekirdeği (AltGec.Core, AltGec.Tests, CONTRACT.md, AltGec.sln) yazdı, sen arayüzü (AltGec.App) yapacaksın. Önce docs/SPEC.md ve CONTRACT.md dosyalarını baştan sona oku; SPEC.md ürün şartnamesi, CONTRACT.md çekirdeğin API'si. Önkoşulu kontrol et (`dotnet --list-sdks`, .NET 8 yoksa dur ve söyle).

Adım 0: Claude'un yazdığı çekirdek HİÇ derlenmedi (o ortamda .NET yoktu). `dotnet build` ve `dotnet test` çalıştır. Hata çıkarsa Core/Tests içinde en küçük düzeltmeyi yap ve neyi düzelttiğini bana raporla. Testi sırf geçsin diye gevşetme; test yanlışsa nedenini yaz. Bu bitmeden arayüze başlama.

Sonra AltGec.App projesini (WPF, net8.0-windows, Core'a ProjectReference) oluşturup çözüme ekle (`dotnet sln add`; sln bozuksa `dotnet new sln` ile yeniden kurup projeleri ekle). Core'a WPF/Win32 bağımlılığı EKLEME. Çekirdekte olan mantığı (süzme, MRU, arama, oturum, ızgara, klavye durum makinesi, ayarlar) arayüzde yeniden yazma, çekirdeği kullan. Yeni çekirdek ihtiyacı çıkarsa Core'a ekle ve CONTRACT.md'yi güncelle.

docs/PLAN.md içinde kilometre taşları: (1) çekirdek derleniyor ve testler geçiyor; (2) pencere listesi (EnumWindows, DWM cloaked, işlem adı, simge, monitör) + MRU (EVENT_SYSTEM_FOREGROUND) + geçiş penceresi iskeleti (tepsiden elle açılır, kartlar, DWM önizleme, ızgara, klavye/fare gezinme, etkinleştirme); (3) klavye kancası + SwitcherInputMachine ile gerçek Alt+Tab devralma (Open/Next/Previous/Commit/Cancel, menü bastırma, kanca güvenliği, takılı kalma koruması, tam ekranda devre dışı, oturum kilidi); (4) arama, Delete ile kapatma (WM_CLOSE), Alt+` aynı uygulama kipi, ayarlar penceresi, Windows ile başlat, `--guvenli`; (5) arayüze özel testler, ölçümler (SPEC'teki), cilalama, README.md, docs/MANUEL-TEST.md. Her kilometre taşı bitince build+test çalıştır, geçince Türkçe commit at (sadece kendi değiştirdiğin dosyalar), bana kısa rapor ver (ne çalışıyor, neyi elle denemeliyim) ve geri bildirim bekle. Uygulamayı gerçekten çalıştırıp kendin dene; kanca ve odak sorunlarını kendin yakala ve düzelt.

ÖNEMLİ güvenlik: klavye kancası bilgisayarı kullanılmaz hale getirebilir. Kanca içinde her istisnayı yut ve tuşu geçir; Alt/Shift/Ctrl/Win tuşlarını asla yutma; `--guvenli` kipi ve tepsiden "devral" aç/kapa olmadan kancayı devreye alma; çıkışta kancayı kesin kaldır. Kullanıcının gerçek pencerelerine testlerde dokunma, yalnız kendi yardımcı pencerelerini kullan.

Kısıtlar: proje klasörü dışına dokunma, push etme, yönetici izni isteme, ağ/telemetri ekleme, pencere başlıklarını diske/günlüğe yazma, işlem sonlandırma (yalnız WM_CLOSE), başka uygulamanın adını/kodunu/görselini kopyalama.
```

Her taştan sonra uygulamayı dene; bozuk/çirkin yerleri Antigravity'ye veya bu sohbete (Claude'a) yaz.
