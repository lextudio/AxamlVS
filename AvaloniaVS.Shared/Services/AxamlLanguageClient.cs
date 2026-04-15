using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.LanguageServer.Client;
using Microsoft.VisualStudio.Threading;
using Microsoft.VisualStudio.Utilities;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Serilog;

namespace AvaloniaVS.Services
{
    // Language client that launches the bundled AXSG server (stdio).
    // Exported as an ILanguageClient so Visual Studio will host it and activate the server
    // for documents with ContentType "AvaloniaXaml" (defined in AvaloniaXamlContentTypeDefinition).
    [Export(typeof(ILanguageClient))]
    [ContentType("AvaloniaXaml")]
    public sealed class AxamlLanguageClient : ILanguageClient
    {
        private static readonly object s_lock = new object();
        private static bool s_active;

        public static bool IsActive
        {
            get
            {
                lock (s_lock) { return s_active; }
            }
            private set
            {
                var raise = false;
                lock (s_lock)
                {
                    if (s_active != value)
                    {
                        s_active = value;
                        raise = true;
                    }
                }

                if (raise)
                    ActiveChanged?.Invoke(null, EventArgs.Empty);
            }
        }

        // Event other components can subscribe to for activation changes.
        public static event EventHandler ActiveChanged;

        public string Name => "Avalonia XAML Language Server (AXSG)";
        public IEnumerable<string> ConfigurationSections => null;
        public object InitializationOptions => null;
        public IEnumerable<string> FilesToWatch => new[] { "**/*.axaml", "**/*.xaml", "**/*.paml" };

        public event AsyncEventHandler<EventArgs> StartAsync;
        public event AsyncEventHandler<EventArgs> StopAsync;

        // Lightweight diagnostics helper: write to Serilog when available and always write
        // to the Avalonia Diagnostics output pane (fallback so messages appear even
        // when Serilog hasn't been initialized yet).
        private void DiagInfo(string format, params object[] args)
        {
            try { Log.Logger.Information(format, args); } catch { }
            try { WriteToOutputPane(string.Format(format, args)); } catch { }
        }

        private void DiagWarn(string format, params object[] args)
        {
            try { Log.Logger.Warning(format, args); } catch { }
            try { WriteToOutputPane("WARN: " + string.Format(format, args)); } catch { }
        }

        private void DiagError(string format, params object[] args)
        {
            try { Log.Logger.Error(format, args); } catch { }
            try { WriteToOutputPane("ERROR: " + string.Format(format, args)); } catch { }
        }

        private void WriteToOutputPane(string message)
        {
            try
            {
                ThreadHelper.JoinableTaskFactory.Run(async () =>
                {
                    await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                    var output = Package.GetGlobalService(typeof(SVsOutputWindow)) as IVsOutputWindow;
                    if (output == null) return;
                    var paneGuid = new Guid("DC845612-459C-485C-8157-71BC39C9A044");
                    try { ErrorHandler.ThrowOnFailure(output.CreatePane(paneGuid, "Avalonia Diagnostics", 1, 1)); } catch { }
                    if (output.GetPane(paneGuid, out var pane) == 0 && pane != null)
                    {
                        if (pane is IVsOutputWindowPaneNoPump noPump)
                            noPump.OutputStringNoPump(message + Environment.NewLine);
                        else
                            ErrorHandler.ThrowOnFailure(pane.OutputStringThreadSafe(message + Environment.NewLine));
                    }
                });
            }
            catch { }
        }

        public Task OnLoadedAsync()
        {
            DiagInfo("AxamlLanguageClient: OnLoaded");
            // Signal to the Visual Studio LSP host that the language client is ready to be activated.
            return RaiseStartAsync();
        }

        public bool ShowNotificationOnInitializeFailed => false;

        public Task<InitializationFailureContext?> OnServerInitializeFailedAsync(ILanguageClientInitializationInfo info)
        {
            DiagWarn("AxamlLanguageClient: server initialize failed");
            IsActive = false;
            LanguageServerManager.SetConnected(false);
            return Task.FromResult<InitializationFailureContext?>(null);
        }

        public Task OnServerInitializedAsync()
        {
            DiagInfo("AxamlLanguageClient: server initialized");
            IsActive = true;
            LanguageServerManager.SetConnected(true);
            return Task.CompletedTask;
        }

        // Backwards/alternate signature that some ILanguageClient versions expect.
        public Task OnServerInitializedAsync(ILanguageClientInitializationInfo info) => OnServerInitializedAsync();

