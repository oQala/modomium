using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Modomium.Net
{
    /// <summary>
    /// Download that gives up when stalled: the transfer runs on a thread of its own and copies through
    /// <see cref="Copy"/>, which counts the bytes; the caller waits and throws a <see cref="System.TimeoutException"/>
    /// when nothing arrives for <see cref="StallSeconds"/> (the wait for the headers included). A stalled transfer is
    /// left behind without being waited for: closing its stream may block too, the failure is reported at once.
    /// </summary>
    internal sealed class StallWatch
    {
        public const int StallSeconds = 60;
        private const int PollMilliseconds = 1000;

        private long m_bytes;

        /// <summary>Runs <paramref name="transfer"/> and waits for its end; rethrows its exception.</summary>
        public static void Run(System.Action<StallWatch> transfer)
        {
            var watch = new StallWatch();
            Task task = Task.Run(() => transfer(watch));
            long seen = 0;
            System.DateTime moved = System.DateTime.UtcNow;
            while (!((System.IAsyncResult)task).AsyncWaitHandle.WaitOne(PollMilliseconds))
            {
                long bytes = Interlocked.Read(ref watch.m_bytes);
                if (bytes != seen)
                {
                    seen = bytes;
                    moved = System.DateTime.UtcNow;
                }
                else if ((System.DateTime.UtcNow - moved).TotalSeconds >= StallSeconds)
                    throw new System.TimeoutException($"no data received for {StallSeconds} s");
            }
            task.GetAwaiter().GetResult();
        }

        /// <summary>Copies <paramref name="input"/>; <paramref name="progress"/> (optional) gets the total so far.</summary>
        public void Copy(Stream input, Stream output, System.Action<long> progress = null)
        {
            var buffer = new byte[81920];
            int read;
            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                output.Write(buffer, 0, read);
                long total = Interlocked.Add(ref m_bytes, read);
                progress?.Invoke(total);
            }
        }
    }
}
