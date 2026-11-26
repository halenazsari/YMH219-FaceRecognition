using OpenCvSharp;

namespace FaceRecognition.Vision;

/// <summary>Bir karede bulunan tek bir yüzün algılama/tanıma sonucu.</summary>
public class FaceResult
{
    public Rect Bounds { get; }

    /// <summary>Tahmin edilen etiket (kişi adı). Tanıma yapılmadıysa null.</summary>
    public string? Label { get; init; }

    /// <summary>LBPH uzaklık değeri: küçük değer daha iyi eşleşme demektir.</summary>
    public double? Distance { get; init; }

    /// <summary>Uzaklık eşik değerinin altındaysa (bilinen kişi) true.</summary>
    public bool IsKnown { get; init; }

    /// <summary>0-100 arası yaklaşık güven skoru (uzaklıktan türetilir).</summary>
    public int? ConfidencePercent { get; init; }

    public FaceResult(Rect bounds) => Bounds = bounds;

    public string DisplayText
    {
        get
        {
            if (Label is null)
                return "Yüz";
            if (!IsKnown)
                return $"Bilinmeyen (uzaklık {Distance:0})";
            return $"{Label} (%{ConfidencePercent}, uzaklık {Distance:0})";
        }
    }
}
