using OpenCvSharp;

namespace FaceRecognition.Vision;

/// <summary>Kamera açılamadığında fırlatılan, kullanıcıya gösterilebilir hata.</summary>
public class CameraException : Exception
{
    public CameraException(string message) : base(message) { }
}

/// <summary>
/// Kameradan arka plan iş parçacığında sürekli kare okur ve her kareyi olayla bildirir.
/// </summary>
public sealed class CameraService : IDisposable
{
    private const int MaxReadFailures = 30;

    private VideoCapture? _capture;
    private CancellationTokenSource? _cts;
    private Task? _loop;

    public bool IsRunning => _loop is { IsCompleted: false };

    /// <summary>
    /// Yeni kare alındığında tetiklenir (arka plan iş parçacığından).
    /// Mat nesnesi olaydan sonra yeniden kullanılır; saklanacaksa kopyalanmalıdır.
    /// </summary>
    public event EventHandler<Mat>? FrameCaptured;

    /// <summary>Kamera çalışırken görüntü alınamaz hale gelirse tetiklenir.</summary>
    public event EventHandler<string>? CameraError;

    /// <exception cref="CameraException">Kamera bulunamaz veya açılamazsa.</exception>
    public void Start(int cameraIndex = 0)
    {
        if (IsRunning)
            return;

        var capture = new VideoCapture(cameraIndex, VideoCaptureAPIs.DSHOW);
        if (!capture.IsOpened())
        {
            capture.Dispose();
            throw new CameraException(
                "Kamera açılamadı. Kameranın bağlı olduğundan, başka bir uygulama tarafından kullanılmadığından " +
                "ve Windows gizlilik ayarlarında kamera izninin açık olduğundan emin olun.");
        }

        _capture = capture;
        _cts = new CancellationTokenSource();
        CancellationToken token = _cts.Token;
        _loop = Task.Run(() => CaptureLoop(capture, token), token);
    }

    private void CaptureLoop(VideoCapture capture, CancellationToken token)
    {
        using var frame = new Mat();
        int failures = 0;

        while (!token.IsCancellationRequested)
        {
            if (!capture.Read(frame) || frame.Empty())
            {
                if (++failures > MaxReadFailures)
                {
                    CameraError?.Invoke(this, "Kameradan görüntü alınamıyor. Kamera bağlantısı kesilmiş olabilir.");
                    return;
                }
                Thread.Sleep(30);
                continue;
            }

            failures = 0;
            FrameCaptured?.Invoke(this, frame);
        }
    }

    public void Stop()
    {
        if (_cts is null)
            return;

        _cts.Cancel();
        try
        {
            _loop?.Wait(TimeSpan.FromSeconds(2));
        }
        catch (AggregateException)
        {
            // Döngüdeki hata zaten CameraError ile bildirildi
        }

        _capture?.Release();
        _capture?.Dispose();
        _capture = null;
        _cts.Dispose();
        _cts = null;
        _loop = null;
    }

    public void Dispose() => Stop();
}
