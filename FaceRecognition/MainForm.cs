using OpenCvSharp;
using OpenCvSharp.Extensions;

namespace FaceRecognition;

/// <summary>
/// Ana pencere. Seçilen resmi veya kamera görüntüsünü PictureBox'ta gösterir.
/// </summary>
public class MainForm : Form
{
    private readonly PictureBox _picture = new();
    private readonly Button _btnSelectImage = new();

    public MainForm()
    {
        Text = "YMH219 - OpenCV Yüz Algılama ve Tanıma";
        ClientSize = new System.Drawing.Size(1000, 640);
        StartPosition = FormStartPosition.CenterScreen;

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 46, Padding = new Padding(8, 8, 8, 0) };
        _btnSelectImage.Text = "🖼 Görüntü Seç";
        _btnSelectImage.Size = new System.Drawing.Size(120, 30);
        _btnSelectImage.Click += BtnSelectImage_Click;
        top.Controls.Add(_btnSelectImage);

        _picture.Dock = DockStyle.Fill;
        _picture.SizeMode = PictureBoxSizeMode.Zoom;
        _picture.BackColor = System.Drawing.Color.Black;

        Controls.Add(_picture);
        Controls.Add(top);
    }

    private void BtnSelectImage_Click(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Görüntü Seç",
            Filter = "Resim dosyaları|*.jpg;*.jpeg;*.png;*.bmp"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        using Mat image = Cv2.ImRead(dialog.FileName, ImreadModes.Color);
        if (image.Empty())
        {
            MessageBox.Show("Görüntü okunamadı.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        var old = _picture.Image;
        _picture.Image = image.ToBitmap();
        old?.Dispose();
    }
}
