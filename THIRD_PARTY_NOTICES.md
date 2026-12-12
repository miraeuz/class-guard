# Third-party notices

The repository owner's reservation of rights applies to original ClassroomGuard material. The following items have separate notices.

| Distributed material | Notice |
| --- | --- |
| DejaVu Sans and DejaVu Sans Bold, used to render reports offline | [DejaVu font notices](src/Reports/Fonts/LICENSE.txt) |
| KaTeX rendering assets and bundled math fonts in the student test page | [Vendored KaTeX notice](src/StudentShell.Windows/TestAssets/KATEX-LICENSE.txt). Keep the upstream notices with the files. |

NuGet restores dependencies for the Windows desktop, service and reporting workloads, including WebView2, Microsoft.Data.Sqlite and its native SQLite dependencies, PDFsharp, Microsoft.Extensions libraries and System.Management. The Linux hosts restore Avalonia and its rendering dependencies. Playwright is a development dependency. Refer to each resolved package's license, notices and redistributed native assets when packaging. Retain notices supplied by those packages when distributing a binary release.
