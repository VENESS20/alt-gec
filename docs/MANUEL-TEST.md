# Geçiver Manuel Test Senaryoları Rehberi

Bu belge, Geçiver uygulamasının tüm özelliklerini adım adım doğrulamak için hazırlanmış test senaryolarını içerir.

---

### Test Senaryosu 1: İlk Başlatma ve Sistem Tepsisi
- **Amaç:** Uygulamanın sorunsuz açıldığını ve tepsi simgesinin çalıştığını doğrulamak.
- **Adımlar:**
  1. Terminalden `dotnet run --project Geciver.App` komutu ile uygulamayı başlatın.
  2. Windows görev çubuğu sağ altındaki sistem tepsisine bakın.
  3. Mavi daire içinde pencere simgeli **Geçiver** simgesini görün.
  4. Simgeye sağ tıklayın; "Geçişi Aç", "Ayarlar..." ve "Çıkış" menülerini kontrol edin.
- **Beklenen Sonuç:** Uygulama pencere açmadan sessizce arka planda başlar ve tepsi menüsü eksiksiz görünür.

---

### Test Senaryosu 2: Temel Alt+Tab Geçişi ve MRU Sırası
- **Amaç:** Klasik Alt+Tab tuş kombinasyonunun devralındığını ve son kullanılan pencerelerin doğru sırada geldiğini test etmek.
- **Adımlar:**
  1. Masaüstünde 3 farklı uygulama açın (örneğin Not Defteri, Dosya Gezgini, Terminal).
  2. Sırasıyla Not Defteri'ne, sonra Dosya Gezgini'ne odaklanın.
  3. Klavyede **Alt** tuşuna basılı tutun ve **Tab** tuşuna bir kez basın.
- **Beklenen Sonuç:**
  - Geçiver geçiş penceresi ekranın ortasında açılır.
  - İlk seçili kart 2. sırada yer alan Not Defteri olur (bir önceki kullanılan pencere).
  - Alt tuşu bırakıldığında Not Defteri öne gelir.

---

### Test Senaryosu 3: Shift+Tab ve 2 Boyutlu Yön Tuşları
- **Amaç:** Geriye doğru gezinme ve satırlar arası geçişi doğrulamak.
- **Adımlar:**
  1. Alt+Tab ile geçiş penceresini açın.
  2. Alt basılıyken **Shift + Tab** tuşuna basın.
  3. Alt basılıyken **Sağ Ok**, **Sol Ok**, **Aşağı Ok**, **Yukarı Ok** tuşlarını kullanın.
- **Beklenen Sonuç:**
  - Shift+Tab son karta atlar.
  - Aşağı/Yukarı ok tuşları ızgarada alt ve üst satırlara geçer; kenarları aşınca karşı kenardan sarar.

---

### Test Senaryosu 4: Canlı Yazarak Arama (Type-to-Search)
- **Amaç:** Arama kutusunun harf yazıldığında görünmesini ve Türkçe karakterleri doğru eşleştirmesini doğrulamak.
- **Adımlar:**
  1. Alt+Tab ile geçiş penceresini açın.
  2. Alt basılıyken klavyeden "not" yazın.
  3. Üstte arama kutusunun "🔍 not" yazdığını ve yalnızca Not Defteri'nin kaldığını görün.
  4. Klavyeden Türkçe karakterler deneyin (örneğin "ş", "ı", "i").
  5. Eşleşmeyen anlamsız bir metin yazın ("zzzx").
- **Beklenen Sonuç:**
  - Arama kutusu anında belirir, kartlar canlı filtrelenir.
  - Eşleşme yoksa "Eşleşen pencere bulunamadı" bilgi mesajı gösterilir.
  - **Backspace** ile harfler silindikçe pencereler geri gelir.
  - **Esc** basıldığında önce arama metni temizlenir.

---

### Test Senaryosu 5: Delete Tuşu ile Nazik Kapatma
- **Amaç:** Pencerelerin zorla öldürülmeden `WM_CLOSE` ile kapatıldığını doğrulamak.
- **Adımlar:**
  1. Not Defteri'nde kaydedilmemiş bir metin yazın.
  2. Alt+Tab ile Geçiver'i açın ve Not Defteri kartını seçin.
  3. Klavyeden **Delete** tuşuna basın.
- **Beklenen Sonuç:**
  - Not Defteri işlem olarak aniden sonlandırılmaz; ekrana "Kaydetmek istiyor musunuz?" onay iletişim kutusu gelir.
  - Pencere Geçiver listesinden anında çıkarılır.

---

