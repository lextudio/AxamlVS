# Migrate AxamlVS XAML features to the AXSG Language Server

Context
-------

We have added the XamlToCSharpGenerator (AXSG) repository as a submodule at `external/axsg`.
AXSG provides a language server that implements modern XAML language features (completion, diagnostics, code actions, hover, generation). To avoid duplication and conflicts we should disable overlapping legacy AxamlVS handlers and delegate XAML language responsibilities to the AXSG LSP when available.

Goals
-----

- Disable or guard legacy AxamlVS language features that overlap with the AXSG language server.
- Provide a clear migration path and feature flags so users can opt-out/back to legacy behavior.
- Surface a friendly welcome message when AXSG is active and document the change for contributors.

Immediate candidates to disable (replace with AXSG LSP)
----------------------------------------------------

1) XAML completion / IntelliSense (delegate to `textDocument/completion`) ✅ DONE
	- Key files: [AvaloniaVS.Shared/IntelliSense/XamlCompletionSource.cs](AvaloniaVS.Shared/IntelliSense/XamlCompletionSource.cs), [AvaloniaVS.Shared/IntelliSense/XamlCompletionSourceProvider.cs](AvaloniaVS.Shared/IntelliSense/XamlCompletionSourceProvider.cs), [AvaloniaVS.Shared/IntelliSense/XamlCompletion.cs](AvaloniaVS.Shared/IntelliSense/XamlCompletion.cs), [AvaloniaVS.Shared/IntelliSense/XamlCompletionHandlerProvider.cs](AvaloniaVS.Shared/IntelliSense/XamlCompletionHandlerProvider.cs), [AvaloniaVS.Shared/IntelliSense/XamlCompletionCommandHandler.cs](AvaloniaVS.Shared/IntelliSense/XamlCompletionCommandHandler.cs)
	- Status: Guards in `XamlCompletionSourceProvider.TryCreateCompletionSource` and `XamlCompletionHandlerProvider.VsTextViewCreated` skip legacy providers when `UseLanguageServerForXaml && LanguageServerManager.IsConnected`.

2) Diagnostics / Error tagging (delegate to `textDocument/publishDiagnostics`) ✅ DONE
	- Key files: [AvaloniaVS.Shared/IntelliSense/XamlErrorTagger.cs](AvaloniaVS.Shared/IntelliSense/XamlErrorTagger.cs), [AvaloniaVS.Shared/IntelliSense/XamlErrorTaggerProvider.cs](AvaloniaVS.Shared/IntelliSense/XamlErrorTaggerProvider.cs), [AvaloniaVS.Shared/IntelliSense/XamlErrorTableEntry.cs](AvaloniaVS.Shared/IntelliSense/XamlErrorTableEntry.cs)
	- Status: Guard in `XamlErrorTaggerProvider.CreateTagger` skips legacy tagger when LSP is connected.

3) Suggested actions / code fixes ✅ DONE
	- Key folder: [AvaloniaVS.Shared/SuggestedActions](AvaloniaVS.Shared/SuggestedActions)
	- Status: Guard in `SuggestedActionsSourceProvider.CreateSuggestedActionsSource` skips legacy actions when LSP is connected.

4) Paste handlers and XAML transforms ✅ DONE
	- Key files: [AvaloniaVS.Shared/IntelliSense/XamlPasteCommandHandler.cs](AvaloniaVS.Shared/IntelliSense/XamlPasteCommandHandler.cs), [AvaloniaVS.Shared/IntelliSense/XamlTextManipulatorRegistrar.cs](AvaloniaVS.Shared/IntelliSense/XamlTextManipulatorRegistrar.cs)
	- Status: Guard in `XamlCompletionHandlerProvider.VsTextViewCreated` skips `XamlPasteCommandHandler` when LSP is connected.

5) Text view listeners / local text adapters ✅ DONE
	- Key files: [AvaloniaVS.Shared/IntelliSense/XamlTextViewCreationListener.cs](AvaloniaVS.Shared/IntelliSense/XamlTextViewCreationListener.cs), [AvaloniaVS.Shared/IntelliSense/TextChangeAdapter.cs](AvaloniaVS.Shared/IntelliSense/TextChangeAdapter.cs)
	- Status: Guard in `XamlTextViewCreationListener.TextViewCreated` skips `XamlTextManipulatorRegistrar` when LSP is connected. `TextChangeAdapter` is a pure adapter that only supports the completion engine; it is passively unused when the completion engine is not invoked.

6) Snippets ⚠️ NOT FEASIBLE AS ORIGINALLY PLANNED
	- Key area: [AvaloniaVS.Shared/Snippets](AvaloniaVS.Shared/Snippets)
	- Note: VS Code-template snippets are registered via `.pkgdef` at package load time and cannot be conditionally disabled at runtime. They are separate from LSP-provided snippet completions and will coexist. LSP-provided snippet completions (via `textDocument/completion` `InsertTextFormat.Snippet` items) will appear alongside the static pkgdef snippets. This is acceptable behavior — pkgdef snippets serve as a permanent fallback and do not conflict.
	- Action: Leave pkgdef snippets in place. No code change needed.

