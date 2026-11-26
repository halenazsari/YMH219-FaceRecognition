using FaceRecognition.Vision;
using OpenCvSharp;
using OpenCvSharp.Extensions;

namespace FaceRecognition;

/// <summary>
/// Ana pencere: kamera veya seçilen resim üzerinde yüz algılama sonuçlarını gösterir.
/// </summary>
public class MainForm : Form
{
    private readonly CameraService _camera = new();
    private FaceProcessor? _processor;
    private int _frameInFlight; // UI meşgulken yeni kare göndermemek için (0/1)

    // Üst çubuk
    private readonly Button _btnStartCamera = new();
    private readonly Button _btnStopCamera = new();
    private readonly Button _btnSelectImage = new();
    private readonly Label _lblStatus = new();

    // Görüntü ve sonuçlar
    private readonly PictureBox _picture = new();
    private readonly ListBox _lstResults = new();

    public MainForm()
    {
        Text = "YMH219 - OpenCV Yüz Algılama ve Tanıma";
        ClientSize = new System.Drawing.Size(1040, 660);
        MinimumSize = new System.Drawing.Size(860, 520);
        StartPosition = FormStartPosition.CenterScreen;

        BuildLayout();

        _camera.FrameCaptured += Camera_FrameCaptured;
        _camera.CameraError += (_, message) => RunOnUi(() =>
        {
            StopCamera();
            ShowError(message, "Kamera Hatası");
        });

        Shown += (_, _) => InitializeVision();
        FormClosing += (_, _) =>
        {
            _camera.Dispose();
            _processor?.Dispose();
        };
    }

    private void BuildLayout()
    {
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 46, Padding = new Padding(8, 8, 8, 0), WrapContents = false };
        SetupButton(_btnStartCamera, "📷 Kamera Başlat", (_, _) => StartCamera());
        SetupButton(_btnStopCamera, "■ Kamera Durdur", (_, _) => StopCamera());
        SetupButton(_btnSelectImage, "🖼 Görüntü Seç", (_, _) => SelectImage());

        _lblStatus.AutoSize = true;
        _lblStatus.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        _lblStatus.Margin = new Padding(12, 8, 3, 3);
        top.Controls.AddRange(new Control[] { _btnStartCamera, _btnStopCamera, _btnSelectImage, _lblStatus });

        var right = new Panel { Dock = DockStyle.Right, Width = 280, Padding = new Padding(6) };
        var grpResults = new GroupBox { Text = "Algılanan Yüzler", Dock = DockStyle.Fill };
        _lstResults.Dock = DockStyle.Fill;
        _lstResults.IntegralHeight = false;
        _lstResults.Font = new Font("Segoe UI", 10);
        grpResults.Controls.Add(_lstResults);
        right.Controls.Add(grpResults);

        _picture.Dock = DockStyle.Fill;
        _picture.SizeMode = PictureBoxSizeMode.Zoom;
        _picture.BackColor = Color.Black;

