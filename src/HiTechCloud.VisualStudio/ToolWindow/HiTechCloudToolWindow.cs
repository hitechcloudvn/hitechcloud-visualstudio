namespace HiTechCloud.VisualStudio.ToolWindow;

using System.Threading;
using System.Threading.Tasks;
using HiTechCloud.VisualStudio.Commands;
using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Commands;
using Microsoft.VisualStudio.Extensibility.ToolWindows;
using Microsoft.VisualStudio.RpcContracts.RemoteUI;

/// <summary>Dockable "HiTechCloud" window: account, services, domains, DNS, invoices and tickets.</summary>
[VisualStudioContribution]
internal sealed class HiTechCloudToolWindow : ToolWindow
{
    private readonly HiTechCloudSession session;
    private HiTechCloudToolWindowData? data;

    public HiTechCloudToolWindow(HiTechCloudSession session)
    {
        this.session = session;
        this.Title = "HiTechCloud";
    }

    public override ToolWindowConfiguration ToolWindowConfiguration => new()
    {
        Placement = ToolWindowPlacement.Floating,
        Toolbar = new ToolWindowToolbar(Toolbar),
    };

    [VisualStudioContribution]
    private static ToolbarConfiguration Toolbar => new("%HiTechCloud.ToolWindow.Toolbar.DisplayName%")
    {
        Children =
        [
            ToolbarChild.Command<RefreshCommand>(),
            ToolbarChild.Command<CallApiCommand>(),
            ToolbarChild.Command<ConnectMcpCommand>(),
        ],
    };

    public override async Task InitializeAsync(CancellationToken cancellationToken)
    {
        this.data = new HiTechCloudToolWindowData(this.Extensibility, this.session);
        await this.data.ReloadAsync(cancellationToken);
    }

    public override Task<IRemoteUserControl> GetContentAsync(CancellationToken cancellationToken)
        => Task.FromResult<IRemoteUserControl>(new HiTechCloudToolWindowControl(this.data!));

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            this.data?.Dispose();
        }

        base.Dispose(disposing);
    }
}
