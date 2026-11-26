using OpenCvSharp;

namespace FaceRecognition.Vision;

/// <summary>
/// Haar Cascade sınıflandırıcısı ile görüntüdeki yüz bölgelerini bulur.
/// </summary>
public sealed class FaceDetector : IDisposable
{
    public static string DefaultModelPath =>
        Path.Combine(AppContext.BaseDirectory, "Models", "haarcascade_frontalface_default.xml");

    private readonly CascadeClassifier _cascade;

    /// <exception cref="FileNotFoundException">Model dosyası yoksa.</exception>
    /// <exception cref="InvalidDataException">Model dosyası yüklenemezse.</exception>
    public FaceDetector(string? modelPath = null)
    {
        string path = modelPath ?? DefaultModelPath;
        if (!File.Exists(path))
            throw new FileNotFoundException("Yüz algılama model dosyası bulunamadı.", path);

        _cascade = new CascadeClassifier(path);
        if (_cascade.Empty())
        {
            _cascade.Dispose();
            throw new InvalidDataException($"Model dosyası yüklenemedi, bozuk olabilir: {path}");
        }
    }

    /// <summary>Gri tonlamalı görüntüdeki yüzlerin dikdörtgenlerini döndürür.</summary>
    public Rect[] Detect(Mat gray) =>
        _cascade.DetectMultiScale(
            gray,
            scaleFactor: 1.1,
            minNeighbors: 5,
            flags: HaarDetectionTypes.ScaleImage,
            minSize: new OpenCvSharp.Size(60, 60));

    public void Dispose() => _cascade.Dispose();
}
