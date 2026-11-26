using OpenCvSharp;
using OpenCvSharp.Face;

namespace FaceRecognition.Vision;

/// <summary>
/// LBPH (Local Binary Patterns Histograms) yüz tanıyıcısı. Yerel örneklerle eğitilir,
/// yeni bir yüz için en yakın etiketi ve uzaklık değerini döndürür.
/// </summary>
public sealed class FaceRecognizerService : IDisposable
{
    public const double DefaultThreshold = 80;

    private LBPHFaceRecognizer? _model;
    private List<string> _labels = new();

    public bool IsTrained => _model is not null;

    /// <summary>Bu uzaklığın altındaki tahminler "bilinen kişi" sayılır.</summary>
    public double Threshold { get; set; } = DefaultThreshold;

    public IReadOnlyList<string> Labels => _labels;

    /// <summary>Modeli verilen örneklerle eğitir.</summary>
    /// <exception cref="InvalidOperationException">Yeterli örnek yoksa.</exception>
    public void Train(IReadOnlyList<(string Label, Mat Face)> samples)
    {
        if (samples.Count < 2)
            throw new InvalidOperationException("Eğitim için en az 2 yüz örneği gerekir.");

        List<string> labels = samples.Select(s => s.Label).Distinct().OrderBy(l => l).ToList();

        var model = LBPHFaceRecognizer.Create();
        model.Train(samples.Select(s => s.Face), samples.Select(s => labels.IndexOf(s.Label)));

        _model?.Dispose();
        _model = model;
        _labels = labels;
    }

    /// <summary>Hazırlanmış (100x100 gri) yüz görüntüsü için tahmin yapar.</summary>
    public FaceResult Predict(Mat face, Rect bounds)
    {
        if (_model is null)
            return new FaceResult(bounds);

        _model.Predict(face, out int labelIndex, out double distance);

        bool known = labelIndex >= 0 && labelIndex < _labels.Count && distance <= Threshold;
        // Uzaklıktan yaklaşık güven yüzdesi: 0 uzaklık = %100, eşiğin 1.5 katı = %0
        int percent = (int)Math.Clamp(100 * (1 - distance / (Threshold * 1.5)), 0, 100);

        return new FaceResult(bounds)
        {
            Label = known ? _labels[labelIndex] : "Bilinmeyen",
            Distance = distance,
            IsKnown = known,
            ConfidencePercent = percent
        };
    }

    public void Dispose()
    {
        _model?.Dispose();
        _model = null;
    }
}
