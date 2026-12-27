namespace HiTechCloud.VisualStudio.Commands;

using System.Threading;
using System.Threading.Tasks;
using HiTechCloud.Core;
using HiTechCloud.VisualStudio.ToolWindow;
using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Commands;
using Microsoft.VisualStudio.Extensibility.Documents;

/// <summary>The HiTechCloud menu under Extensions.</summary>
internal static class HiTechCloudMenu
{
    [VisualStudioContribution]
    public static MenuConfiguration Menu => new("%HiTechCloud.Menu.DisplayName%")
    {
        Placements = [CommandPlacement.KnownPlacements.ExtensionsMenu],
        Children =
        [
            MenuChild.Command<OpenToolWindowCommand>(),
            MenuChild.Separator,
            MenuChild.Command<SignInCommand>(),
            MenuChild.Command<SignOutCommand>(),
            MenuChild.Separator,
            MenuChild.Command<CallApiCommand>(),
            MenuChild.Command<ConnectMcpCommand>(),
            MenuChild.Separator,
            MenuChild.Command<OpenPortalCommand>(),
            MenuChild.Command<OpenAiHubCommand>(),
            MenuChild.Command<OpenDocsCommand>(),
        ],
    };
}

[VisualStudioContribution]
internal sealed class OpenToolWindowCommand : Command
{
    public override CommandConfiguration CommandConfiguration => new("%HiTechCloud.OpenToolWindowCommand.DisplayName%")
    {
        Placements = [CommandPlacement.KnownPlacements.ViewOtherWindowsMenu],
        Icon = new(ImageMoniker.KnownValues.Cloud, IconSettings.IconAndText),
    };

    public override Task ExecuteCommandAsync(IClientContext context, CancellationToken cancellationToken)
        => this.Extensibility.Shell().ShowToolWindowAsync<HiTechCloudToolWindow>(activate: true, cancellationToken);
}

[VisualStudioContribution]
internal sealed class SignInCommand : Command
{
    private readonly HiTechCloudSession session;

    public SignInCommand(HiTechCloudSession session) => this.session = session;

    public override CommandConfiguration CommandConfiguration => new("%HiTechCloud.SignInCommand.DisplayName%")
    {
        Icon = new(ImageMoniker.KnownValues.User, IconSettings.IconAndText),
    };

    public override Task ExecuteCommandAsync(IClientContext context, CancellationToken cancellationToken)
        => Workflows.SignInAsync(this.Extensibility, this.session, cancellationToken);
}

[VisualStudioContribution]
internal sealed class SignOutCommand : Command
{
    private readonly HiTechCloudSession session;

    public SignOutCommand(HiTechCloudSession session) => this.session = session;

    public override CommandConfiguration CommandConfiguration => new("%HiTechCloud.SignOutCommand.DisplayName%");

    public override Task ExecuteCommandAsync(IClientContext context, CancellationToken cancellationToken)
        => Workflows.SignOutAsync(this.Extensibility, this.session, cancellationToken);
}

[VisualStudioContribution]
internal sealed class RefreshCommand : Command
{
    private readonly HiTechCloudSession session;

    public RefreshCommand(HiTechCloudSession session) => this.session = session;

    public override CommandConfiguration CommandConfiguration => new("%HiTechCloud.RefreshCommand.DisplayName%")
    {
        Icon = new(ImageMoniker.KnownValues.Refresh, IconSettings.IconOnly),
    };

    public override Task ExecuteCommandAsync(IClientContext context, CancellationToken cancellationToken)
    {
        this.session.RequestRefresh();
        return Task.CompletedTask;
    }
}

[VisualStudioContribution]
internal sealed class CallApiCommand : Command
{
    private readonly HiTechCloudSession session;
    private OutputChannel? output;

    public CallApiCommand(HiTechCloudSession session) => this.session = session;

    public override CommandConfiguration CommandConfiguration => new("%HiTechCloud.CallApiCommand.DisplayName%");

    public override async Task ExecuteCommandAsync(IClientContext context, CancellationToken cancellationToken)
    {
        this.output ??= await this.Extensibility.Views().Output.CreateOutputChannelAsync(Strings.OutputChannel, cancellationToken);
        await Workflows.CallApiAsync(this.Extensibility, this.session, this.output, cancellationToken);
    }
}

[VisualStudioContribution]
internal sealed class ConnectMcpCommand : Command
{
    public override CommandConfiguration CommandConfiguration => new("%HiTechCloud.ConnectMcpCommand.DisplayName%")
    {
        Icon = new(ImageMoniker.KnownValues.ConnectToDatabase, IconSettings.IconAndText),
    };

    public override Task ExecuteCommandAsync(IClientContext context, CancellationToken cancellationToken)
        => Workflows.ConnectMcpAsync(this.Extensibility, cancellationToken);
}

[VisualStudioContribution]
internal sealed class OpenPortalCommand : Command
{
    public override CommandConfiguration CommandConfiguration => new("%HiTechCloud.OpenPortalCommand.DisplayName%");

    public override Task ExecuteCommandAsync(IClientContext context, CancellationToken cancellationToken)
    {
        Workflows.OpenUrl(Endpoints.Portal + "/clientarea/");
        return Task.CompletedTask;
    }
}

[VisualStudioContribution]
internal sealed class OpenAiHubCommand : Command
{
    public override CommandConfiguration CommandConfiguration => new("%HiTechCloud.OpenAiHubCommand.DisplayName%");

    public override Task ExecuteCommandAsync(IClientContext context, CancellationToken cancellationToken)
    {
        Workflows.OpenUrl(Endpoints.AiHub);
        return Task.CompletedTask;
    }
}

[VisualStudioContribution]
internal sealed class OpenDocsCommand : Command
{
    public override CommandConfiguration CommandConfiguration => new("%HiTechCloud.OpenDocsCommand.DisplayName%");

    public override Task ExecuteCommandAsync(IClientContext context, CancellationToken cancellationToken)
    {
        Workflows.OpenUrl(Endpoints.Docs);
        return Task.CompletedTask;
    }
}
