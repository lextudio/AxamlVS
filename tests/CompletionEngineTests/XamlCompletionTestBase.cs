using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Avalonia.Ide.CompletionEngine;
using Avalonia.Ide.CompletionEngine.AssemblyMetadata;
using Avalonia.Ide.CompletionEngine.DnlibMetadataProvider;
using Xunit;

namespace CompletionEngineTests
{
    public class FolderAssemblyProvider : IAssemblyProvider
    {
        private readonly string _path;

        public FolderAssemblyProvider(string path)
        {
            _path = path;
        }

        public IEnumerable<string> GetAssemblies()
        {
            HashSet<string> result = new()
            {
                _path
            };

            if (Path.GetDirectoryName(_path) is { } directory)
            {

                // Calculate Referernce path
                var segments = directory.Split('\\', '/');
                var avaloniaPathBuilder = new StringBuilder(1024);
                foreach (var segment in segments)
                {
                    if (string.Equals(segment, "bin", StringComparison.OrdinalIgnoreCase))
                    {
                        avaloniaPathBuilder.Append("obj");
                    }
                    else
                    {
                        avaloniaPathBuilder.Append(segment);
                    }
                    avaloniaPathBuilder.Append(Path.DirectorySeparatorChar);
                }
                avaloniaPathBuilder.Append("Avalonia");
                avaloniaPathBuilder.Append(Path.DirectorySeparatorChar);

                var referencePath = Path.Combine(avaloniaPathBuilder.ToString(), "references");
                var depsPath = Path.Combine(directory,
                    Path.GetFileNameWithoutExtension(_path) + ".deps.json");

                var files = File.Exists(referencePath)
                    ? File.ReadAllLines(referencePath)
                    : (File.Exists(depsPath)
                        ? DepsJsonAssemblyListLoader.ParseFile(depsPath)
                        : Directory.GetFiles(directory).Where(f => f.EndsWith(".dll") || f.EndsWith(".exe"))
                        );

                // Debug: list raw candidate files discovered
                List<string> fileList;
                try
                {
                    fileList = files.ToList();
                    Console.WriteLine("[TEST-DEBUG] FolderAssemblyProvider: raw candidate files:");
                    foreach (var f in fileList)
                    {
                        Console.WriteLine("[TEST-DEBUG]   " + f);
                    }
                }
                catch
                {
                    fileList = files.ToList();
                }

                // Prefer project/local and lib assemblies over ref assemblies when multiple candidates exist
                var chosenFiles = new List<string>();
                try
                {
                    var groups = fileList.GroupBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase);
                    foreach (var g in groups)
                    {
                        var candidates = g.ToList();
                        string? selected = null;
                        foreach (var c in candidates)
                        {
                            var norm = c.Replace('\\', '/').ToLowerInvariant();
                            if (norm.Contains("/obj/")) { selected = c; break; }
                        }
                        if (selected == null)
                        {
                            selected = candidates.FirstOrDefault(c => c.Replace('\\', '/').ToLowerInvariant().Contains("/lib/"));
                        }
                        if (selected == null)
                        {
                            selected = candidates.FirstOrDefault(c => c.Replace('\\', '/').ToLowerInvariant().Contains("/ref/"));
                        }
                        if (selected == null)
                            selected = candidates.FirstOrDefault();

                        if (selected != null)
                            chosenFiles.Add(selected);
                    }
                }
                catch { chosenFiles = fileList; }

                // Limit loaded assemblies in tests to the core completion engine and test helpers
                var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    Path.GetFileName(typeof(XamlCompletionTestBase).Assembly.Location),
                    "Avalonia.Ide.CompletionEngine.dll",
                    "Avalonia.Ide.CompletionEngine.DnlibMetadataProvider.dll",
                    "dnlib.dll",
                    "TestAssembly1.dll",
                    "TestAssembly2.dll",
                    "Avalonia.Base.dll",
                    "Avalonia.Labs.Controls.dll",
                    "Avalonia.Markup.Xaml.dll",
                    "Avalonia.Markup.dll",
                    "Avalonia.Themes.Fluent.dll",
                    "Avalonia.dll",
                };

                foreach (var file in chosenFiles)
                {
                    var name = Path.GetFileName(file);
                    if (allowed.Contains(name) || name.StartsWith("xunit", StringComparison.OrdinalIgnoreCase) || name.StartsWith("testhost", StringComparison.OrdinalIgnoreCase))
                    {
                        result.Add(file);
                    }
                }

