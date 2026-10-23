using System.Text;
using Crapnet.Domain.Networking;

namespace Crapnet.Infrastructure.Capture;

public static class HttpPacketParser
{
    private static readonly string[] HttpMethods = ["GET ", "POST ", "PUT ", "DELETE ", "HEAD ", "OPTIONS ", "PATCH "];

    public static bool TryParse(ReadOnlySpan<byte> payload, ushort srcPort, ushort dstPort, out HttpInfo httpInfo)
    {
        httpInfo = default;

        if (payload.Length < 10) return false;

        string headerText = Encoding.ASCII.GetString(payload[..Math.Min(payload.Length, 1024)]);

        if (headerText.StartsWith("HTTP/1.1 ") || headerText.StartsWith("HTTP/1.0 "))
        {
            // HTTP Response
            var firstLineEnd = headerText.IndexOf("\r\n", StringComparison.Ordinal);
            if (firstLineEnd < 0) firstLineEnd = headerText.Length;

            var firstLine = headerText[..firstLineEnd];
            var parts = firstLine.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);

            string status = parts.Length > 1 ? parts[1] : "Response";
            string reason = parts.Length > 2 ? parts[2] : "";

            httpInfo = new HttpInfo(IsRequest: false, MethodOrStatus: status, PathOrReason: reason, Host: string.Empty);
            return true;
        }

        foreach (var method in HttpMethods)
        {
            if (headerText.StartsWith(method, StringComparison.Ordinal))
            {
                // HTTP Request
                var firstLineEnd = headerText.IndexOf("\r\n", StringComparison.Ordinal);
                if (firstLineEnd < 0) firstLineEnd = headerText.Length;

                var firstLine = headerText[..firstLineEnd];
                var parts = firstLine.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);

                string path = parts.Length > 1 ? parts[1] : "/";
                string host = ExtractHeader(headerText, "Host:");

                httpInfo = new HttpInfo(IsRequest: true, MethodOrStatus: method.TrimEnd(), PathOrReason: path, Host: host);
                return true;
            }
        }

        return false;
    }

    private static string ExtractHeader(string headerText, string headerName)
    {
        var index = headerText.IndexOf(headerName, StringComparison.OrdinalIgnoreCase);
        if (index < 0) return string.Empty;

        var start = index + headerName.Length;
        var end = headerText.IndexOf("\r\n", start, StringComparison.Ordinal);
        if (end < 0) end = headerText.Length;

        return headerText[start..end].Trim();
    }
}
