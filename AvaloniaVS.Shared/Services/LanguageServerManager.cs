using System;
using Serilog;

namespace AvaloniaVS.Services
{
    /// <summary>
    /// Lightweight LSP availability helper used by guarded providers.
    /// The real language-server client should call <see cref="SetConnected(bool)"/> when state changes.
    /// </summary>
    public static class LanguageServerManager
    {
        private static bool _isConnected;

        public static bool IsConnected => _isConnected;

        public static event EventHandler Connected;
        public static event EventHandler Disconnected;

        public static void SetConnected(bool connected)
        {
            if (_isConnected == connected)
                return;

            _isConnected = connected;
            try
            {
                Log.Logger.Information("LanguageServerManager: SetConnected={Connected}", connected);
            }
            catch
            {
                // best effort logging
            }
            if (connected)
                Connected?.Invoke(null, EventArgs.Empty);
            else
                Disconnected?.Invoke(null, EventArgs.Empty);
        }
    }
}
