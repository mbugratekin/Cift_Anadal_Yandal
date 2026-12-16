using System.IO.Compression;
using System.Text;
using CapYandal.Web.Services.Belgeler;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace CapYandal.Tests;

public sealed class BelgeDosyaOkuyucuTests
{
    private static async Task<BelgeDosyaSonucu> Read(byte[] bytes, string name, string type = "application/octet-stream")
    {
        using var stream = new MemoryStream(bytes);
        return await BelgeDosyaOkuyucu.OkuAsync(new FormFile(stream, 0, bytes.Length, "file", name)
            { Headers = new HeaderDictionary(), ContentType = type });
    }

    [Theory]
    [InlineData("belge.exe")]
    [InlineData("belge.pdf.exe")]
    [InlineData("../belge.pdf")]
    [InlineData("alt/belge.pdf")]
    [InlineData("alt\\belge.pdf")]
    [InlineData("belge:ek.pdf")]
    [InlineData("belge\n.pdf")]
    public async Task UzantiVeGuvenliAdDenetlenir(string name)
        => Assert.False((await Read(Encoding.ASCII.GetBytes("%PDF-1.7\nsentetik\n%%EOF"), name)).Basarili);

    [Theory]
    [InlineData("MZ sentetik yürütülebilir")]
    [InlineData("%PDF-9.9\nsentetik\n%%EOF")]
    [InlineData("%PDF-1.7\nsentetik kesik")]
    [InlineData("%PDF-1.7Xsentetik\n%%EOF")]
    public async Task TarayiciMimeBeyaniImzaYerineGecmez(string text)
        => Assert.False((await Read(Encoding.UTF8.GetBytes(text), "belge.pdf", "application/pdf")).Basarili);

    [Fact]
    public async Task PdfSonucuYalnizOnKontroldur()
    {
        var result = await Read(BelgeDenetimTestVerisi.Pdf("Örnek belge"), "belge.PDF");
        Assert.True(result.Basarili); Assert.Equal("application/pdf", result.GuvenliMime);
        // Bu test özellikle tam PDF parserı/antivirüs varmış gibi kabul üretmez.
    }

    [Fact]
    public async Task BoyutBosVeNullDosyaReddedilir()
    {
        Assert.False((await BelgeDosyaOkuyucu.OkuAsync(null)).Basarili);
        Assert.False((await Read([], "bos.pdf")).Basarili);
        Assert.False((await Read(new byte[BelgeSurumKurali.DosyaSiniri + 1], "buyuk.pdf")).Basarili);
    }

    [Theory]
    [InlineData("normal", true)]
    [InlineData("makro", false)]
    [InlineData("yol", false)]
    [InlineData("tekrar", false)]
    [InlineData("dtd", false)]
    [InlineData("eksik", false)]
    public async Task DocxPaketXmlVeMakroSinirlari(string mode, bool expected)
    {
        using var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, true))
        {
            void Add(string name, string content) { using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false)); writer.Write(content); }
            Add("[Content_Types].xml", "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/></Types>");
            if (mode != "eksik") Add("word/document.xml", (mode == "dtd" ? "<!DOCTYPE document [<!ENTITY x SYSTEM 'file:///sentetik-yasak'>]>" : "") +
                "<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body/></w:document>");
            if (mode == "makro") Add("word/vbaProject.bin", "sentetik");
            if (mode == "yol") Add("../disari.xml", "<x/>");
            if (mode == "tekrar") Add("WORD/DOCUMENT.XML", "<x/>");
        }
        Assert.Equal(expected, (await Read(memory.ToArray(), "belge.docx")).Basarili);
    }
}