Conditional / keep-but-monitor
-----------------------------

- Designer / Previewer ([AvaloniaVS.Shared/Views/AvaloniaDesigner.xaml](AvaloniaVS.Shared/Views/AvaloniaDesigner.xaml), [AvaloniaVS.Shared/Services/PreviewerProcess.cs](AvaloniaVS.Shared/Services/PreviewerProcess.cs)) — the live designer is not strictly an LSP concern; keep unless AXSG adds designer-specific capabilities.
- Project system integration ([ProjectSystem/AvaloniaProject.cs](ProjectSystem/AvaloniaProject.cs), [AvaloniaVS.Shared/Services/VsProjectAssembliesProvider.cs](AvaloniaVS.Shared/Services/VsProjectAssembliesProvider.cs)) — keep, but ensure integration points (references, generated files) work with generator output.

Implementation checklist
------------------------

1. Feature flag + settings ✅ DONE
	- `UseLanguageServerForXaml` (default: true) in [AvaloniaVS.Shared/Services/AvaloniaVSSettings.cs](AvaloniaVS.Shared/Services/AvaloniaVSSettings.cs).
	- Exposed via Tools → Options (Avalonia) in [AvaloniaVS.Shared/Views/OptionsView.xaml](AvaloniaVS.Shared/Views/OptionsView.xaml).

2. LSP availability detection ✅ DONE
	- `LanguageServerManager.IsConnected` in [AvaloniaVS.Shared/Services/LanguageServerManager.cs](AvaloniaVS.Shared/Services/LanguageServerManager.cs).
	- Set to `true` in `AxamlLanguageClient.OnServerInitializedAsync` (after full LSP handshake) and `false` on failure or process exit.

3. Guard registrations ✅ DONE
	- All legacy providers listed above are guarded.
	- Note: Providers created before LSP connects retain legacy behavior for that session. This is intentional — dynamic teardown of already-attached providers is complex and out of scope.

4. Surface welcome message ✅ DONE
	- [AvaloniaVS.Shared/Services/LanguageServerNotifier.cs](AvaloniaVS.Shared/Services/LanguageServerNotifier.cs) shows a one-time dialog on first LSP connection.
	- Instantiated in `AvaloniaPackage.InitializeAsync`.

5. Validation and tests ❌ TODO
	- Manual tests: open XAML, verify completions and diagnostics come from AXSG (turn flag on/off to test fallback).
	- Add integration tests asserting providers are not registered when LSP is active.

6. Rollout ❌ TODO
	- Ship guarded changes behind the feature flag; monitor for regressions; flip default to true once stable.

Known design constraints
------------------------

- **ContentType breadth**: `AxamlLanguageClient` is registered for `ContentType("xml")`. This activates the AXSG language server for all XML files in VS, not just Avalonia XAML. The server is responsible for filtering by workspace/file type. If this causes performance issues, consider registering a custom Avalonia XAML content type and mapping `.axaml`/`.paml`/`.xaml` (in Avalonia projects) to it via the editor factory.
- **Provider activation race**: Providers guard on `LanguageServerManager.IsConnected` at the moment of view/buffer creation. If a view is opened before the LSP handshake completes, the legacy provider attaches. This is acceptable for initial rollout; a future improvement could hook `LanguageServerManager.Connected` to refresh open views.
- **`FilesToWatch`**: `AxamlLanguageClient` returns XAML glob patterns (`**/*.axaml`, `**/*.xaml`, `**/*.paml`) so the server receives file-system change notifications for XAML files.

Welcome message
---------------

"Avalonia XAML Language Server active — The XAML language features (completions, diagnostics, and code actions) are now provided by the XamlToCSharpGenerator language server (AXSG). Legacy inline providers are disabled to avoid duplicate behavior. To revert, open Tools → Options → Avalonia and disable 'Use AXSG Language Server'."

Verification checklist (manual)
------------------------------

- [ ] Start Visual Studio with the extension and ensure AXSG LSP client connects.
- [ ] Open a XAML file and verify completions are provided and match AXSG output.
- [ ] Introduce a XAML error and confirm diagnostics appear from LSP and the error list.
- [ ] Test paste / transform commands and confirm server-driven behavior when available.
- [ ] Toggle `UseLanguageServerForXaml` to validate fallback behavior.
- [ ] Confirm welcome dialog appears on first connect and is suppressed on subsequent connects.

Notes and rationale
-------------------

- Prefer guarding providers rather than deleting code so we can roll back quickly.
- Keep the designer and project-system features unless AXSG explicitly replaces them.
- Communicate the change in the extension UI so users understand why behavior changed.
- Snippets are not a migration blocker: static pkgdef snippets coexist fine with LSP snippet completions.
