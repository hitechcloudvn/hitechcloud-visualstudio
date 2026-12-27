# Changelog

All notable changes to this project are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses
[Semantic Versioning](https://semver.org/).

## [Unreleased]

## [0.1.0] - 2026-12-27

### Added

1. Out-of-process VisualStudio.Extensibility extension for Visual Studio 2022 17.14+ and Visual Studio 2026.
2. HiTechCloud Explorer tool window: account, balance, services, domains, DNS zones and records,
   invoices and tickets, with links to my.hitechcloud.vn.
3. Sign in with a personal access token, stored with Windows DPAPI; sign out.
4. Call User API command with confirmation for write requests and output in the Output window.
5. Connect HiTechCloud MCP to Copilot: merges `https://mcp.hitechcloud.vn/mcp` (OAuth) into
   `%USERPROFILE%\.mcp.json`, `<solution>\.vs\mcp.json` or `<solution>\.mcp.json`.
6. English and Vietnamese UI.
7. `HiTechCloud.Core` library (net8.0) with xUnit tests: User API client with retries, Retry-After,
   session refresh and 2FA login, response parsers, MCP config merge, API call parser.
8. CI (Linux tests, Windows VSIX build, secret scanning) and release workflow attaching the `.vsix`.

[Unreleased]: https://github.com/hitechcloudvn/hitechcloud-visualstudio/compare/v0.1.0...HEAD
[0.1.0]: https://github.com/hitechcloudvn/hitechcloud-visualstudio/releases/tag/v0.1.0
