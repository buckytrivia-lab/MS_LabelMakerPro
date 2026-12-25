using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace LabelMakerPro
{
    public enum PictureProblem
    {
        /// <summary>Not a PNG, JPG or BMP.</summary>
        WrongKind,

        /// <summary>It can't be read, or a part of the file is missing.</summary>
        Damaged,
        TooLarge,
    }

    /// <summary>The user's file can't be used as a picture.</summary>
    public sealed class PictureException(PictureProblem problem, Exception? inner = null) : Exception(problem.ToString(), inner)
    {
        public PictureProblem Problem => problem;
    }

    /// <summary>
    /// The user's logo or picture: the right way up, not larger than needed, with its transparent parts. A copy is in the
    /// app's own folder until <see cref="Remove"/>. Use it on the UI thread.
    /// </summary>
    public sealed class LabelImage
    {
        // Enough for 85 mm at 600 dpi.
        private const int LargestSide = 2000;
        private const long LargestFile = 100_000_000;
        private const long MostDots = 400_000_000;

        public static readonly string[] FileTypes = [".png", ".jpg", ".jpeg", ".jfif", ".bmp"];

        private readonly byte[] _file;
        private readonly string? _path;
        // Another open window of the app can't delete the copy while this is open.
        private readonly FileStream? _lock;
        // The full picture, and then always half as large: WinUI makes a picture that is shown much smaller look rough.
        private readonly List<(byte[] Dots, int Width, int Height, WriteableBitmap? Bitmap)> _sizes;

        private LabelImage(byte[] dots, int width, int height, byte[] file, string extension)
        {
            (_file, Width, Height) = (file, width, height);
            _sizes = [(dots, width, height, null)];
            try
            {
                Directory.CreateDirectory(Folder);
                _path = Path.Combine(Folder, Guid.NewGuid().ToString("N") + extension);
                File.WriteAllBytes(_path, file);
                _lock = new(_path, FileMode.Open, FileAccess.Read, FileShare.Read);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // The label works without it until the app closes.
                CrashLog.Write(ex, "Copy picture", withMessage: false);
            }
        }

        private static string Folder => Path.Combine(Path.GetDirectoryName(CrashLog.FilePath)!, "Pictures");

        /// <summary>In dots.</summary>
        public int Width { get; }
        public int Height { get; }

        /// <summary>The picture as a file, for the PDF.</summary>
        public Stream OpenFile() => new MemoryStream(_file, 0, _file.Length, writable: false, publiclyVisible: true);

        /// <exception cref="PictureException">Nothing was changed. The problem says what to tell the user.</exception>
        public static async Task<LabelImage> LoadAsync(string path)
        {
            try
            {
                var data = await Task.Run(() => Read(path));
                using var stream = new InMemoryRandomAccessStream();
                await stream.WriteAsync(data.AsBuffer());
                stream.Seek(0);
                var decoder = await BitmapDecoder.CreateAsync(stream);
                var kind = decoder.DecoderInformation.CodecId;
                var isPhoto = kind == BitmapDecoder.JpegDecoderId;
                if (!isPhoto && kind != BitmapDecoder.PngDecoderId && kind != BitmapDecoder.BmpDecoderId)
                    throw new PictureException(PictureProblem.WrongKind);
                if ((long)decoder.PixelWidth * decoder.PixelHeight > MostDots) throw new PictureException(PictureProblem.TooLarge);
                // Windows shows half a picture without an error.
                if (isPhoto && !HasJpegEnd(data) || kind == BitmapDecoder.PngDecoderId && data.AsSpan().LastIndexOf("IEND"u8) < 0)
                    throw new PictureException(PictureProblem.Damaged);

                // The sizes here are those before a phone's picture is turned.
                var scale = Math.Min(1, (double)LargestSide / Math.Max(decoder.PixelWidth, decoder.PixelHeight));
                var transform = new BitmapTransform
                {
                    ScaledWidth = (uint)Math.Max(1, Math.Round(decoder.PixelWidth * scale)),
                    ScaledHeight = (uint)Math.Max(1, Math.Round(decoder.PixelHeight * scale)),
                    InterpolationMode = BitmapInterpolationMode.Fant,
                };
                var pixels = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Straight, transform,
                    ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb);
                var dots = pixels.DetachPixelData();
                var isTurned = decoder.OrientedPixelWidth != decoder.PixelWidth;
                var (width, height) = isTurned
                    ? (transform.ScaledHeight, transform.ScaledWidth)
                    : (transform.ScaledWidth, transform.ScaledHeight);

                var file = await EncodeAsync(dots, width, height, isPhoto);
                await Task.Run(() => Premultiply(dots));
                return new(dots, (int)width, (int)height, file, isPhoto ? ".jpg" : ".png");
            }
            catch (PictureException)
            {
                throw;
            }
            catch (Exception ex)
            {
                // WINCODEC_ERR_COMPONENTNOTFOUND: Windows doesn't know this kind of file at all.
                throw new PictureException(ex.HResult == unchecked((int)0x88982F50) ? PictureProblem.WrongKind : PictureProblem.Damaged, ex);
            }
        }

        private static byte[] Read(string path)
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (file.Length > LargestFile) throw new PictureException(PictureProblem.TooLarge);
            if (file.Length == 0) throw new PictureException(PictureProblem.Damaged);
            var data = new byte[file.Length];
            file.ReadExactly(data);
            return data;
        }

        // The end mark after the start of the real picture. The small picture that cameras put in front has one too.
        private static bool HasJpegEnd(byte[] data)
        {
            var at = 2;
            while (at + 4 <= data.Length && data[at] == 0xff)
            {
                if (data[at + 1] == 0xff)
                {
                    at++;
                    continue;
                }
                if (data[at + 1] == 0xda) return data.AsSpan(at).IndexOf(new byte[] { 0xff, 0xd9 }) >= 0;
                at += 2 + (data[at + 2] << 8 | data[at + 3]);
            }
            return false;
        }

        // Always a new file: PDFsharp doesn't read every kind of PNG, and the place where a photo was taken is nobody's business.
        private static async Task<byte[]> EncodeAsync(byte[] dots, uint width, uint height, bool isPhoto)
        {
            using var stream = new InMemoryRandomAccessStream();
            var encoder = isPhoto
                ? await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, stream,
                    new BitmapPropertySet { ["ImageQuality"] = new BitmapTypedValue(0.93f, Windows.Foundation.PropertyType.Single) })
                : await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
            encoder.SetPixelData(BitmapPixelFormat.Bgra8, isPhoto ? BitmapAlphaMode.Ignore : BitmapAlphaMode.Straight, width, height, 96, 96, dots);
            await encoder.FlushAsync();
            var file = new byte[stream.Size];
            stream.Seek(0);
            await stream.ReadAsync(file.AsBuffer(), (uint)file.Length, InputStreamOptions.None);
            return file;
        }

        // WinUI wants the colours like this.
        private static void Premultiply(byte[] dots)
        {
            for (var i = 0; i < dots.Length; i += 4)
            {
                var alpha = dots[i + 3];
                if (alpha == 255) continue;
                for (var colour = i; colour < i + 3; colour++) dots[colour] = (byte)((dots[colour] * alpha + 127) / 255);
            }
        }

        /// <summary>The picture for XAML.</summary>
        /// <param name="wantedWidth">How wide it is shown, in dots. The result has at least as many, if the picture has them.</param>
        public ImageSource GetSource(double wantedWidth)
        {
            var index = 0;
            while (_sizes[index].Width / 2 >= wantedWidth && Math.Min(_sizes[index].Width, _sizes[index].Height) >= 4)
            {
                if (++index == _sizes.Count) _sizes.Add(Halve(_sizes[index - 1].Dots, _sizes[index - 1].Width, _sizes[index - 1].Height));
            }

            var (dots, width, height, bitmap) = _sizes[index];
            if (bitmap is not null) return bitmap;
            bitmap = new(width, height);
            dots.CopyTo(bitmap.PixelBuffer);
            bitmap.Invalidate();
            _sizes[index] = (dots, width, height, bitmap);
            return bitmap;
        }

        private static (byte[], int, int, WriteableBitmap?) Halve(byte[] from, int width, int height)
        {
            var (newWidth, newHeight) = (width / 2, height / 2);
            var to = new byte[newWidth * newHeight * 4];
            var row = width * 4;
            for (var y = 0; y < newHeight; y++)
            {
                for (var i = 0; i < newWidth * 4; i++)
                {
                    var at = 2 * y * row + i / 4 * 8 + i % 4;
                    to[y * newWidth * 4 + i] = (byte)((from[at] + from[at + 4] + from[at + row] + from[at + row + 4] + 2) / 4);
                }
            }
            return (to, newWidth, newHeight, null);
        }

        /// <summary>Deletes the copy. Call it when no label has the picture any more.</summary>
        public void Remove()
        {
            _lock?.Dispose();
            if (_path is not null) Delete(_path);
        }

        /// <summary>Deletes the copies that were left when the app closed. Those of another open window stay.</summary>
        public static void RemoveOld()
        {
            try
            {
                if (!Directory.Exists(Folder)) return;
                foreach (var path in Directory.EnumerateFiles(Folder)) Delete(path);
            }
            catch (Exception ex)
            {
                CrashLog.Write(ex, "Old pictures", withMessage: false);
            }
        }

        private static void Delete(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // In use by another window. The next start tries again.
            }
        }
    }
}
