namespace HiTechCloud.VisualStudio;

using HiTechCloud.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.Extensibility;

/// <summary>Entry point of the HiTechCloud extension for Visual Studio.</summary>
[VisualStudioContribution]
internal sealed class HiTechCloudExtension : Extension
{
    public override ExtensionConfiguration ExtensionConfiguration => new()
    {
        Metadata = new(
            id: "HiTechCloud.VisualStudio.5d0f3b7e-1c2a-4e8b-9a61-7f2c3d4e5a6b",
            version: this.ExtensionAssemblyVersion,
            publisherName: "HiTechCloud",
            displayName: "HiTechCloud",
            description: "Manage HiTechCloud services, domains, DNS, invoices and tickets, call the User API, and connect the HiTechCloud MCP server to GitHub Copilot.")
        {
            MoreInfo = "https://github.com/hitechcloudvn/hitechcloud-visualstudio",
            Tags = ["HiTechCloud", "MCP", "Copilot", "Cloud", "DNS", "Vietnam"],
        },
    };

    protected override void InitializeServices(IServiceCollection serviceCollection)
    {
        base.InitializeServices(serviceCollection);
        serviceCollection.AddSingleton<ICredentialStore, DpapiCredentialStore>();
        serviceCollection.AddSingleton<HiTechCloudSession>();
    }
}
