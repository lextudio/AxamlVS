using System;
using System.ComponentModel.Composition;
using AvaloniaVS.Models;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Utilities;
using AvaloniaVS.Services;

namespace AvaloniaVS.IntelliSense
{
    /// <summary>
    /// Registers a <see cref="XamlCompletionCommandHandler"/> with newly-created text views.
    /// </summary>
    [Name("Avalonia XAML manupulator")]
    [ContentType("xml")]
    [Export(typeof(IWpfTextViewCreationListener))]
    [TextViewRole(PredefinedTextViewRoles.Editable)]
    [TextViewRole(PredefinedTextViewRoles.PrimaryDocument)]
    internal sealed class XamlTextViewCreationListener : IWpfTextViewCreationListener
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly IAvaloniaVSSettings _settings;

        [ImportingConstructor]
        public XamlTextViewCreationListener(
            [Import(typeof(SVsServiceProvider))] IServiceProvider serviceProvider,
            IAvaloniaVSSettings settings)
        {
            _serviceProvider = serviceProvider;
            _settings = settings;
        }

        public void TextViewCreated(IWpfTextView textView)
        {
            // If the buffer contains Avalonia XAML, register a manipulator on it (unless LSP takes over).
            if (textView.TextBuffer.Properties.ContainsProperty(typeof(XamlBufferMetadata)))
            {
                if (!(_settings != null && _settings.UseLanguageServerForXaml && LanguageServerManager.IsConnected))
                {
                    new XamlTextManipulatorRegistrar(textView);
                }
            }
        }
    }
}
