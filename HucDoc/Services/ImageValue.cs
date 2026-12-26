using System.IO;
using System.Windows.Media.Imaging;
namespace HucDoc;
public static class ImageValue
{
    public static string Validate(byte[] bytes)
    {
        if (bytes.Length < 8 || bytes.Length > 4 * 1024 * 1024)
            throw new ArgumentException("الصورة يجب أن تكون PNG أو JPEG بحجم لا يتجاوز 4 MB.");
        string mime = bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47 ? "image/png" : bytes[0] == 0xff && bytes[1] == 0xd8 ? "image/jpeg" : throw new ArgumentException("تنسيق الصورة غير مدعوم.");
        using var ms = new MemoryStream(bytes);
        var decoder = BitmapDecoder.Create(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        var f = decoder.Frames[0];
        if (f.PixelWidth < 1 || f.PixelHeight < 1 || f.PixelWidth > 5000 || f.PixelHeight > 5000)
            throw new ArgumentException("أبعاد الصورة غير مناسبة.");
        return mime;
    }
}
