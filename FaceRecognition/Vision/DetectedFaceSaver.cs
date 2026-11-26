using OpenCvSharp;

namespace FaceRecognition.Vision;

/// <summary>
/// Algılanan yüzleri renkli olarak DetectedFaces/&lt;tarih&gt;/ klasörüne kaydeder.
/// Kamera akışında diski doldurmamak için kayıtlar arasında en az belirli bir süre beklenir.
/// </summary>
public class DetectedFaceSaver
{
    private readonly TimeSpan _minInterval;
    private DateTime _lastSave = DateTime.MinValue;
    private readonly object _sync = new();

    public string RootDirectory { get; }
    public int SavedCount { get; private set; }

    public DetectedFaceSaver(TimeSpan? minInterval = null, string? rootDirectory = null)
    {
        _minInterval = minInterval ?? TimeSpan.FromSeconds(2);
        RootDirectory = rootDirectory ?? Path.Combine(AppContext.BaseDirectory, "DetectedFaces");
    }

    /// <summary>
    /// Süre dolduysa karedeki tüm yüzleri kaydeder.
    /// </summary>
    /// <param name="force">true ise bekleme süresi yok sayılır (tek resim için).</param>
    /// <returns>Kaydedilen yüz sayısı.</returns>
    /// <exception cref="IOException">Klasör veya dosya yazılamazsa.</exception>
    public int TrySave(Mat frameBgr, IReadOnlyList<FaceResult> faces, bool force = false)
    {
        if (faces.Count == 0)
            return 0;

        lock (_sync)
        {
            DateTime now = DateTime.Now;
            if (!force && now - _lastSave < _minInterval)
                return 0;
            _lastSave = now;

            string folder = Path.Combine(RootDirectory, now.ToString("yyyy-MM-dd"));
            Directory.CreateDirectory(folder);

            int saved = 0;
            var frameRect = new Rect(0, 0, frameBgr.Width, frameBgr.Height);
            for (int i = 0; i < faces.Count; i++)
            {
                Rect bounds = faces[i].Bounds.Intersect(frameRect);
                if (bounds.Width <= 0 || bounds.Height <= 0)
                    continue;

                using var crop = new Mat(frameBgr, bounds);
                string label = TextHelper.ToSafeFolderName(faces[i].Label ?? "yuz");
                string path = Path.Combine(folder, $"{now:HHmmss_fff}_{i + 1}_{label}.png");
                if (Cv2.ImWrite(path, crop))
                    saved++;
            }

            SavedCount += saved;
            return saved;
        }
    }
}
