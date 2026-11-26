using OpenCvSharp;

namespace FaceRecognition.Vision;

/// <summary>
/// Yerel yüz örnek kümesi. Her etiket (kişi) için ayrı bir klasör bulunur:
/// FaceData/&lt;etiket&gt;/&lt;zaman&gt;.png. Görüntüler 100x100 gri tonlamalıdır.
/// </summary>
public class FaceDataset
{
    public const int FaceSize = 100;

    public string RootDirectory { get; }

    public FaceDataset(string? rootDirectory = null)
    {
        RootDirectory = rootDirectory ?? Path.Combine(AppContext.BaseDirectory, "FaceData");
    }

    /// <summary>Gri görüntüden yüz bölgesini keser ve standart boyuta getirir.</summary>
    public static Mat PrepareFace(Mat gray, Rect bounds)
    {
        Rect safe = bounds.Intersect(new Rect(0, 0, gray.Width, gray.Height));
        using var roi = new Mat(gray, safe);
        var face = new Mat();
        Cv2.Resize(roi, face, new OpenCvSharp.Size(FaceSize, FaceSize));
        return face;
    }

    /// <summary>Yüz örneğini etiketin klasörüne kaydeder.</summary>
    /// <returns>Kaydedilen dosyanın yolu.</returns>
    /// <exception cref="IOException">Dosya yazılamazsa.</exception>
    public string AddSample(string label, Mat face)
    {
        string folder = Path.Combine(RootDirectory, TextHelper.ToSafeFolderName(label));
        Directory.CreateDirectory(folder);

        string path = Path.Combine(folder, $"{DateTime.Now:yyyyMMdd_HHmmss_fff}.png");
        if (!Cv2.ImWrite(path, face))
            throw new IOException($"Görüntü kaydedilemedi: {path}");
        return path;
    }

    /// <summary>Her etiket için kaç örnek olduğunu döndürür.</summary>
    public SortedDictionary<string, int> GetSampleCounts()
    {
        var counts = new SortedDictionary<string, int>();
        if (!Directory.Exists(RootDirectory))
            return counts;

        foreach (string folder in Directory.GetDirectories(RootDirectory))
        {
            int count = Directory.GetFiles(folder, "*.png").Length;
            if (count > 0)
                counts[Path.GetFileName(folder)] = count;
        }
        return counts;
    }

    /// <summary>Tüm örnekleri yükler. Okunamayan dosyalar atlanır.</summary>
    public List<(string Label, Mat Face)> LoadSamples()
    {
        var samples = new List<(string, Mat)>();
        if (!Directory.Exists(RootDirectory))
            return samples;

        foreach (string folder in Directory.GetDirectories(RootDirectory))
        {
            string label = Path.GetFileName(folder);
            foreach (string file in Directory.GetFiles(folder, "*.png"))
            {
                Mat image = Cv2.ImRead(file, ImreadModes.Grayscale);
                if (image.Empty())
                {
                    image.Dispose();
                    continue;
                }
                if (image.Width != FaceSize || image.Height != FaceSize)
                    Cv2.Resize(image, image, new OpenCvSharp.Size(FaceSize, FaceSize));
                samples.Add((label, image));
            }
        }
        return samples;
    }
}
