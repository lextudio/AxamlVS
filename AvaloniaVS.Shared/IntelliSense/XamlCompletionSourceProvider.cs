using System.ComponentModel.Composition;
using AvaloniaVS.Models;
using AvaloniaVS.Shared.IntelliSense;
using Microsoft.VisualStudio.Language.Intellisense;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Utilities;
using AvaloniaVS.Services;

namespace AvaloniaVS.IntelliSense
{
    [Export(typeof(ICompletionSourceProvider))]
    [ContentType("xml")]
    [Name("Avalonia XAML Completion")]
    internal class XamlCompletionSourceProvider : ICompletionSourceProvider
    {
        [ImportingConstructor]
        public XamlCompletionSourceProvider([Import] CompletionEngineSource completionEngineSource, [Import] IAvaloniaVSSettings settings)
        {
            _completionEngineSource = completionEngineSource;
            _settings = settings;
        }
        private readonly CompletionEngineSource _completionEngineSource;
        private readonly IAvaloniaVSSettings _settings;

        public ICompletionSource TryCreateCompletionSource(ITextBuffer textBuffer)
        {
            if (_settings != null && _settings.UseLanguageServerForXaml && LanguageServerManager.IsConnected)
            {
                return null;
            }

            if (textBuffer.Properties.ContainsProperty(typeof(XamlBufferMetadata)))
            {
                return new XamlCompletionSource(textBuffer, _completionEngineSource);
            }

            return null;
        }
    }
}
