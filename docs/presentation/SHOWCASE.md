<p align="center"><img src="images/banner-en.png" alt="HiTechCloud for Visual Studio"></p>

# HiTechCloud for Visual Studio: showcase

**English** · [Tiếng Việt](SHOWCASE.vi.md) · [Back to README](../../README.md)

Your HiTechCloud account and the Copilot MCP setup inside Visual Studio.

Download: [PowerPoint](hitechcloud-visualstudio-en.pptx) · [PDF](hitechcloud-visualstudio-en.pdf)

## Account work next to the solution

| Before | With this project |
| --- | --- |
| Switch to a browser for each account question | HiTechCloud Explorer stays docked in the IDE |
| Keep an API token in a text file | DPAPI encrypts it for your Windows user |
| Guess which .mcp.json Copilot reads | Choose all solutions, only me, or shared |

## What the extension adds

<img src="images/features-en.png" alt="Explorer window; Encrypted sign-in; Call User API; Copilot MCP; Two languages; Paths only">

## Connecting Copilot

<img src="images/flow-en.png" alt="Run the command → Choose the file → Authenticate → Agent mode">

## How the code is organised

| Part | What it does |
| --- | --- |
| src/HiTechCloud.Core | User API client, retries, 2FA login and MCP merge, no IDE dependency |
| src/HiTechCloud.VisualStudio | Tool window, commands and DPAPI store |
| tests/HiTechCloud.Core.Tests | Unit tests that run on Windows, Linux and macOS |

## Install and sign in

1. Download the .vsix and check SHA256SUMS.txt
2. Close Visual Studio and run the installer
3. Create a personal token and paste it at Sign In
4. Open HiTechCloud Explorer

```bash
# install: double-click hitechcloud-visualstudio-<version>.vsix
#   View > Other Windows > HiTechCloud Explorer

# core tests on any OS
dotnet test tests/HiTechCloud.Core.Tests

# build the extension on Windows
cd src/HiTechCloud.VisualStudio
msbuild /restore /p:Configuration=Release
```

## Good to know

- **Not on the Marketplace yet.** Download it from GitHub Releases
- **Files with comments are left alone.** The extension shows the MCP entry to paste instead of rewriting them
- **Windows only.** Visual Studio Code on other systems has its own extension

## Deck preview

[<img src="images/deck-en.png" alt="Deck preview">](hitechcloud-visualstudio-en.pdf)