### Test Senaryosu 6: Fare ile Etkileşim ve Orta Tuşla Kapatma
- **Amaç:** Farenin kartlar üzerinde gezinme, sol tıkla seçme ve orta tıkla kapatma işlevlerini test etmek.
- **Adımlar:**
  1. Geçiver penceresini açın.
  2. Fare imlecini kartların üzerinde gezdirin (hover).
  3. Bir kartın üzerine farenin sol tuşuyla tıklayın.
  4. Tekrar açıp bir kartın üzerine farenin **orta tuşuyla** (tekerlek) tıklayın veya sağdaki **✕** butonuna basın.
- **Beklenen Sonuç:**
  - Fare üzerine geldikçe kart seçimi mavi çerçeveyle güncellenir.
  - Sol tık pencereyi öne getirir ve geçişi kapatır.
  - Orta tık pencereyi nazikçe kapatır.

---

### Test Senaryosu 7: Alt + ` Aynı Uygulama Kipi
- **Amaç:** Aynı işlemin pencereleri arasında geçiş yapabilmeyi test etmek.
- **Adımlar:**
  1. 2 veya 3 adet ayrı Dosya Gezgini penceresi açın.
  2. Dosya Gezgini öndeyken **Alt + `** (1'in solundaki tuş) tuşlayın.
- **Beklenen Sonuç:**
  - Geçiver penceresinde yalnızca Dosya Gezgini pencereleri listelenir; diğer açık uygulamalar filtrelenir.

---

### Test Senaryosu 8: Tam Ekran Uygulama / Oyun Koruması
- **Amaç:** Tam ekranda çalışan uygulamalarda Geçiver'in sistemi engellemediğini test etmek.
- **Adımlar:**
  1. Bir YouTube videosunu veya tarayıcıyı tam ekrana alın (F11).
  2. Alt+Tab tuşlayın.
- **Beklenen Sonuç:**
  - `DisableWhenFullscreen` ayarı devrede olduğundan Geçiver açılmaz; Windows'un kendi geçiş mekanizması devreye girer.

---

### Test Senaryosu 9: Oturum Kilidi ve Hareketsizlik Zaman Aşımı
- **Amaç:** Pencerenin takılı kalmasını önleyen güvenlik mekanizmalarını test etmek.
- **Adımlar:**
  1. Alt+Tab ile geçişi açın ve klavyeden hiçbir tuşa basmadan **Win + L** ile bilgisayarı kilitleyin.
  2. Oturumu tekrar açın.
- **Beklenen Sonuç:**
  - Oturum kilitlendiğinde Geçiver kendini hemen kapatır ve klavye durumunu sıfırlar; kilit ekranında veya açılışta tuş takılması yaşanmaz.

---

### Test Senaryosu 10: Güvenli Kip (`--guvenli`)
- **Amaç:** Klavye kancasının hiç kurulmadığı güvenli modu test etmek.
- **Adımlar:**
  1. Uygulamayı `dotnet run --project Geciver.App -- --guvenli` ile başlatın.
  2. Klavyeden Alt+Tab yapın.
- **Beklenen Sonuç:**
  - Klavye kancası kurulmaz; Windows'un varsayılan Alt+Tab'ı çalışır.
  - Tepsideki simgeden "Geçişi Aç" denildiğinde pencere normal şekilde açılır.

---

### Test Senaryosu 11: Ayarlar Penceresi ve Windows ile Başlatma
- **Amaç:** Ayarların `%AppData%\Geciver\settings.json` dosyasına kaydedildiğini ve kayıt defteri başlangıç kaydını test etmek.
- **Adımlar:**
  1. Tepsi simgesine sağ tıklayıp "Ayarlar..." seçeneğine tıklayın.
  2. "Windows açılışında otomatik başlat" kutusunu işaretleyin.
  3. Dışlanan uygulamalara "calc" yazıp "Ekle" deyin.
  4. "Kaydet" butonuna basın.
  5. `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` altında `Geciver` kaydının oluştuğunu kontrol edin.
- **Beklenen Sonuç:** Ayarlar sorunsuz kaydedilir ve geçerli olur.

---

### Test Senaryosu 12: Tek Kopya (Single Instance) ve Çıkış
- **Amaç:** Aynı anda birden fazla uygulamanın açılmasını engellemeyi ve temiz kapanışı test etmek.
- **Adımlar:**
  1. Uygulama çalışırken ikinci bir terminal açıp tekrar `dotnet run --project Geciver.App` çalıştırın.
  2. Ekrana gelen bilgi mesajını onaylayın.
  3. Tepsi simgesine sağ tıklayıp "Çıkış" seçeneğini seçin.
- **Beklenen Sonuç:**
  - İkinci kopya açılmaz ve kullanıcıyı uyarır.
  - "Çıkış" seçildiğinde tepsi simgesi ve kancalar kaldırılır, uygulama tamamen kapanır.
