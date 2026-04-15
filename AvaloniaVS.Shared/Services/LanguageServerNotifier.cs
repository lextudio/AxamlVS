using System;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;

namespace AvaloniaVS.Services
{
    /// <summary>
    /// Shows a one-time welcome/info dialog when the AXSG language server connects.
    /// The notifier will respect the `UseLanguageServerForXaml` and `HasSeenLanguageServerWelcome` settings.
    /// </summary>
    internal sealed class LanguageServerNotifier : IDisposable
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly IAvaloniaVSSettings _settings;

        public LanguageServerNotifier(IServiceProvider serviceProvider, IAvaloniaVSSettings settings)
        {
            _serviceProvider = serviceProvider;
            _settings = settings;

            LanguageServerManager.Connected += OnConnected;
            LanguageServerManager.Disconnected += OnDisconnected;
        }

        private void OnDisconnected(object sender, EventArgs e)
        {
            // no-op for now
        }

        private void OnConnected(object sender, EventArgs e)
        {
            try
            {
                ThreadHelper.JoinableTaskFactory.Run(async () =>
                {
                    await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();

                    if (_settings == null)
                        return;

                    if (!_settings.UseLanguageServerForXaml)
                        return;

                    if (_settings.HasSeenLanguageServerWelcome)
                        return;

                    var title = "Avalonia XAML Language Server active";
                    var message = "Avalonia XAML Language Server active — The XAML language features (completions, diagnostics, and code actions) are now provided by the XamlToCSharpGenerator language server (AXSG). Legacy inline providers are disabled to avoid duplicate behavior. To revert, open Tools → Options → Avalonia and disable 'Use AXSG Language Server'.\n\nDo not show this message again?";

                    var result = VsShellUtilities.ShowMessageBox(
                        _serviceProvider,
                        message,
                        title,
                        OLEMSGICON.OLEMSGICON_INFO,
                        OLEMSGBUTTON.OLEMSGBUTTON_YESNO,
                        OLEMSGDEFBUTTON.OLEMSGDEFBUTTON_FIRST);

                    if (result == (int)VSConstants.MessageBoxResult.IDYES)
                    {
                        _settings.HasSeenLanguageServerWelcome = true;
                        _settings.Save();
                    }
                });
            }
            catch
            {
                // Best-effort notification - ignore failures silently.
            }
        }

        public void Dispose()
        {
            LanguageServerManager.Connected -= OnConnected;
            LanguageServerManager.Disconnected -= OnDisconnected;
        }
    }
}