        // ActivateAsync is called by VS to obtain the stdio streams to the language server.
        public async Task<Connection> ActivateAsync(CancellationToken token)
        {
            try
            {
                var assemblyDir = Path.GetDirectoryName(typeof(AxamlLanguageClient).Assembly.Location) ?? string.Empty;

                var candidates = new[]
                {
                    Path.Combine(assemblyDir, "XamlToCSharpGenerator.LanguageServer.exe"),
                    Path.Combine(assemblyDir, "XamlToCSharpGenerator.LanguageServer.dll"),
                    Path.Combine(assemblyDir, "Avalonia.LanguageServer.exe"),
                    Path.Combine(assemblyDir, "Axaml.LanguageServer.exe"),
                    Path.Combine(assemblyDir, "axaml-language-server.exe")
                };

                var exe = Array.Find(candidates, File.Exists);

                // Also check a LanguageServer subfolder next to the extension assembly
                if (exe == null)
                {
                    try
                    {
                        var subFolder = Path.Combine(assemblyDir, "LanguageServer");
                        var subCandidates = new[]
                        {
                            Path.Combine(subFolder, "XamlToCSharpGenerator.LanguageServer.exe"),
                            Path.Combine(subFolder, "XamlToCSharpGenerator.LanguageServer.dll")
                        };
                        exe = Array.Find(subCandidates, File.Exists);
                    }
                    catch { }
                }

                // Fallback: any file that looks like a language-server (exe or dll) anywhere under the extension folder
                if (exe == null)
                {
                    try
                    {
                        var files = Directory.GetFiles(assemblyDir, "*LanguageServer*.exe", SearchOption.AllDirectories);
                        if (files.Length == 0)
                            files = Directory.GetFiles(assemblyDir, "*LanguageServer*.dll", SearchOption.AllDirectories);

                        if (files.Length > 0)
                            exe = files[0];
                    }
                    catch (Exception ex)
                    {
                        DiagWarn("AxamlLanguageClient: recursive search for language server files failed, falling back to non-recursive search: {0}", ex.Message);
                        try
                        {
                            var files = Directory.GetFiles(assemblyDir, "*LanguageServer*.exe");
                            if (files.Length == 0)
                                files = Directory.GetFiles(assemblyDir, "*LanguageServer*.dll");
                            if (files.Length > 0)
                                exe = files[0];
                        }
                        catch { }
                    }
                }

                if (exe == null)
                {
                    DiagWarn("AxamlLanguageClient: bundled server not found in {0}", assemblyDir);
                    LanguageServerManager.SetConnected(false);
                    return null;
                }

                ProcessStartInfo psi;
                if (string.Equals(Path.GetExtension(exe), ".dll", StringComparison.OrdinalIgnoreCase))
                {
                    psi = new ProcessStartInfo("dotnet", '"' + exe + '"')
                    {
                        RedirectStandardInput = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                }
                else
                {
                    psi = new ProcessStartInfo(exe)
                    {
                        RedirectStandardInput = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                }

                // Helpful diagnostics for debugging startup issues
                DiagInfo("AxamlLanguageClient: launching bundled server {0}", exe);
                DiagInfo("AxamlLanguageClient: process start info: {0} {1}", psi.FileName, psi.Arguments);

                var process = new Process { StartInfo = psi, EnableRaisingEvents = true };
                process.Exited += (s, e) =>
                {
                    try
                    {
                        DiagInfo("AxamlLanguageClient: server exited (pid={0})", process.Id);
                    }
                    catch { }
                    IsActive = false;
                    LanguageServerManager.SetConnected(false);
                    _ = RaiseStopAsync();
                };

                DiagInfo("AxamlLanguageClient: starting process {0} {1}", psi.FileName, psi.Arguments);
                var started = false;
                try
                {
                    started = process.Start();
                }
                catch (Exception ex)
                {
                    DiagError("AxamlLanguageClient: exception starting process {0}: {1}", exe, ex.Message);
                    DiagError(ex.ToString());
                }

                if (!started)
                {
                    DiagError("AxamlLanguageClient: failed to start language server {0}", exe);
                    return null;
                }

                DiagInfo("AxamlLanguageClient: started server (pid={0})", process.Id);
                IsActive = true;

                // Drain stderr to the log for diagnostics.
                _ = Task.Run(async () =>
                {
                    try
                    {
                        using var sr = process.StandardError;
                        var buf = new char[4096];
                        while (!sr.EndOfStream)
                        {
                            var read = await sr.ReadAsync(buf, 0, buf.Length).ConfigureAwait(false);
                            if (read > 0)
                                DiagWarn("AXSG stderr: {0}", new string(buf, 0, read));
                        }
                    }
                    catch (Exception ex)
                    {
                        DiagWarn("AxamlLanguageClient: error reading stderr: {0}", ex.Message);
                    }
                });

                // Return the raw streams for VS LSP host to wire JSON-RPC on top of.
                var reader = process.StandardOutput.BaseStream;
                var writer = process.StandardInput.BaseStream;
                return new Connection(reader, writer);
            }
            catch (Exception ex)
            {
                DiagError("AxamlLanguageClient: ActivateAsync failed: {0}", ex.Message);
                DiagError(ex.ToString());
                IsActive = false;
                LanguageServerManager.SetConnected(false);
                return null;
            }
        }

        private Task RaiseStartAsync() => StartAsync?.InvokeAsync(this, EventArgs.Empty) ?? Task.CompletedTask;
        private Task RaiseStopAsync() => StopAsync?.InvokeAsync(this, EventArgs.Empty) ?? Task.CompletedTask;
    }
}
