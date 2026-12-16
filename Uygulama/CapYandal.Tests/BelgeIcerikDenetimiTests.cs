using System.IO.Compression;
using System.Text;
using CapYandal.Web.Services.Belgeler;
using Microsoft.AspNetCore.Http;
using Xunit;
namespace CapYandal.Tests;
public sealed class BelgeIcerikDenetimiTests
{
    [Fact]
    public async Task HariciAracOlmadanPdfVeDocxKaydedilirBozukImzaReddedilir()
    {
        var root=Path.Combine(Path.GetTempPath(),"CapYandal_"+Guid.NewGuid().ToString("N"));
        var vault=Path.Combine(root,"vault");
        var depo=new BelgeDeposu(vault,Path.Combine(root,"webroot"));
        try {
            async Task KaydetVeOku(byte[] bytes,string name) {
                using var source=new MemoryStream(bytes);
                var stored=await depo.KaydetAsync(new FormFile(source,0,bytes.Length,"dosya",name));
                try { await using var read=await depo.AcAsync(stored); using var copy=new MemoryStream();await read.CopyToAsync(copy);Assert.Equal(bytes,copy.ToArray()); }
                finally {depo.Kaldir(stored.Anahtar);}
            }
            await KaydetVeOku(BelgeDenetimTestVerisi.Pdf("sentetik"),"sentetik.pdf");
            using var package=new MemoryStream();
            using(var zip=new ZipArchive(package,ZipArchiveMode.Create,true)) {
                void Add(string name,string text){using var writer=new StreamWriter(zip.CreateEntry(name).Open(),new UTF8Encoding(false));writer.Write(text);}
                Add("[Content_Types].xml","<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/></Types>");
                Add("word/document.xml","<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body/></w:document>");
            }
            await KaydetVeOku(package.ToArray(),"sentetik.docx");
            await Assert.ThrowsAsync<InvalidDataException>(()=>KaydetVeOku(Encoding.ASCII.GetBytes("PDF olmayan girdi"),"bozuk.pdf"));
            Assert.Empty(Directory.GetFiles(vault));
        } finally {Directory.Delete(root,true);}
    }
    [Fact]
    public async Task KayitSonrasiDegisenDosyaIndirilemez()
    {
        var root=Path.Combine(Path.GetTempPath(),"CapYandal_"+Guid.NewGuid().ToString("N"));var vault=Path.Combine(root,"vault");
        var depo=new BelgeDeposu(vault,Path.Combine(root,"webroot"));
        try {
            var bytes=BelgeDenetimTestVerisi.Pdf("sentetik");using var source=new MemoryStream(bytes);
            var stored=await depo.KaydetAsync(new FormFile(source,0,bytes.Length,"dosya","sentetik.pdf"));
            bytes[20]^=1;await File.WriteAllBytesAsync(Path.Combine(vault,stored.Anahtar),bytes);
            await Assert.ThrowsAsync<InvalidDataException>(()=>depo.AcAsync(stored));depo.Kaldir(stored.Anahtar);
        }finally{Directory.Delete(root,true);}
    }
    [Fact]
    public async Task IptalEdilenYuklemeDosyaBirakmaz()
    {
        var root=Path.Combine(Path.GetTempPath(),"CapYandal_"+Guid.NewGuid().ToString("N"));var vault=Path.Combine(root,"vault");
        var depo=new BelgeDeposu(vault,Path.Combine(root,"webroot"));using var cancellation=new CancellationTokenSource();cancellation.Cancel();
        try {
            var bytes=BelgeDenetimTestVerisi.Pdf("sentetik");using var source=new MemoryStream(bytes);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>depo.KaydetAsync(new FormFile(source,0,bytes.Length,"dosya","sentetik.pdf"),cancellation.Token));
            Assert.Empty(Directory.GetFiles(vault));
        }finally{Directory.Delete(root,true);}
    }
}
