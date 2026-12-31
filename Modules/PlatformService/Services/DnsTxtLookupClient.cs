using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace EduCare.Modules.Platform.Services;

/// <summary>
/// Minimal cross-platform RFC-1035 DNS TXT query client using UDP sockets against system DNS servers.
/// Avoids spawning external shells (zero command-injection surface) and never fakes DNS verification.
/// </summary>
public sealed class DnsTxtLookupClient
{
    private const ushort TypeTxt = 16;
    private const ushort ClassIn = 1;
    private static readonly TimeSpan QueryTimeout = TimeSpan.FromSeconds(3);

    public async Task<(IReadOnlyList<string> Records, string? Error)> LookupTxtAsync(string hostname, CancellationToken cancellationToken)
    {
        var servers = GetSystemDnsServers();
        if (servers.Count == 0)
        {
            return ([], "No reachable DNS resolver configured in this runtime environment.");
        }

        byte[] query = BuildTxtQuery(hostname);
        string? lastError = null;

        foreach (var server in servers.Take(3))
        {
            try
            {
                using var udp = new UdpClient(server.AddressFamily);
                udp.Client.ReceiveTimeout = (int)QueryTimeout.TotalMilliseconds;
                udp.Client.SendTimeout = (int)QueryTimeout.TotalMilliseconds;

                using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                cts.CancelAfter(QueryTimeout);

                var endpoint = new IPEndPoint(server, 53);
                await udp.SendAsync(query, endpoint, cts.Token);
                var result = await udp.ReceiveAsync(cts.Token);
                return (ParseTxtRecords(result.Buffer), null);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                lastError = $"DNS lookup timed out contacting {server}.";
            }
            catch (SocketException ex)
            {
                lastError = $"DNS resolver {server} unreachable ({ex.SocketErrorCode}).";
            }
        }

        return ([], lastError ?? "DNS lookup failed.");
    }

    private static List<IPAddress> GetSystemDnsServers()
    {
        var addresses = new List<IPAddress>();
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up)
                {
                    continue;
                }

                foreach (var dns in nic.GetIPProperties().DnsAddresses)
                {
                    if (dns.AddressFamily is AddressFamily.InterNetwork or AddressFamily.InterNetworkV6 && !addresses.Contains(dns))
                    {
                        addresses.Add(dns);
                    }
                }
            }
        }
        catch
        {
            // Fall through to empty list; caller reports honest DNS unavailability.
        }

        return addresses;
    }

    private static byte[] BuildTxtQuery(string hostname)
    {
        using var ms = new MemoryStream();
        Span<byte> txId = stackalloc byte[2];
        RandomNumberGenerator.Fill(txId);
        ms.Write(txId);
        // Flags: RD=1 (recursion desired)
        ms.Write([0x01, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00]);

        foreach (string label in hostname.Trim().TrimEnd('.').Split('.'))
        {
            byte[] labelBytes = Encoding.ASCII.GetBytes(label);
            if (labelBytes.Length is 0 or > 63)
            {
                continue;
            }

            ms.WriteByte((byte)labelBytes.Length);
            ms.Write(labelBytes);
        }

        ms.WriteByte(0x00);
        ms.WriteByte((byte)(TypeTxt >> 8));
        ms.WriteByte((byte)(TypeTxt & 0xFF));
        ms.WriteByte((byte)(ClassIn >> 8));
        ms.WriteByte((byte)(ClassIn & 0xFF));
        return ms.ToArray();
    }

    private static List<string> ParseTxtRecords(byte[] response)
    {
        var records = new List<string>();
        if (response.Length < 12)
        {
            return records;
        }

        int qdCount = (response[4] << 8) | response[5];
        int anCount = (response[6] << 8) | response[7];
        int offset = 12;

        for (int i = 0; i < qdCount; i++)
        {
            offset = SkipName(response, offset);
            if (offset < 0 || offset + 4 > response.Length) { return records; }
            offset += 4;
        }

        for (int i = 0; i < anCount; i++)
        {
            offset = SkipName(response, offset);
            if (offset < 0 || offset + 10 > response.Length) { return records; }

            ushort type = (ushort)((response[offset] << 8) | response[offset + 1]);
            ushort rdLen = (ushort)((response[offset + 8] << 8) | response[offset + 9]);
            offset += 10;
            if (offset + rdLen > response.Length) { return records; }

            if (type == TypeTxt)
            {
                var sb = new StringBuilder();
                int end = offset + rdLen;
                int p = offset;
                while (p < end)
                {
                    int chunkLen = response[p++];
                    if (p + chunkLen > end) { break; }
                    sb.Append(Encoding.UTF8.GetString(response, p, chunkLen));
                    p += chunkLen;
                }

                if (sb.Length > 0)
                {
                    records.Add(sb.ToString());
                }
            }

            offset += rdLen;
        }

        return records;
    }

    private static int SkipName(byte[] buffer, int offset)
    {
        int safety = 0;
        while (offset < buffer.Length && safety++ < 128)
        {
            byte len = buffer[offset];
            if (len == 0) { return offset + 1; }
            if ((len & 0xC0) == 0xC0) { return offset + 2; }
            offset += 1 + len;
        }

        return -1;
    }
}
