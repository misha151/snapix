using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Snapix.Actions;

internal static class ImageClipboard
{
    /// <summary>Кладёт картинку и как Bitmap, и как PNG — так её понимают и Discord, и Telegram, и браузеры.</summary>
    public static bool Copy(Bitmap image)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                var data = new DataObject();
                data.SetImage(image);
                var png = new MemoryStream();
                image.Save(png, ImageFormat.Png);
                data.SetData("PNG", false, png);
                Clipboard.SetDataObject(data, copy: true);
                return true;
            }
            catch (ExternalException)
            {
                // буфер обмена занят другой программой — коротко ждём и пробуем снова
                Thread.Sleep(60);
            }
        }
        return false;
    }
}