        Controls.Add(_picture);
        Controls.Add(right);
        Controls.Add(top);
    }

    private static void SetupButton(Button button, string text, EventHandler onClick)
    {
        button.Text = text;
        button.Size = new System.Drawing.Size(130, 30);
        button.Click += onClick;
    }

    /// <summary>Model dosyasını yükler. Bulunamazsa kullanıcıya bildirir.</summary>
    private void InitializeVision()
    {
        try
        {
            _processor = new FaceProcessor(new FaceDetector());
        }
        catch (Exception ex) when (ex is FileNotFoundException or InvalidDataException)
        {
            string detail = ex is FileNotFoundException fnf ? $"\n\nBeklenen konum:\n{fnf.FileName}" : "";
            ShowError($"{ex.Message}{detail}", "Model Dosyası Hatası");
        }
        catch (Exception ex) when (ex is TypeInitializationException or DllNotFoundException)
        {
            ShowError($"OpenCV kütüphanesi yüklenemedi. Uygulamanın 64 bit derlendiğinden emin olun.\n\n{ex.Message}",
                "OpenCV Hatası");
        }
        UpdateUi();
    }

    private void StartCamera()
    {
        if (_processor is null)
            return;
        try
        {
            _camera.Start();
        }
        catch (CameraException ex)
        {
            ShowError(ex.Message, "Kamera Hatası");
        }
        UpdateUi();
    }

    private void StopCamera()
    {
        _camera.Stop();
        UpdateUi();
    }

    /// <summary>Arka plan iş parçacığında çalışır: kareyi işler ve UI'a gönderir.</summary>
    private void Camera_FrameCaptured(object? sender, Mat frame)
    {
        if (_processor is null)
            return;

        // Önceki kare henüz ekrana çizilmediyse bu kareyi atla (UI'ı boğmamak için)
        if (Interlocked.Exchange(ref _frameInFlight, 1) == 1)
            return;

        try
        {
            Cv2.Flip(frame, frame, FlipMode.Y); // Ayna görüntüsü daha doğal görünür
            List<FaceResult> results = _processor.Process(frame);
            Bitmap bitmap = frame.ToBitmap();
            if (!RunOnUi(() => ShowFrame(bitmap, results)))
            {
                bitmap.Dispose();
                Interlocked.Exchange(ref _frameInFlight, 0);
            }
        }
        catch (OpenCVException)
        {
            Interlocked.Exchange(ref _frameInFlight, 0); // Bozuk kare; sonrakini dene
        }
    }

    private void SelectImage()
    {
        if (_processor is null)
            return;

        using var dialog = new OpenFileDialog
        {
            Title = "Görüntü Seç",
            Filter = "Resim dosyaları|*.jpg;*.jpeg;*.png;*.bmp"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        StopCamera(); // Kamera açıksa seçilen resim görünsün diye durdurulur

        using Mat image = Cv2.ImRead(dialog.FileName, ImreadModes.Color);
        if (image.Empty())
        {
            ShowError("Görüntü okunamadı. Dosya bozuk veya desteklenmeyen biçimde olabilir.", "Hata");
            return;
        }

        List<FaceResult> results = _processor.Process(image);
        ShowFrame(image.ToBitmap(), results);
        if (results.Count == 0)
            _lstResults.Items.Add("(Görüntüde yüz bulunamadı)");
    }

    /// <summary>UI iş parçacığında: kareyi ve sonuç listesini günceller.</summary>
    private void ShowFrame(Bitmap bitmap, List<FaceResult> results)
    {
        var old = _picture.Image;
        _picture.Image = bitmap;
        old?.Dispose();

        _lstResults.BeginUpdate();
        _lstResults.Items.Clear();
        for (int i = 0; i < results.Count; i++)
            _lstResults.Items.Add($"{i + 1}. {results[i].DisplayText}");
        _lstResults.EndUpdate();

        Interlocked.Exchange(ref _frameInFlight, 0);
    }

    private void UpdateUi()
    {
        bool ready = _processor is not null;
        bool running = _camera.IsRunning;
        _btnStartCamera.Enabled = ready && !running;
        _btnStopCamera.Enabled = running;
        _btnSelectImage.Enabled = ready;

        (_lblStatus.Text, _lblStatus.ForeColor) =
            !ready ? ("✖ Model yüklenemedi", Color.Firebrick)
            : running ? ("● Kamera açık", Color.ForestGreen)
            : ("○ Kamera kapalı", Color.DimGray);
    }

    private void ShowError(string message, string title) =>
        MessageBox.Show(this, message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);

    /// <summary>İşlemi UI iş parçacığında çalıştırır. Form kapanıyorsa false döner.</summary>
    private bool RunOnUi(Action action)
    {
        if (IsDisposed || Disposing || !IsHandleCreated)
            return false;
        try
        {
            BeginInvoke(action);
            return true;
        }
        catch (InvalidOperationException)
        {
            return false; // Form kapanırken handle yok edilmiş olabilir
        }
    }
}
