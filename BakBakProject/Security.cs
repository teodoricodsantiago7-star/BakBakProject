using System;
using System.Windows.Forms;

namespace BakBakProject
{
    internal static class IdleGuard
    {
        private static int _lastActive = Environment.TickCount;
        private static int _limitMs;
        private static System.Windows.Forms.Timer _timer;

        private sealed class ActivityFilter : IMessageFilter
        {
            public bool PreFilterMessage(ref Message m)
            {
                switch (m.Msg)
                {
                    case 0x0100:
                    case 0x0102:
                    case 0x0200:
                    case 0x0201:
                    case 0x0204:
                    case 0x020A:
                        _lastActive = Environment.TickCount;
                        break;
                }
                return false;
            }
        }

        public static void SetMinutes(int minutes)
        {
            _limitMs = minutes * 60 * 1000;
        }

        public static void Start(int minutes)
        {
            _limitMs = minutes * 60 * 1000;
            _lastActive = Environment.TickCount;
            Application.AddMessageFilter(new ActivityFilter());

            _timer = new System.Windows.Forms.Timer { Interval = 15000 };
            _timer.Tick += (s, e) =>
            {
                if (Session.Role == UserRole.None) { _lastActive = Environment.TickCount; return; }
                if (unchecked(Environment.TickCount - _lastActive) < _limitMs) return;

                _timer.Stop();
                try { Nav.ForceLogout("inactivity"); }
                catch (Exception) { }
                finally
                {
                    _lastActive = Environment.TickCount;
                    _timer.Start();
                }
            };
            _timer.Start();
        }
    }
}
