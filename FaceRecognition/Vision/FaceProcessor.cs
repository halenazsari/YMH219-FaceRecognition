using OpenCvSharp;

namespace FaceRecognition.Vision;

/// <summary>
/// Bir kareyi işler: gri tonlamaya çevirir, yüzleri bulur, model eğitildiyse tanır ve
/// sonuçları kare üzerine çizer. Kamera iş parçacığından ve UI iş parçacığından
/// çağrılabildiği için ortak verilere kilitle erişir.
/// </summary>
public sealed class FaceProcessor : IDisposable
{
    private readonly FaceDetector _detector;
    private readonly FaceRecognizerService _recognizer;
    private readonly object _sync = new();
    private Mat? _lastFace; // Son karedeki en büyük yüz (veri eklemek için)

    public FaceProcessor(FaceDetector detector, FaceRecognizerService recognizer)
    {
        _detector = detector;
        _recognizer = recognizer;
    }

    public bool IsTrained
    {
        get { lock (_sync) return _recognizer.IsTrained; }
    }

    public double Threshold
    {
        get { lock (_sync) return _recognizer.Threshold; }
        set { lock (_sync) _recognizer.Threshold = value; }
    }

    /// <summary>Kareyi işler ve yüzleri doğrudan kare üzerine çizer.</summary>
    public List<FaceResult> Process(Mat frameBgr)
    {
        using var gray = ToGray(frameBgr);
        var results = new List<FaceResult>();

        lock (_sync)
        {
            Rect[] faces = _detector.Detect(gray);
            Rect? largest = faces.Length > 0 ? faces.MaxBy(r => r.Width * r.Height) : null;

            foreach (Rect bounds in faces)
            {
                using Mat face = FaceDataset.PrepareFace(gray, bounds);
                results.Add(_recognizer.Predict(face, bounds));

                if (bounds == largest)
                {
                    _lastFace?.Dispose();
                    _lastFace = face.Clone();
                }
            }

            if (faces.Length == 0)
            {
                _lastFace?.Dispose();
                _lastFace = null;
            }
        }

        Annotate(frameBgr, results);
        return results;
    }

    /// <summary>Son işlenen karedeki en büyük yüzün kopyası (yoksa null).</summary>
    public Mat? GetLastFace()
    {
        lock (_sync)
            return _lastFace?.Clone();
    }

    /// <summary>Tanıma modelini yeniden eğitir.</summary>
    public void Train(IReadOnlyList<(string Label, Mat Face)> samples)
    {
        lock (_sync)
            _recognizer.Train(samples);
    }

    private static Mat ToGray(Mat frameBgr)
    {
        var gray = new Mat();
        Cv2.CvtColor(frameBgr, gray, ColorConversionCodes.BGR2GRAY);
        Cv2.EqualizeHist(gray, gray);
        return gray;
    }

    /// <summary>Yüzlerin etrafına dikdörtgen ve etiket çizer.</summary>
    private static void Annotate(Mat frame, IEnumerable<FaceResult> results)
    {
        foreach (var face in results)
        {
            Scalar color = face.Label is null ? Scalar.DeepSkyBlue
                         : face.IsKnown ? Scalar.LimeGreen
                         : Scalar.OrangeRed;

            Cv2.Rectangle(frame, face.Bounds, color, thickness: 2);

            // OpenCV PutText Türkçe karakterleri çizemediği için ASCII'ye çevrilir
            string text = face.Label is null ? "Yuz"
                        : face.IsKnown ? $"{face.Label} %{face.ConfidencePercent}"
                        : "Bilinmeyen";
            var textPos = new OpenCvSharp.Point(face.Bounds.X, Math.Max(face.Bounds.Y - 8, 15));
            Cv2.PutText(frame, TextHelper.ToAscii(text), textPos, HersheyFonts.HersheySimplex, 0.7, color, 2);
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            _lastFace?.Dispose();
            _recognizer.Dispose();
            _detector.Dispose();
        }
    }
}
