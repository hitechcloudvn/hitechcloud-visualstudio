namespace HiTechCloud.VisualStudio.ToolWindow;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using HiTechCloud.Core;
using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.UI;

/// <summary>One line in a list (service, domain, DNS zone or record, invoice, ticket).</summary>
[DataContract]
internal sealed class ResourceRow
{
    public ResourceRow(string title, string subtitle, string status, string? url = null, DnsZone? zone = null)
    {
        this.Title = title;
        this.Subtitle = subtitle;
        this.Status = status;
        this.Url = url ?? string.Empty;
        this.Zone = zone;
    }

    [DataMember]
    public string Title { get; }

    [DataMember]
    public string Subtitle { get; }

    [DataMember]
    public string Status { get; }

    [DataMember]
    public string Url { get; }

    [DataMember]
    public bool HasUrl => this.Url.Length > 0;

    [DataMember]
    public bool IsZone => this.Zone is not null;

    internal DnsZone? Zone { get; }
}

/// <summary>Data context of the HiTechCloud tool window.</summary>
[DataContract]
internal sealed class HiTechCloudToolWindowData : NotifyPropertyChangedObject, IDisposable
{
    private readonly VisualStudioExtensibility extensibility;
    private readonly HiTechCloudSession session;
    private int loading;
    private int pending;
    private bool isSignedIn;
    private bool isBusy;
    private string account = string.Empty;
    private string balance = string.Empty;
    private string status = string.Empty;
    private string recordsTitle = string.Empty;

    public HiTechCloudToolWindowData(VisualStudioExtensibility extensibility, HiTechCloudSession session)
    {
        this.extensibility = extensibility;
        this.session = session;
        this.SignInCommand = new AsyncCommand(async (_, ct) =>
        {
            if (await Workflows.SignInAsync(this.extensibility, this.session, ct))
            {
                await this.ReloadAsync(ct);
            }
        });
        this.SignOutCommand = new AsyncCommand((_, ct) => Workflows.SignOutAsync(this.extensibility, this.session, ct));
        this.RefreshCommand = new AsyncCommand((_, ct) => this.ReloadAsync(ct));
        this.ConnectMcpCommand = new AsyncCommand((_, ct) => Workflows.ConnectMcpAsync(this.extensibility, ct));
        this.OpenCommand = new AsyncCommand((parameter, _) =>
        {
            if (parameter is ResourceRow row && row.HasUrl)
            {
                Workflows.OpenUrl(row.Url);
            }

            return Task.CompletedTask;
        });
        this.ShowRecordsCommand = new AsyncCommand((parameter, ct) => parameter is ResourceRow { Zone: { } zone } ? this.LoadRecordsAsync(zone, ct) : Task.CompletedTask);
        this.OpenPortalCommand = new AsyncCommand((_, _) =>
        {
            Workflows.OpenUrl(Endpoints.Portal + "/clientarea/");
            return Task.CompletedTask;
        });
        this.session.Changed += this.OnSessionChanged;
        this.session.RefreshRequested += this.OnSessionChanged;
    }

    [DataMember]
    public IAsyncCommand SignInCommand { get; }

    [DataMember]
    public IAsyncCommand SignOutCommand { get; }

    [DataMember]
    public IAsyncCommand RefreshCommand { get; }

    [DataMember]
    public IAsyncCommand ConnectMcpCommand { get; }

    [DataMember]
    public IAsyncCommand OpenCommand { get; }

    [DataMember]
    public IAsyncCommand ShowRecordsCommand { get; }

    [DataMember]
    public IAsyncCommand OpenPortalCommand { get; }

    [DataMember]
    public ObservableList<ResourceRow> Services { get; } = new();

    [DataMember]
    public ObservableList<ResourceRow> Domains { get; } = new();

    [DataMember]
    public ObservableList<ResourceRow> Zones { get; } = new();

    [DataMember]
    public ObservableList<ResourceRow> Records { get; } = new();

    [DataMember]
    public ObservableList<ResourceRow> Invoices { get; } = new();

    [DataMember]
    public ObservableList<ResourceRow> Tickets { get; } = new();

    [DataMember]
    public bool IsSignedIn
    {
        get => this.isSignedIn;
        set => this.SetProperty(ref this.isSignedIn, value);
    }

    [DataMember]
    public bool IsBusy
    {
        get => this.isBusy;
        set => this.SetProperty(ref this.isBusy, value);
    }

    [DataMember]
    public string Account
    {
        get => this.account;
        set => this.SetProperty(ref this.account, value);
    }

    [DataMember]
    public string Balance
    {
        get => this.balance;
        set => this.SetProperty(ref this.balance, value);
    }

    [DataMember]
    public string Status
    {
        get => this.status;
        set => this.SetProperty(ref this.status, value);
    }

    [DataMember]
    public string RecordsTitle
    {
        get => this.recordsTitle;
        set => this.SetProperty(ref this.recordsTitle, value);
    }

    [DataMember]
    public string NotSignedInText => Strings.NotSignedIn;

    /// <summary>
    /// Reloads every list. Calls that arrive while a reload is running are coalesced into one more reload
    /// (no blocking waits, which could hang Visual Studio).
    /// </summary>
    public async Task ReloadAsync(CancellationToken cancellationToken)
    {
        if (Interlocked.Exchange(ref this.loading, 1) == 1)
        {
            Interlocked.Exchange(ref this.pending, 1);
            return;
        }

        try
        {
            do
            {
                Interlocked.Exchange(ref this.pending, 0);
                await this.ReloadOnceAsync(cancellationToken);
            }
            while (Interlocked.Exchange(ref this.pending, 0) == 1);
        }
        finally
        {
            Interlocked.Exchange(ref this.loading, 0);
        }
    }

