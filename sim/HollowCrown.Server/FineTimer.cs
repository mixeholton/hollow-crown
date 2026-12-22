using System;
using System.Runtime.InteropServices;

namespace HollowCrown.Server
{
    /// <summary>
    /// While it is held, short sleeps are short on Windows too: there a <c>Thread.Sleep(2)</c> otherwise lasts until
    /// the system's next 15.6 ms beat, which had the match tick 30 to 47 ms apart instead of 33. Elsewhere it does nothing.
    /// </summary>
    public sealed class FineTimer : IDisposable
    {
        private const uint Milliseconds = 1;
        private bool _held;

        public FineTimer()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) _held = TimeBeginPeriod(Milliseconds) == 0;
        }

        public void Dispose()
        {
            if (!_held) return;
            _held = false;
            TimeEndPeriod(Milliseconds);
        }

        [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
        private static extern uint TimeBeginPeriod(uint period);

        [DllImport("winmm.dll", EntryPoint = "timeEndPeriod")]
        private static extern uint TimeEndPeriod(uint period);
    }
}
