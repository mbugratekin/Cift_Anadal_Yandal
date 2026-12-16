using CapYandal.Web.Services;
using SkiaSharp;
using Xunit;

namespace CapYandal.Tests;

public sealed class ProfilFotografiTests
{
    private static byte[] Png(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap)) canvas.Clear(SKColors.White);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    [Fact]
    public void FotografJpegOlarak300x400NormalizeEdilir()
    {
        var jpeg = ProfilFotografi.Hazirla(Png(600, 800), "foto.png", "image/png");
        using var data = SKData.CreateCopy(jpeg);
        using var codec = SKCodec.Create(data);
        Assert.Equal(SKEncodedImageFormat.Jpeg, codec.EncodedFormat);
        Assert.Equal(300, codec.Info.Width);
        Assert.Equal(400, codec.Info.Height);
        Assert.InRange(jpeg.Length, 1, ProfilFotografi.DosyaSiniri);
    }

    [Theory]
    [InlineData(299, 400)]
    [InlineData(300, 399)]
    [InlineData(4097, 400)]
    [InlineData(4000, 4000)]
    public void PikselSinirlariSunucudaKorunur(int width, int height) =>
        Assert.Throws<ArgumentException>(() => ProfilFotografi.Hazirla(Png(width, height), "foto.png", "image/png"));

    [Fact]
    public void BozukIcerikVeSahteTurReddedilir()
    {
        Assert.Throws<ArgumentException>(() => ProfilFotografi.Hazirla([1, 2, 3], "foto.png", "image/png"));
        var png = Png(300, 400);
        Assert.Throws<ArgumentException>(() => ProfilFotografi.Hazirla(png, "foto.jpg", "image/jpeg"));
        Assert.Throws<ArgumentException>(() => ProfilFotografi.Hazirla(png, "foto.svg", "image/svg+xml"));
        Assert.Throws<ArgumentException>(() => ProfilFotografi.Hazirla(new byte[ProfilFotografi.DosyaSiniri + 1], "foto.png", "image/png"));
    }

    [Fact]
    public void SaydamAlanlarBeyazVeEnBoyOraniKorunur()
    {
        using var source = new SKBitmap(600, 400);
        using (var canvas = new SKCanvas(source))
        using (var paint = new SKPaint { Color = SKColors.Red })
        {
            canvas.Clear(SKColors.Transparent);
            canvas.DrawRect(new SKRect(200, 100, 400, 300), paint);
        }
        using var image = SKImage.FromBitmap(source);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        var result = ProfilFotografi.Hazirla(png.ToArray(), "foto.png", "image/png");
        using var decoded = SKBitmap.Decode(result);
        AssertColor(SKColors.White, decoded.GetPixel(150, 20)); // Original transparency; not stretched.
        AssertColor(SKColors.White, decoded.GetPixel(20, 200)); // Original transparency.
        AssertColor(SKColors.Red, decoded.GetPixel(150, 200));
        AssertColor(SKColors.Red, decoded.GetPixel(60, 200));
        AssertColor(SKColors.Red, decoded.GetPixel(150, 110));
        AssertColor(SKColors.White, decoded.GetPixel(40, 200));
        AssertColor(SKColors.White, decoded.GetPixel(150, 80));
    }

    [Theory]
    [InlineData(300, 800)]
    [InlineData(1200, 800)]
    [InlineData(600, 800)]
    public void FarkliOranlarSabitAlaniBoslukBirakmadanDoldurur(int width, int height)
    {
        using var source = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(source)) canvas.Clear(SKColors.Blue);
        using var image = SKImage.FromBitmap(source);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        var result = ProfilFotografi.Hazirla(png.ToArray(), "foto.png", "image/png");
        using var decoded = SKBitmap.Decode(result);
        Assert.Equal(300, decoded.Width);
        Assert.Equal(400, decoded.Height);
        AssertColor(SKColors.Blue, decoded.GetPixel(1, 1));
        AssertColor(SKColors.Blue, decoded.GetPixel(298, 1));
        AssertColor(SKColors.Blue, decoded.GetPixel(1, 398));
        AssertColor(SKColors.Blue, decoded.GetPixel(298, 398));
    }

    [Theory]
    [InlineData(1, 0, 1, 2, 3)]
    [InlineData(2, 1, 0, 3, 2)]
    [InlineData(3, 3, 2, 1, 0)]
    [InlineData(4, 2, 3, 0, 1)]
    [InlineData(5, 0, 2, 1, 3)]
    [InlineData(6, 2, 0, 3, 1)]
    [InlineData(7, 3, 1, 2, 0)]
    [InlineData(8, 1, 3, 0, 2)]
    public void ExifYonleriUygulanirVeYuklemeMetaverisiKorunmaz(int origin, int topLeft, int topRight, int bottomLeft, int bottomRight)
    {
        SKColor[] colors = [SKColors.Red, SKColors.Green, SKColors.Blue, SKColors.Yellow];
        using var source = new SKBitmap(400, 400);
        using (var canvas = new SKCanvas(source))
        using (var paint = new SKPaint())
        {
            for (var i = 0; i < 4; i++)
            {
                paint.Color = colors[i];
                canvas.DrawRect(new SKRect(i % 2 * 200, i / 2 * 200, i % 2 * 200 + 200, i / 2 * 200 + 200), paint);
            }
        }
        using var image = SKImage.FromBitmap(source);
        using var encoded = image.Encode(SKEncodedImageFormat.Jpeg, 100);
        var original = encoded.ToArray();
        // Synthetic APP1 EXIF with one TIFF orientation entry; no real photograph or personal metadata.
        byte[] app1 = [0xff, 0xe1, 0, 34, 69, 120, 105, 102, 0, 0,
            73, 73, 42, 0, 8, 0, 0, 0, 1, 0, 18, 1, 3, 0, 1, 0, 0, 0,
            (byte)origin, 0, 0, 0, 0, 0, 0, 0];
        byte[] input = [.. original[..2], .. app1, .. original[2..]];
        using (var data = SKData.CreateCopy(input))
        using (var codec = SKCodec.Create(data)) Assert.Equal((SKEncodedOrigin)origin, codec.EncodedOrigin);
        var result = ProfilFotografi.Hazirla(input, "foto.jpg", "image/jpeg");
        using var decoded = SKBitmap.Decode(result);
        AssertColor(colors[topLeft], decoded.GetPixel(75, 125));
        AssertColor(colors[topRight], decoded.GetPixel(225, 125));
        AssertColor(colors[bottomLeft], decoded.GetPixel(75, 275));
        AssertColor(colors[bottomRight], decoded.GetPixel(225, 275));
        using var finalData = SKData.CreateCopy(result);
        using var finalCodec = SKCodec.Create(finalData);
        Assert.Equal(SKEncodedOrigin.TopLeft, finalCodec.EncodedOrigin);
        Assert.False(result.AsSpan().IndexOf("Exif\0\0"u8) >= 0);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void ApngBirKaredeNormalizeEdilirBirdenCokKaredeReddedilir(int frames)
    {
        var original = Png(300, 400);
        using var stream = new MemoryStream();
        stream.Write(original.AsSpan(0, 33)); // Signature + IHDR.
        byte[] animation = [(byte)0, 0, 0, (byte)frames, 0, 0, 0, 0];
        stream.Write(PngChunk("acTL", animation));
        // Full-canvas first frame, sequence 0, delay 1/10 s, dispose/blend 0.
        byte[] frame = [0, 0, 0, 0, 0, 0, 1, 44, 0, 0, 1, 144, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 10, 0, 0];
        stream.Write(PngChunk("fcTL", frame));
        using var compressed = new MemoryStream();
        for (var offset = 33; offset + 12 <= original.Length;)
        {
            var length = (int)System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(original.AsSpan(offset, 4));
            var type = original.AsSpan(offset + 4, 4);
            if (type.SequenceEqual("IEND"u8)) break;
            stream.Write(original.AsSpan(offset, length + 12));
            if (type.SequenceEqual("IDAT"u8)) compressed.Write(original.AsSpan(offset + 8, length));
            offset += length + 12;
        }
        if (frames == 2)
        {
            frame[3] = 1;
            stream.Write(PngChunk("fcTL", frame));
            byte[] nextFrame = [0, 0, 0, 2, .. compressed.ToArray()];
            stream.Write(PngChunk("fdAT", nextFrame));
        }
        stream.Write(PngChunk("IEND", []));
        var input = stream.ToArray();
        if (frames > 1)
            Assert.Throws<ArgumentException>(() => ProfilFotografi.Hazirla(input, "foto.png", "image/png"));
        else
        {
            var result = ProfilFotografi.Hazirla(input, "foto.png", "image/png");
            using var decoded = SKBitmap.Decode(result);
            Assert.Equal(300, decoded.Width);
            Assert.Equal(400, decoded.Height);
        }
    }

    private static byte[] PngChunk(string type, byte[] payload)
    {
        var chunk = new byte[payload.Length + 12];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(0, 4), (uint)payload.Length);
        System.Text.Encoding.ASCII.GetBytes(type).CopyTo(chunk, 4);
        payload.CopyTo(chunk, 8);
        uint crc = 0xffffffff;
        foreach (var value in chunk.AsSpan(4, payload.Length + 4))
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++) crc = (crc >> 1) ^ ((crc & 1) != 0 ? 0xedb88320u : 0);
        }
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(payload.Length + 8, 4), ~crc);
        return chunk;
    }

    private static void AssertColor(SKColor expected, SKColor actual)
    {
        Assert.InRange(Math.Abs(expected.Red - actual.Red), 0, 20);
        Assert.InRange(Math.Abs(expected.Green - actual.Green), 0, 20);
        Assert.InRange(Math.Abs(expected.Blue - actual.Blue), 0, 20);
        Assert.Equal((byte)255, actual.Alpha);
    }
}
