using System.Text;

namespace FaceRecognition.Vision;

/// <summary>Metin yardımcıları.</summary>
public static class TextHelper
{
    /// <summary>Türkçe karakterleri en yakın ASCII karşılığına çevirir (ör. "Şule" → "Sule").</summary>
    public static string ToAscii(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (char c in text)
        {
            sb.Append(c switch
            {
                'ç' => 'c', 'Ç' => 'C',
                'ğ' => 'g', 'Ğ' => 'G',
                'ı' => 'i', 'İ' => 'I',
                'ö' => 'o', 'Ö' => 'O',
                'ş' => 's', 'Ş' => 'S',
                'ü' => 'u', 'Ü' => 'U',
                _ => c < 128 ? c : '?'
            });
        }
        return sb.ToString();
    }

    /// <summary>Etiketi klasör adı olarak kullanılabilir hale getirir.</summary>
    public static string ToSafeFolderName(string label)
    {
        string trimmed = label.Trim();
        foreach (char c in Path.GetInvalidFileNameChars())
            trimmed = trimmed.Replace(c, '_');
        return trimmed;
    }
}
