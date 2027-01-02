using QRCoder;

namespace ngBVA.Druck;

public static class QrCode
{
    /// <summary>Als SVG ohne Ruhezone, den freien Rand gibt das Layout vor. Bis etwa 15 % des Codes dürfen verschmutzt sein.</summary>
    public static string Svg(string text)
    {
        using var generator = new QRCodeGenerator();
        using var daten = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        using var bild = new SvgQRCode(daten);
        return bild.GetGraphic(10, "#000000", "#FFFFFF", drawQuietZones: false, SvgQRCode.SizingMode.ViewBoxAttribute);
    }
}
