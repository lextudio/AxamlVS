using System.ComponentModel.Composition;
using Microsoft.VisualStudio.LanguageServer.Client;
using Microsoft.VisualStudio.Utilities;

namespace AvaloniaVS.Services
{
    /// <summary>
    /// Defines the "AvaloniaXaml" content type used for .axaml and .paml files.
    /// Derives from "xml" so existing XML-based MEF providers keep working,
    /// and from <see cref="CodeRemoteContentDefinition.CodeRemoteContentTypeName"/> ("code")
    /// so VS's LSP host activates <see cref="AxamlLanguageClient"/> for these files.
    /// </summary>
    internal static class AvaloniaXamlContentTypeDefinition
    {
        [Export]
        [Name("AvaloniaXaml")]
        [BaseDefinition(CodeRemoteContentDefinition.CodeRemoteContentTypeName)]
        [BaseDefinition("xml")]
        internal static ContentTypeDefinition AvaloniaXamlContentType { get; set; }

        [Export]
        [FileExtension(".axaml")]
        [ContentType("AvaloniaXaml")]
        internal static FileExtensionToContentTypeDefinition AxamlExtension { get; set; }

        [Export]
        [FileExtension(".paml")]
        [ContentType("AvaloniaXaml")]
        internal static FileExtensionToContentTypeDefinition PamlExtension { get; set; }
    }
}
