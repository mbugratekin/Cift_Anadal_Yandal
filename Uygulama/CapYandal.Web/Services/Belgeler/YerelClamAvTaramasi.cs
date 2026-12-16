using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace CapYandal.Web.Services.Belgeler;

// The uploader cannot supply the address, the port, the command or a daemon-side file path.
public sealed class YerelClamAvTaramasi(int port, ILogger<YerelClamAvTaramasi> logger) : IBelgeZararliIcerikTaramasi
{
    private readonly SemaphoreSlim eszamanli = new(2, 2);
    private static ReadOnlySpan<byte> Komut => "zINSTREAM\0"u8;

    public async Task TaraAsync(string yol, CancellationToken iptal)
    {
        if (!await eszamanli.WaitAsync(0, iptal))
            throw new IOException("Belge güvenlik denetimi meşgul.");

        try
        {
            using var sure = CancellationTokenSource.CreateLinkedTokenSource(iptal);
            sure.CancelAfter(TimeSpan.FromSeconds(10));
            using var istemci = new TcpClient(AddressFamily.InterNetwork);
            await istemci.ConnectAsync(IPAddress.Loopback, port, sure.Token);
            using var ag = istemci.GetStream();
            await using var dosya = new FileStream(yol, FileMode.Open, FileAccess.Read, FileShare.Read,
                32768, FileOptions.Asynchronous | FileOptions.SequentialScan);
            if (dosya.Length is <= 0 or > BelgeSurumKurali.DosyaSiniri)
                throw new InvalidDataException("Belge boyutu güvenlik denetimine uygun değil.");

            await ag.WriteAsync(Komut.ToArray().AsMemory(), sure.Token);
            var boyut = new byte[4];
            var parca = new byte[32768];
            long toplam = 0;
            int adet;
            while ((adet = await dosya.ReadAsync(parca.AsMemory(), sure.Token)) != 0)
            {
                toplam += adet;
                if (toplam > BelgeSurumKurali.DosyaSiniri)
                    throw new InvalidDataException("Belge boyutu güvenlik denetimine uygun değil.");
                BinaryPrimitives.WriteInt32BigEndian(boyut, adet);
                await ag.WriteAsync(boyut.AsMemory(), sure.Token);
                await ag.WriteAsync(parca.AsMemory(0, adet), sure.Token);
            }
            if (toplam != dosya.Length) throw new IOException("Dosya uzunluğu tarama sırasında değişti.");
            Array.Clear(boyut);
            await ag.WriteAsync(boyut.AsMemory(), sure.Token);

            var cevap = await YanitiOkuAsync(ag, sure.Token);
            if (cevap == "stream: OK") return;
            if (cevap.StartsWith("stream: ", StringComparison.Ordinal) && cevap.EndsWith(" FOUND", StringComparison.Ordinal))
            {
                logger.LogWarning("Yeni dosya zararlı içerik denetiminde reddedildi.");
                throw new InvalidDataException("Belge güvenlik denetiminden geçemedi.");
            }
            logger.LogWarning("Dosya tarayıcısı başarılı bir tarama sonucu veremedi.");
            throw new IOException("Belge güvenlik denetimi tamamlanamadı.");
        }
        catch (OperationCanceledException) when (!iptal.IsCancellationRequested)
        {
            logger.LogWarning("Dosya güvenlik denetimi zaman aşımına uğradı.");
            throw new IOException("Belge güvenlik denetimi zaman aşımına uğradı.");
        }
        catch (SocketException)
        {
            logger.LogWarning("Sunucudaki dosya tarama servisine bağlanılamadı.");
            throw new IOException("Belge güvenlik denetimi şu anda yapılamıyor.");
        }
        finally { eszamanli.Release(); }
    }

    private static async Task<string> YanitiOkuAsync(Stream ag, CancellationToken ct)
    {
        var buffer = new byte[1024];
        var uzunluk = 0;
        while (uzunluk < buffer.Length)
        {
            var adet = await ag.ReadAsync(buffer.AsMemory(uzunluk), ct);
            if (adet == 0) break;
            var son = Array.IndexOf(buffer, (byte)0, uzunluk, adet);
            if (son >= 0) return Encoding.ASCII.GetString(buffer, 0, son);
            uzunluk += adet;
        }
        throw new IOException("Dosya tarayıcısı tamamlanmış bir yanıt vermedi.");
    }
}
