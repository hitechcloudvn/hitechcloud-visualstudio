# HiTechCloud for Visual Studio

Manage your HiTechCloud account from Visual Studio 2022 (17.14+) and Visual Studio 2026:

1. **HiTechCloud Explorer** tool window (View > Other Windows): account and balance, services,
   domains, DNS zones and records, invoices and support tickets, each with a link to my.hitechcloud.vn.
2. **Call User API**: send any User API request and read the JSON in the Output window. Requests that
   change data ask for confirmation first.
3. **Connect HiTechCloud MCP to Copilot**: adds `https://mcp.hitechcloud.vn/mcp` to `.mcp.json` so
   GitHub Copilot agent mode can work with your services, domains, DNS, invoices and tickets
   (OAuth sign-in with HiTechCloud ID, no token stored in the file).

Sign in with a personal access token created at my.hitechcloud.vn → API & MCP. The token is encrypted
for your Windows account (DPAPI). Interface in English and Vietnamese.

Guide: https://developers.hitechcloud.vn/ket-noi-mcp
