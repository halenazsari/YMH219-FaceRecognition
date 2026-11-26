# YMH219 - OpenCV ile Yüz Algılama ve Tanıma

Nesne Tabanlı Programlama (YMH 219) dersi ek uygulama ödevi. OpenCvSharp4 kütüphanesiyle
kameradan veya resim dosyasından görüntü alan, yüz bölgelerini dikdörtgenle işaretleyen ve
öğrencinin oluşturduğu küçük yerel örnek kümesiyle temel bir yüz tanıma gösterimi yapan
Windows Forms uygulamasıdır.

> **Kapsam ve güvenlik sınırı:** Uygulama yalnızca ders kapsamında, yerel ve gönüllü örneklerle
> kullanılmak içindir. Görüntüler hiçbir yere gönderilmez; örnekler yalnızca bilgisayardaki
> `FaceData/` klasöründe tutulur ve `.gitignore` ile depoya yüklenmez.

## Kullanılan Teknolojiler / NuGet Paketleri

- C# / .NET 8 (`net8.0-windows`, x64), Windows Forms
- [`OpenCvSharp4`](https://www.nuget.org/packages/OpenCvSharp4) 4.10: OpenCV'nin .NET sarmalayıcısı
- [`OpenCvSharp4.runtime.win`](https://www.nuget.org/packages/OpenCvSharp4.runtime.win): Windows için yerel OpenCV kütüphaneleri (contrib/face modülü dahil)
- [`OpenCvSharp4.Extensions`](https://www.nuget.org/packages/OpenCvSharp4.Extensions): `Mat` → `Bitmap` dönüşümü
- Yüz algılama: Haar Cascade (`Models/haarcascade_frontalface_default.xml`, OpenCV projesinden)
- Yüz tanıma: LBPH (`LBPHFaceRecognizer`)

## Kurulum ve Çalıştırma

1. Depoyu klonlayın:
   ```bash
   git clone https://github.com/halenazsari/YMH219-FaceRecognition.git
   ```
2. `FaceRecognition.sln` dosyasını Visual Studio 2022 ile açın. NuGet paketleri ilk derlemede otomatik indirilir.
3. `F5` ile çalıştırın. Proje x64 olarak derlenir (OpenCV yerel kütüphaneleri 64 bittir).

Komut satırından (Windows):

```bash
dotnet run --project FaceRecognition
```

## Kullanım

1. **Kamera Başlat** ile kamerayı açın veya **Görüntü Seç** ile bir resim seçin. Bulunan yüzler mavi dikdörtgenle işaretlenir.
2. Sağdaki **Etiket** kutusuna kişinin adını yazın (ör. `Halenaz`), yüz görünürken **Yüzü Örnek Olarak Kaydet** butonuna
   farklı açılardan 10–15 kez basın.
3. Aynı işlemi ikinci bir gönüllü için başka bir etiketle tekrarlayın. Alternatif olarak kendi yüzünüzün farklı örneklerini kullanabilirsiniz.
4. **Modeli Eğit** butonuna basın. Artık tanınan yüzler yeşil renkte, etiket ve güven yüzdesiyle gösterilir. Eşiğin üstündeki yüzler turuncu renkte **Bilinmeyen** olarak gösterilir.
5. **Tanıma eşiği** ile bilinmeyen kabul edilecek uzaklık değeri ayarlanabilir (küçük değer = daha katı eşleşme).

## Temel Özellikler

- Kamera görüntüsü veya seçilen resim uygulama içinde (PictureBox) gösterilir.
- Algılanan yüzler dikdörtgenle işaretlenir; **aynı karedeki birden fazla yüz** ayrı ayrı işaretlenir ve listelenir.
- En az iki etiketle (veya tek kişinin farklı örnekleriyle) LBPH tanıma gösterimi yapılır.
- Tahmin edilen etiket, **güven yüzdesi** ve LBPH uzaklık değeri hem karede hem sonuç listesinde gösterilir.
- **Kamera Başlat / Durdur** ve **Görüntü Seç** işlevleri.
- Kamera açılamazsa, bağlantısı koparsa veya model dosyası bulunamazsa kullanıcıya anlaşılır hata mesajı verilir.
- **İsteğe bağlı:** Basit eğitim/veri ekleme ekranı (etiket, örnek kaydetme, eğitim, örnek sayıları).
- **İsteğe bağlı:** Algılanan yüzleri `DetectedFaces/<tarih>/` klasörüne kaydetme.

## Proje Yapısı ve Sınıf Tasarımı

```
FaceRecognition/
├── Program.cs
├── MainForm.cs                     Arayüz: kamera/görüntü, sonuç listesi, eğitim paneli
├── Models/
│   └── haarcascade_frontalface_default.xml
└── Vision/
    ├── CameraService.cs            VideoCapture ile arka planda kare okuma, CameraException
    ├── FaceDetector.cs             CascadeClassifier ile yüz algılama
    ├── FaceRecognizerService.cs    LBPHFaceRecognizer ile eğitim ve tahmin
    ├── FaceDataset.cs              FaceData/<etiket>/ örnek kümesi, yüz hazırlama (100x100 gri)
    ├── FaceProcessor.cs            Algılama + tanıma + kare üzerine çizim (thread-safe)
    ├── FaceResult.cs               Tek bir yüzün sonucu (konum, etiket, uzaklık, güven)
    ├── DetectedFaceSaver.cs        Algılanan yüzleri klasöre kaydetme
    └── TextHelper.cs               Türkçe → ASCII (OpenCV yazısı için), güvenli klasör adı
```

- Kamera kareleri arka plan iş parçacığında işlenir. Sonuç `BeginInvoke` ile UI iş parçacığına aktarılır;
  UI meşgulken yeni kareler atlanır ve böylece arayüz donmaz.
- `FaceProcessor`, kamera iş parçacığı ve UI (eğitim) aynı anda erişebildiği için `lock` kullanır.
- OpenCV kaynakları (`Mat`, `VideoCapture`, `CascadeClassifier`) `IDisposable` olarak serbest bırakılır.

## Ekran Görüntüleri

| Yüz algılama | Tanıma ve eğitim paneli |
| --- | --- |
| ![Algılama](docs/screenshots/detection.png) | ![Tanıma](docs/screenshots/recognition.png) |

## Bilinen Sınırlamalar / Geliştirme Notları

- LBPH basit bir yöntemdir; ışık ve açı değişimlerine duyarlıdır. Her kişi için farklı açılardan 10+ örnek önerilir.
- Güven yüzdesi, LBPH uzaklık değerinden türetilen yaklaşık bir değerdir.
- Model diske kaydedilmez; uygulama açılışında `FaceData/` klasöründeki örneklerle otomatik yeniden eğitilir.
- OpenCV yazı fonksiyonu Türkçe karakter desteklemediği için karedeki etiketler ASCII'ye çevrilir (listede orijinal hali görünür).
- `haarcascade_frontalface_default.xml` dosyası OpenCV projesine aittir; lisans metni dosyanın başındadır.

## Öğrenci

- **Ad Soyad:** Halenaz Sarı
- **Öğrenci No:** _(buraya öğrenci numaranızı yazın)_
