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
    private readonly FaceDataset _dataset = new();
    private readonly DetectedFaceSaver _faceSaver = new();
    private volatile bool _saveDetectedFaces; // Kamera iş parçacığından okunur
    private int _frameInFlight; // UI meşgulken yeni kare göndermemek için (0/1)

    // Üst çubuk
    private readonly Button _btnStartCamera = new();
    private readonly Button _btnStopCamera = new();
    private readonly Button _btnSelectImage = new();
    private readonly Label _lblStatus = new();

    // Görüntü ve sonuçlar
    private readonly PictureBox _picture = new();
    private readonly ListBox _lstResults = new();

    // Eğitim / veri ekleme paneli
    private readonly TextBox _txtLabel = new();
    private readonly Button _btnAddSample = new();
    private readonly Button _btnTrain = new();
    private readonly NumericUpDown _numThreshold = new();
    private readonly ListBox _lstDataset = new();
    private readonly Label _lblModel = new();
    private readonly CheckBox _chkSaveFaces = new();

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
        _chkSaveFaces.Text = "Algılanan yüzleri klasöre kaydet";
        _chkSaveFaces.AutoSize = true;
        _chkSaveFaces.Margin = new Padding(12, 9, 3, 3);
        _chkSaveFaces.CheckedChanged += (_, _) => _saveDetectedFaces = _chkSaveFaces.Checked;

        top.Controls.AddRange(new Control[] { _btnStartCamera, _btnStopCamera, _btnSelectImage, _chkSaveFaces, _lblStatus });

        var right = new Panel { Dock = DockStyle.Right, Width = 280, Padding = new Padding(6) };
        var grpResults = new GroupBox { Text = "Algılanan Yüzler", Dock = DockStyle.Fill };
        _lstResults.Dock = DockStyle.Fill;
        _lstResults.IntegralHeight = false;
        _lstResults.Font = new Font("Segoe UI", 10);
        grpResults.Controls.Add(_lstResults);
        right.Controls.Add(grpResults);
        right.Controls.Add(BuildTrainingPanel());

        _picture.Dock = DockStyle.Fill;
        _picture.SizeMode = PictureBoxSizeMode.Zoom;
        _picture.BackColor = Color.Black;

        Controls.Add(_picture);
        Controls.Add(right);
        Controls.Add(top);
    }

    private GroupBox BuildTrainingPanel()
    {
        var grp = new GroupBox { Text = "Eğitim / Veri Ekleme", Dock = DockStyle.Top, Height = 330, Padding = new Padding(8) };

        var lblName = new Label { Text = "Etiket (kişi adı):", Location = new System.Drawing.Point(10, 24), AutoSize = true };
        _txtLabel.Location = new System.Drawing.Point(10, 44);
        _txtLabel.Width = 240;
        _txtLabel.MaxLength = 30;

        _btnAddSample.Text = "➕ Yüzü Örnek Olarak Kaydet";
        _btnAddSample.Location = new System.Drawing.Point(10, 74);
        _btnAddSample.Size = new System.Drawing.Size(240, 30);
        _btnAddSample.Click += (_, _) => AddSample();

        _btnTrain.Text = "🧠 Modeli Eğit";
        _btnTrain.Location = new System.Drawing.Point(10, 110);
        _btnTrain.Size = new System.Drawing.Size(240, 30);
        _btnTrain.Click += (_, _) => TrainModel(showMessages: true);

        var lblThreshold = new Label { Text = "Tanıma eşiği (uzaklık):", Location = new System.Drawing.Point(10, 152), AutoSize = true };
        _numThreshold.Location = new System.Drawing.Point(160, 148);
        _numThreshold.Width = 90;
        _numThreshold.Minimum = 20;
        _numThreshold.Maximum = 200;
        _numThreshold.Value = (decimal)FaceRecognizerService.DefaultThreshold;
        _numThreshold.ValueChanged += (_, _) =>
        {
            if (_processor is not null) _processor.Threshold = (double)_numThreshold.Value;
        };

        _lblModel.Location = new System.Drawing.Point(10, 180);
        _lblModel.AutoSize = true;
        _lblModel.Font = new Font("Segoe UI", 9, FontStyle.Bold);

        var lblData = new Label { Text = "Örnek kümesi (etiket: adet):", Location = new System.Drawing.Point(10, 204), AutoSize = true };
        _lstDataset.Location = new System.Drawing.Point(10, 224);
        _lstDataset.Size = new System.Drawing.Size(240, 92);
        _lstDataset.IntegralHeight = false;

        grp.Controls.AddRange(new Control[]
        {
            lblName, _txtLabel, _btnAddSample, _btnTrain, lblThreshold, _numThreshold, _lblModel, lblData, _lstDataset
        });
        return grp;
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
            _processor = new FaceProcessor(new FaceDetector(), new FaceRecognizerService());
            RefreshDataset();
            if (_dataset.GetSampleCounts().Values.Sum() >= 2)
                TrainModel(showMessages: false); // Önceden kaydedilmiş örnekler varsa otomatik eğit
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
            using Mat? clean = _saveDetectedFaces ? frame.Clone() : null;
            List<FaceResult> results = _processor.Process(frame);
            if (clean is not null)
                SaveDetectedFaces(clean, results, force: false);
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

        using Mat? clean = _saveDetectedFaces ? image.Clone() : null;
        List<FaceResult> results = _processor.Process(image);
        if (clean is not null)
        {
            int saved = SaveDetectedFaces(clean, results, force: true);
            if (saved > 0)
                _lblStatus.Text = $"{saved} yüz kaydedildi";
        }
        ShowFrame(image.ToBitmap(), results);
        if (results.Count == 0)
            _lstResults.Items.Add("(Görüntüde yüz bulunamadı)");
    }

    /// <summary>Algılanan yüzleri DetectedFaces klasörüne kaydeder; hata olursa seçeneği kapatır.</summary>
    private int SaveDetectedFaces(Mat cleanFrame, List<FaceResult> results, bool force)
    {
        try
        {
            return _faceSaver.TrySave(cleanFrame, results, force);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OpenCVException)
        {
            _saveDetectedFaces = false;
            RunOnUi(() =>
            {
                _chkSaveFaces.Checked = false;
                ShowError($"Yüzler kaydedilemedi, seçenek kapatıldı:\n{ex.Message}", "Hata");
            });
            return 0;
        }
    }

    /// <summary>Son karedeki en büyük yüzü, yazılan etiketle örnek kümesine ekler.</summary>
    private void AddSample()
    {
        if (_processor is null)
            return;

        string label = _txtLabel.Text.Trim();
        if (label.Length == 0)
        {
            ShowWarning("Lütfen önce bir etiket (kişi adı) yazın.");
            _txtLabel.Focus();
            return;
        }

        using Mat? face = _processor.GetLastFace();
        if (face is null)
        {
            ShowWarning("Görüntüde yüz bulunamadı. Kamerayı açın veya yüz içeren bir resim seçin.");
            return;
        }

        try
        {
            _dataset.AddSample(label, face);
            RefreshDataset();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OpenCVException)
        {
            ShowError($"Örnek kaydedilemedi: {ex.Message}", "Hata");
        }
    }

    private void TrainModel(bool showMessages)
    {
        if (_processor is null)
            return;

        List<(string Label, Mat Face)> samples = _dataset.LoadSamples();
        try
        {
            _processor.Train(samples);
            int labelCount = samples.Select(s => s.Label).Distinct().Count();
            if (showMessages)
            {
                string note = labelCount < 2 ? "\n\nNot: Tek etiket var; diğer yüzler eşiğe göre 'Bilinmeyen' sayılır." : "";
                MessageBox.Show(this, $"Model {samples.Count} örnek ve {labelCount} etiketle eğitildi.{note}",
                    "Eğitim Tamamlandı", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        catch (InvalidOperationException ex)
        {
            if (showMessages) ShowWarning(ex.Message);
        }
        catch (OpenCVException ex)
        {
            if (showMessages) ShowError($"Model eğitilemedi: {ex.Message}", "Hata");
        }
        finally
        {
            foreach (var sample in samples)
                sample.Face.Dispose();
            UpdateUi();
        }
    }

    private void RefreshDataset()
    {
        _lstDataset.BeginUpdate();
        _lstDataset.Items.Clear();
        foreach (var (label, count) in _dataset.GetSampleCounts())
            _lstDataset.Items.Add($"{label}: {count} örnek");
        if (_lstDataset.Items.Count == 0)
            _lstDataset.Items.Add("(henüz örnek yok)");
        _lstDataset.EndUpdate();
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
        _btnAddSample.Enabled = _btnTrain.Enabled = _numThreshold.Enabled = ready;

        bool trained = _processor?.IsTrained == true;
        _lblModel.Text = trained ? "Model: eğitildi ✔ (tanıma açık)" : "Model: eğitilmedi (yalnızca algılama)";
        _lblModel.ForeColor = trained ? Color.ForestGreen : Color.DarkOrange;

        (_lblStatus.Text, _lblStatus.ForeColor) =
            !ready ? ("✖ Model yüklenemedi", Color.Firebrick)
            : running ? ("● Kamera açık", Color.ForestGreen)
            : ("○ Kamera kapalı", Color.DimGray);
    }

    private void ShowWarning(string message) =>
        MessageBox.Show(this, message, "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);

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
