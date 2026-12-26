using System;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Threading;

namespace ForeverNote.Core.Data
{
    public static class UniqueIdentifier
    {
        private static readonly byte[] Process = RandomNumberGenerator.GetBytes(5);
        private static int _counter = RandomNumberGenerator.GetInt32(0x1000000);

        /// <summary>
        /// 24 hex characters that sort by creation time: seconds, a random value per process, a counter.
        /// Same layout as the MongoDB ObjectIds used before, so old and new ids mix.
        /// </summary>
        public static string New
        {
            get
            {
                Span<byte> id = stackalloc byte[12];
                Span<byte> counter = stackalloc byte[4];
                BinaryPrimitives.WriteUInt32BigEndian(id, (uint)DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                Process.CopyTo(id[4..]);
                BinaryPrimitives.WriteInt32BigEndian(counter, Interlocked.Increment(ref _counter));
                counter[1..].CopyTo(id[9..]);
                return Convert.ToHexStringLower(id);
            }
        }
    }
}
