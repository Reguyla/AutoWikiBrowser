<p align="center">
  <img src="docs/images/Twainlogo.png" alt="Twain logo" width="128">
</p>

<h1 align="center">Twain</h1>

<p align="center">
  A modern MediaWiki editing and automation application.
</p>

Twain is an open-source, semi-automated MediaWiki editor evolved from AutoWikiBrowser (AWB). It builds upon the functionality and history of AutoWikiBrowser while introducing a modern application architecture, an improved user interface, and expanded editing capabilities.

## Key Features

- Semi-automated MediaWiki editing.
- Automated article cleanup and formatting.
- Advanced find and replace capabilities.
- Regular expression support.
- Article list generation and management.
- Configurable general fixes and skip conditions.
- Article alerts and issue detection.
- Custom C# and Visual Basic processing modules.
- Administrative actions for authorized users.
- Section-aware edit summaries.
- Integrated article editing, preview and difference comparison.
- Legacy, Modern Light and Modern Dark interface themes.

## Modernization

Twain represents a substantial modernization of the original AutoWikiBrowser application, including:

- Migration to .NET 10.
- Migration from Windows Forms to Avalonia UI.
- Monaco-based article editor.
- WebView2-based article previews and difference comparisons.
- Roslyn-based custom module compilation.
- Modernized MediaWiki API communication.
- Velopack-based installation and application updates.
- Nerdbank.GitVersioning version management.
- Improved application architecture and exception handling.
- Expanded edit-summary capabilities.
- Individually configurable general fixes.
- Reduced dependence on Wikimedia-specific infrastructure.
- Removal of legacy application statistics collection.
- Expanded automated testing and local diagnostic capabilities.

## System Requirements

The initial release of Twain targets Windows x64.

Twain's modern application architecture provides a foundation for future cross-platform support, including Linux and macOS. These platforms are not officially supported by the initial release.

## Download and Installation

Twain releases and installation packages will be available through [GitHub Releases](https://github.com/Reguyla/Twain/releases).

Twain uses Velopack for application installation and updates.

## Supported Wikis

Twain is designed to work with MediaWiki installations, including Wikimedia projects and independently operated MediaWiki websites.

Available functionality may vary depending on the site's configuration, MediaWiki version, installed extensions, editing policies and user permissions.

Users are responsible for complying with the editing and automation policies of the websites on which they use Twain.

## Reporting Bugs and Requesting Enhancements

Feedback and contributions are encouraged.

- [Report a bug or request an enhancement on GitHub](https://github.com/Reguyla/Twain/issues/new/choose).
- Email: [twainwiki@gmail.com](mailto:twainwiki@gmail.com).
- [Join the Twain Discord community](https://discord.gg/WXhnu388g).

When reporting an issue, please include relevant application version information, steps to reproduce the issue, and the expected and actual behavior.

Please do not include passwords, authentication tokens or other sensitive information in public issue reports.

## Development

Twain is developed using C#, .NET 10 and Avalonia UI.

The primary application projects include:

| Project | Purpose |
|---|---|
| Twain.Desktop | Desktop application host and update integration |
| Twain.UI | User interface and application workspace |
| Twain.Core | MediaWiki communication and article processing |
| Twain.CustomModules | Custom module functionality |
| Twain.Diagnostics | Application diagnostics and error reporting |
| Twain.Tests | Automated unit testing |

The `main` branch is the primary development branch. Historical branches are retained to preserve the project's modernization history.

## Project Roadmap

### Phase I — Modernization and Functional Parity

- Modern application architecture.
- Core AutoWikiBrowser editing functionality.
- Modernized user interface and editing experience.
- Application installation and update infrastructure.
- Initial public release.

### Phase II — Expanded Functionality

- Advanced edit-summary generation.
- Expanded diagnostics and processing reports.
- Custom alerts and article analysis.
- Enhanced custom module processing.
- Expanded workspace customization.
- Additional administrative capabilities.
- Improved support for non-Wikimedia MediaWiki installations.
- Continued cross-platform development.

## Project History and Acknowledgments

Twain is derived from AutoWikiBrowser, a semi-automated MediaWiki editor developed and maintained by numerous open-source contributors.

Twain acknowledges the original AutoWikiBrowser developers and contributors whose work made this project possible.

Additional information about the original project is available at:

- [AutoWikiBrowser on Wikipedia](https://en.wikipedia.org/wiki/Wikipedia:AutoWikiBrowser).
- [Original AutoWikiBrowser SourceForge repository](https://sourceforge.net/p/autowikibrowser/code/HEAD/tree/).
- [Original AutoWikiBrowser issue reporting](https://phabricator.wikimedia.org/maniphest/task/create/?projects=AutoWikiBrowser).

Issues specific to Twain should be reported through the Twain project's own support channels.

## License

Twain is open-source software distributed under the GNU General Public License (GPL). The repository includes the GNU General Public License, Version 2.

Twain retains the copyright and licensing notices of AutoWikiBrowser and its contributors.

See the [LICENSE](LICENSE) file for details.