                try
                {
                    Console.WriteLine("[TEST-DEBUG] FolderAssemblyProvider: allowed assemblies after filtering:");
                    foreach (var asm in result)
                    {
                        Console.WriteLine("[TEST-DEBUG]   " + asm);
                    }
                }
                catch { }
            }
            return result;
        }
    }

    public class XamlCompletionTestBase
    {
        private static readonly string Prologue = @"<UserControl xmlns='https://github.com/avaloniaui'
        xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
        xmlns:mc='http://schemas.openxmlformats.org/markup-compatibility/2006'
        xmlns:local='clr-namespace:CompletionEngineTests.Models;assembly=CompletionEngineTests'>".Replace("'", "\"");


        private static Metadata Metadata = InitMetadata();

        private static Metadata InitMetadata()
        {
            var providerPath = typeof(XamlCompletionTestBase).Assembly.GetModules()[0].FullyQualifiedName;
            try
            {
                var folderProvider = new FolderAssemblyProvider(providerPath);
                var candidates = folderProvider.GetAssemblies().ToList();
                Console.WriteLine("[TEST-DEBUG] Metadata initialization - assembly candidates:");
                foreach (var c in candidates)
                    Console.WriteLine("[TEST-DEBUG]   " + c);
            }
            catch { }

            var metadata = new MetadataReader(new DnlibMetadataProvider())
                .GetForTargetAssembly(new FolderAssemblyProvider(providerPath));

            try
            {
                if (metadata != null)
                {
                    Console.WriteLine($"[TEST-DEBUG] Metadata namespaces: {metadata.Namespaces.Count}");
                    int nsCount = 0;
                    foreach (var ns in metadata.Namespaces)
                    {
                        Console.WriteLine($"[TEST-DEBUG]   NS: {ns.Key} ({ns.Value.Count} types)");
                        nsCount++;
                        if (nsCount > 10) break;
                    }
                    try
                    {
                        Console.WriteLine("[TEST-DEBUG] Types starting with 'Se':");
                        foreach (var ns in metadata.Namespaces)
                        {
                            foreach (var kv in ns.Value)
                            {
                                var t = kv.Value;
                                if (!string.IsNullOrEmpty(t.Name) && t.Name.StartsWith("Se", StringComparison.OrdinalIgnoreCase))
                                {
                                    Console.WriteLine($"[TEST-DEBUG]   Type: {t.Name} (Full:{t.FullName}) in ns {ns.Key}");
                                }
                            }
                        }
                    }
                    catch { }
                }
            }
            catch { }

            return metadata!;
        }

        CompletionSet TransformCompletionSet(CompletionSet set)
        {
            if (set == null)
                return null;
            return new CompletionSet
            {
                StartPosition = set.StartPosition - Prologue.Length,
                Completions = set.Completions.Select(c => new Completion(c.DisplayText, c.InsertText, c.Description,
                    c.Kind, c.RecommendedCursorOffset - Prologue.Length)).ToList()
            };
        }

        protected CompletionSet GetCompletionsFor(string xaml, string xamlAfterCursor = "")
        {
            xaml = Prologue + xaml;
            var engine = new CompletionEngine();
            try
            {
                var parser = XmlParser.Parse(xaml + xamlAfterCursor);
                Console.WriteLine("[TEST-DEBUG] XmlParser state: " + parser.ToString());
            }
            catch { }
            var set = engine.GetCompletions(Metadata, xaml + xamlAfterCursor, xaml.Length, Assembly.GetCallingAssembly().GetName().Name);
            var result = TransformCompletionSet(set);

            try
            {
                Console.WriteLine($"[TEST-DEBUG] GetCompletionsFor called. XAML snippet length={xaml.Length} (afterCursor='{xamlAfterCursor}')");
                if (result == null)
                {
                    Console.WriteLine("[TEST-DEBUG]   Result: null");
                }
                else
                {
                    Console.WriteLine($"[TEST-DEBUG]   Result.StartPosition={result.StartPosition}, Count={result.Completions?.Count ?? 0}");
                    if (result.Completions != null)
                    {
                        for (int i = 0; i < result.Completions.Count; i++)
                        {
                            var c = result.Completions[i];
                            Console.WriteLine($"[TEST-DEBUG]     [{i}] Display='{c.DisplayText}' Insert='{c.InsertText}' Kind='{c.Kind}'");
                        }
                    }
                }
            }
            catch { }

            return result;
        }

        protected void AssertSingleCompletionInMiddleOfText(string xaml, string xamlAfterCursor, string typed, string completion)
        {
            var comp = GetCompletionsFor(xaml + typed, xamlAfterCursor);
            if (comp == null)
                throw new Exception("No completions found");

            Assert.True(xaml.Length == comp.StartPosition, $"Invalid completion start position typed: {typed} expected: {completion}");

            Assert.Contains(comp.Completions, c => c.InsertText == completion);

            Assert.Single(comp.Completions, c => c.InsertText == completion);

        }

        protected void AssertSingleCompletion(string xaml, string typed, string completion)
        {
            AssertSingleCompletionInMiddleOfText(xaml, "", typed, completion);
        }
    }
}
