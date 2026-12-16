using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;
using CapYandal.Web.Data.Entities;

namespace CapYandal.Web.Services.Belgeler;

public sealed record Form01Dersi(string Kod, string Ad, decimal Akts);

public static class Form01Belgesi
{
    public const string IcerikTuru = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
    private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private static readonly XNamespace W14 = "http://schemas.microsoft.com/office/word/2010/wordml";
    private static readonly CultureInfo Turkce = CultureInfo.GetCultureInfo("tr-TR");

    public static byte[] Olustur(string ogrenciNo, string adSoyad, string kaynakBolum, string hedefBolum,
        int yil, AkademikYariyil yariyil, IReadOnlyList<Form01Dersi> dersler)
    {
        using var template = typeof(Form01Belgesi).Assembly.GetManifestResourceStream("Formlar.FORM01.docx")
            ?? throw new InvalidOperationException("FORM01 şablonu bulunamadı.");
        using var output = new MemoryStream();
        template.CopyTo(output);
        output.Position = 0;
        using (var package = new ZipArchive(output, ZipArchiveMode.Update, leaveOpen: true))
        {
            const string documentPart = "word/document.xml";
            var entry = package.GetEntry(documentPart) ?? throw new InvalidOperationException("FORM01 sayfası bulunamadı.");
            XDocument document;
            using (var stream = entry.Open()) document = XDocument.Load(stream, LoadOptions.PreserveWhitespace);
            var body = document.Root?.Element(W + "body") ?? throw new InvalidOperationException("FORM01 gövdesi bulunamadı.");
            var templateRows = body.Elements(W + "tbl").Single().Elements(W + "tr").ToArray();
            var slots = templateRows.Skip(5).TakeWhile(r => r.Elements(W + "tc").Count() == 3 &&
                !r.Descendants(W + "t").Any(t => !string.IsNullOrWhiteSpace(t.Value))).ToArray();
            if (slots.Length == 0) throw new InvalidOperationException("FORM01 ders satırları bulunamadı.");
            var section = body.Element(W + "sectPr") ?? throw new InvalidOperationException("FORM01 sayfa düzeni bulunamadı.");
            var original = body.Elements().Where(e => e != section).Select(e => new XElement(e)).ToArray();
            var pages = dersler.Chunk(slots.Length).ToArray();
            if (pages.Length == 0) throw new ArgumentException("FORM01 için onaylı ders olmalı.", nameof(dersler));

            body.ReplaceNodes(section);
            for (var page = 0; page < pages.Length; page++)
            {
                if (page > 0)
                    section.AddBeforeSelf(new XElement(W + "p", new XElement(W + "r",
                        new XElement(W + "br", new XAttribute(W + "type", "page")))));
                var elements = original.Select(e => new XElement(e)).ToArray();
                section.AddBeforeSelf(elements);
                var rows = elements.Single(e => e.Name == W + "tbl").Elements(W + "tr").ToArray();
                DoldurBaslik(rows, ogrenciNo, adSoyad, kaynakBolum, hedefBolum, yil, yariyil, page);
                for (var i = 0; i < pages[page].Length; i++)
                {
                    var course = pages[page][i];
                    var cells = rows[5 + i].Elements(W + "tc").ToArray();
                    YaziEkle(cells[0].Element(W + "p")!, course.Kod);
                    YaziEkle(cells[1].Element(W + "p")!, course.Akts.ToString("0.##", Turkce));
                    YaziEkle(cells[2].Element(W + "p")!, course.Ad);
                }
            }

            entry.Delete();
            using var streamOut = package.CreateEntry(documentPart).Open();
            document.Save(streamOut, SaveOptions.DisableFormatting);
        }
        return output.ToArray();
    }

    private static void DoldurBaslik(XElement[] rows, string ogrenciNo, string adSoyad, string kaynakBolum,
        string hedefBolum, int yil, AkademikYariyil yariyil, int page)
    {
        var student = rows[1].Elements(W + "tc").Single().Elements(W + "p").ToArray();
        YaziEkle(student[0], ogrenciNo);
        YaziEkle(student[1], adSoyad);
        var departments = rows[2].Elements(W + "tc").ToArray();
        BolumYaz(departments[0], kaynakBolum);
        BolumYaz(departments[1], hedefBolum);
        var semester = rows[3].Elements(W + "tc").Last().Elements(W + "p").Last();
        semester.Descendants(W + "t").First().Value = $"{yil}–{yil + 1} ";
        var boxes = semester.Descendants(W + "sdt").ToArray();
        for (var i = 0; i < boxes.Length; i++)
            boxes[i].Element(W + "sdtPr")?.Element(W + "id")?.SetAttributeValue(W + "val", page * boxes.Length + i + 1);
        var selected = boxes[yariyil == AkademikYariyil.Guz ? 0 : 1];
        selected.Descendants(W14 + "checked").Single().SetAttributeValue(W14 + "val", "1");
        selected.Descendants(W + "t").Single().Value = "☒";
    }

    private static void BolumYaz(XElement cell, string name)
    {
        var paragraph = cell.Elements(W + "p").Last();
        foreach (var text in paragraph.Descendants(W + "t")) text.Value = "";
        YaziEkle(paragraph, name);
    }

    private static void YaziEkle(XElement paragraph, string value) =>
        paragraph.Add(new XElement(W + "r",
            new XElement(W + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), value)));
}