    private async Task ReloadOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            this.IsSignedIn = this.session.IsSignedIn;
            if (!this.IsSignedIn)
            {
                this.Clear();
                this.Status = Strings.NotSignedIn;
                return;
            }

            this.IsBusy = true;
            this.Status = Strings.Loading;
            HiTechCloudClient client = this.session.Client;
            var errors = new List<string>();

            async Task LoadAsync(string path, Action<JsonNode?> apply)
            {
                try
                {
                    apply(await client.GetAsync(path, cancellationToken));
                }
                catch (Exception ex) when (ex is ApiException || ex is NetworkException)
                {
                    lock (errors)
                    {
                        errors.Add($"{path}: {HiTechCloudSession.Describe(ex)}");
                    }
                }
            }

            await Task.WhenAll(
                LoadAsync("/details", body => this.Account = Models.ParseDetails(body).DisplayName),
                LoadAsync("/balance", body =>
                {
                    Balance b = Models.ParseBalance(body);
                    this.Balance = b.AccountBalance is null ? string.Empty : Strings.Format(Strings.Balance, b.AccountBalance, b.Currency);
                }),
                LoadAsync("/service", body => Replace(this.Services, Models.ParseServices(body).Select(s => new ResourceRow(
                    $"#{s.Id} {s.Name ?? string.Empty}".Trim(),
                    string.Join(" · ", new[] { s.Domain, s.BillingCycle, s.NextDue is null ? null : Strings.Format(Strings.DueDate, s.NextDue) }.Where(x => !string.IsNullOrEmpty(x))),
                    s.Status ?? string.Empty,
                    s.PortalUrl)))),
                LoadAsync("/domain", body => Replace(this.Domains, Models.ParseDomains(body).Select(d => new ResourceRow(
                    d.Name ?? $"#{d.Id}",
                    d.Expires is null ? string.Empty : Strings.Format(Strings.Expires, d.Expires),
                    d.Status ?? string.Empty,
                    $"{Endpoints.Portal}/clientarea/domains/{Endpoints.Segment(d.Id)}/{Endpoints.Segment(d.Name ?? string.Empty)}/")))),
                LoadAsync("/dns", body => Replace(this.Zones, Models.ParseDnsZones(body).Select(z => new ResourceRow(
                    z.Name ?? $"#{z.DomainId}",
                    $"#{z.ServiceId}",
                    string.Empty,
                    zone: z)))),
                LoadAsync("/invoice", body => Replace(this.Invoices, Models.ParseInvoices(body).Select(i => new ResourceRow(
                    $"#{i.Number ?? i.Id}",
                    string.Join(" · ", new[] { $"{i.Total} {i.Currency}".Trim(), i.DueDate is null ? null : Strings.Format(Strings.DueDate, i.DueDate) }.Where(x => !string.IsNullOrEmpty(x))),
                    i.Status ?? string.Empty,
                    $"{Endpoints.Portal}/clientarea/invoice/{Endpoints.Segment(i.Id)}/")))),
                LoadAsync("/tickets", body => Replace(this.Tickets, Models.ParseTickets(body).Select(t => new ResourceRow(
                    $"{t.Number} {t.Subject}".Trim(),
                    t.Department is null ? string.Empty : Strings.Format(Strings.Department, t.Department),
                    t.Status ?? string.Empty,
                    $"{Endpoints.Portal}/tickets/view/{Endpoints.Segment(t.Number)}/")))));

            this.Status = errors.Count == 0
                ? Strings.Format(Strings.Loaded, DateTime.Now.ToString("t", CultureInfo.CurrentCulture))
                : string.Join(Environment.NewLine, errors);
            this.IsSignedIn = this.session.IsSignedIn;
        }
        finally
        {
            this.IsBusy = false;
        }
    }

    public void Dispose()
    {
        this.session.Changed -= this.OnSessionChanged;
        this.session.RefreshRequested -= this.OnSessionChanged;
    }

    private static void Replace(ObservableList<ResourceRow> list, IEnumerable<ResourceRow> rows)
    {
        list.Clear();
        list.AddRange(rows);
    }

    private async Task LoadRecordsAsync(DnsZone zone, CancellationToken cancellationToken)
    {
        try
        {
            JsonNode? body = await this.session.Client.GetAsync($"/service/{Endpoints.Segment(zone.ServiceId)}/dns/{Endpoints.Segment(zone.DomainId)}", cancellationToken);
            IReadOnlyList<DnsRecord> records = Models.ParseDnsRecords(body);
            Replace(this.Records, records.Select(r => new ResourceRow(
                $"{r.Name} {r.Type}".Trim(),
                r.Content,
                string.Join(" ", new[] { r.Ttl is null ? null : "TTL " + r.Ttl, r.Priority is null ? null : "prio " + r.Priority }.Where(x => x is not null)))));
            this.RecordsTitle = $"{zone.Name}: {Strings.Format(Strings.Records, records.Count)}";
        }
        catch (Exception ex) when (ex is ApiException || ex is NetworkException)
        {
            this.RecordsTitle = HiTechCloudSession.Describe(ex);
        }
    }

    private void Clear()
    {
        this.Account = string.Empty;
        this.Balance = string.Empty;
        this.RecordsTitle = string.Empty;
        foreach (ObservableList<ResourceRow> list in new[] { this.Services, this.Domains, this.Zones, this.Records, this.Invoices, this.Tickets })
        {
            list.Clear();
        }
    }

    private void OnSessionChanged(object? sender, EventArgs e) => _ = this.ReloadAsync(CancellationToken.None);
}
