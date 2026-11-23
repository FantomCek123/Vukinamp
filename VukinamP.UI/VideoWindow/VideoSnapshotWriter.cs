using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using VukinamP.Video.Frames;

namespace VukinamP.UI.VideoWindow;

/// <summary>
/// "Take snapshot": trenutna slika kao PNG u <c>Pictures\VukinamP</c>. Pikseli se kopiraju odmah (slika dekodera važi
/// samo do sledeće), a kodiranje i upis idu van UI niti.
/// </summary>
public static class VideoSnapshotWriter
{
    /// <summary>Folder snimaka: <c>Pictures\VukinamP</c>.</summary>
    public static string DefaultFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), SnapshotFileName.FolderName);

    /// <summary>Čuva sliku u <paramref name="folder"/> (pravi ga ako ne postoji) i vraća punu putanju fajla.</summary>
    public static Task<string> SaveAsync(VideoFrame frame, string trackName, string folder, DateTime time)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(trackName);
        ArgumentNullException.ThrowIfNull(folder);

        var width = frame.Width;
        var height = frame.Height;
        var pixels = new byte[frame.Stride * height];
        Buffer.BlockCopy(frame.Pixels, 0, pixels, 0, pixels.Length);
        var fileName = SnapshotFileName.Create(trackName, time);

        return Task.Run(() =>
        {
            Directory.CreateDirectory(folder);
            var path = SnapshotFileName.GetFreePath(folder, fileName, File.Exists);
            using var bitmap = new Bitmap(width, height, PixelFormat.Format32bppRgb);
            var data = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
            try
            {
                var stride = width * VideoFrame.BytesPerPixel;
                for (var row = 0; row < height; row++)
                {
                    Marshal.Copy(pixels, row * stride, data.Scan0 + (row * data.Stride), stride);
                }
            }
            finally
            {
                bitmap.UnlockBits(data);
            }

            bitmap.Save(path, ImageFormat.Png);
            return path;
        });
    }
}
