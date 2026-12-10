using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace PharmaCore.Protocol
{
    public static class Wire
    {
        private const int MaxBytes = 4096;
        public const string NoticePrefix = "NOTICE|";
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);

        public static string CreateNotice(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
                throw new ArgumentException("Enter a stock announcement.");
            string frame = NoticePrefix + message.Trim();
            if (Utf8.GetByteCount(frame) > MaxBytes)
                throw new ArgumentException("Announcement exceeds the 4096-byte frame limit.");
            return frame;
        }

        public static async Task SendAsync(NetworkStream stream,
            SemaphoreSlim writeGate, string text, CancellationToken token)
        {
            byte[] body = Utf8.GetBytes(text);
            if (body.Length < 1 || body.Length > MaxBytes)
                throw new InvalidDataException("Frame size");
            int size = IPAddress.HostToNetworkOrder(body.Length);
            byte[] head = BitConverter.GetBytes(size);
            await writeGate.WaitAsync(token).ConfigureAwait(false);
            try
            {
                await stream.WriteAsync(head, 0, 4, token)
                            .ConfigureAwait(false);
                await stream.WriteAsync(body, 0, body.Length, token)
                            .ConfigureAwait(false);
            }
            finally { writeGate.Release(); }
        }

        private static async Task<bool> FillAsync(NetworkStream stream,
            byte[] buffer, bool allowEnd, CancellationToken token)
        {
            int offset = 0;
            while (offset < buffer.Length)
            {
                int n = await stream.ReadAsync(buffer, offset,
                    buffer.Length - offset, token).ConfigureAwait(false);
                if (n == 0)
                {
                    if (allowEnd && offset == 0) return false;
                    throw new EndOfStreamException("Incomplete frame");
                }
                offset += n;
            }
            return true;
        }

        public static async Task<string> ReceiveAsync(
            NetworkStream stream, CancellationToken token)
        {
            var head = new byte[4];
            bool present = await FillAsync(stream, head, true, token)
                                 .ConfigureAwait(false);
            if (!present) return null;

            int size = IPAddress.NetworkToHostOrder(
                BitConverter.ToInt32(head, 0));
            if (size < 1 || size > MaxBytes)
                throw new InvalidDataException("Invalid frame size");

            var body = new byte[size];
            await FillAsync(stream, body, false, token)
                .ConfigureAwait(false);
            return Utf8.GetString(body);
        }
    }
}
