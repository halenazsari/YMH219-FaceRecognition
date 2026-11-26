using OpenCvSharp;

namespace FaceRecognition.Vision;

/// <summary>
/// Bir kareyi işler: gri tonlamaya çevirir, yüzleri bulur ve kare üzerine işaretler.
/// Kamera iş parçacığından ve UI iş parçacığından çağrılabildiği için kilit kullanır.
/// </summary>
public sealed class FaceProcessor : IDisposable
{
    private readonly FaceDetector _detector;
    private readonly object _sync = new();

    public FaceProcessor(FaceDetector detector)
    {
        _detector = detector;
    }

    /// <summary>Kareyi işler ve yüzleri doğrudan kare üzerine çizer.</summary>
    public List<FaceResult> Process(Mat frameBgr)
    {
        using var gray = ToGray(frameBgr);

        Rect[] faces;
        lock (_sync)
            faces = _detector.Detect(gray);

        var results = faces.Select(r => new FaceResult(r)).ToList();
        Annotate(frameBgr, results);
        return results;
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
            string text = TextHelper.ToAscii(face.Label is null ? "Yuz" : face.IsKnown ? face.Label : "Bilinmeyen");
            var textPos = new OpenCvSharp.Point(face.Bounds.X, Math.Max(face.Bounds.Y - 8, 15));
            Cv2.PutText(frame, text, textPos, HersheyFonts.HersheySimplex, 0.7, color, 2);
        }
    }

    public void Dispose() => _detector.Dispose();
}
