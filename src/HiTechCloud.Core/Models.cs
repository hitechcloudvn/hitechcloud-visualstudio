namespace HiTechCloud.Core;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;

public sealed record ClientDetails(string? Id, string? Email, string? FirstName, string? LastName, string? CompanyName)
{
    public string DisplayName
    {
        get
        {
            string name = string.Join(" ", new[] { this.FirstName, this.LastName }.Where(s => !string.IsNullOrWhiteSpace(s))).Trim();
            if (name.Length == 0)
            {
                name = this.CompanyName ?? this.Email ?? this.Id ?? "?";
            }

            return this.Email is null || name == this.Email ? name : $"{name} <{this.Email}>";
        }
    }
}

public sealed record Balance(string? Currency, string? AccountBalance, string? Credit);

public sealed record Service(string Id, string? Name, string? Domain, string? Status, string? BillingCycle, string? NextDue, string? Total, string? CategoryUrl = null)
{
    /// <summary>Page of this service on my.hitechcloud.vn (falls back to the service list when the category is unknown).</summary>
    public string PortalUrl => string.IsNullOrEmpty(this.CategoryUrl)
        ? Endpoints.Portal + "/clientarea/services/"
        : $"{Endpoints.Portal}/clientarea/services/{Endpoints.Segment(this.CategoryUrl!)}/{Endpoints.Segment(this.Id)}/";
}

public sealed record Domain(string Id, string? Name, string? Status, string? Expires, string? NextDue);

public sealed record Invoice(string Id, string? Number, string? Date, string? DueDate, string? Total, string? Currency, string? Status);

public sealed record Ticket(string Number, string? Subject, string? Status, string? Department, string? LastReply);

public sealed record DnsZone(string DomainId, string? Name, string ServiceId);

public sealed record DnsRecord(string Id, string? Name, string? Type, string Content, string? Ttl, string? Priority);

/// <summary>Tolerant parsers for User API responses. Unknown fields are ignored; ids may be strings or numbers.</summary>
public static class Models
{
    public static ClientDetails ParseDetails(JsonNode? body)
    {
        JsonObject c = Obj(Obj(body)["client"]);
        return new ClientDetails(Str(c, "id"), Str(c, "email"), Str(c, "firstname"), Str(c, "lastname"), Str(c, "companyname"));
    }

    public static Balance ParseBalance(JsonNode? body)
    {
        JsonObject d = Obj(Obj(body)["details"]);
        return new Balance(Str(d, "currency"), Str(d, "acc_balance"), Str(d, "acc_credit"));
    }

    public static IReadOnlyList<Service> ParseServices(JsonNode? body)
        => Items(body, "services", "id").Select(x => new Service(x.Id, Str(x.Item, "name"), Str(x.Item, "domain"), Str(x.Item, "status"), Str(x.Item, "billingcycle"), Str(x.Item, "next_due"), Str(x.Item, "total"), Str(x.Item, "category_url"))).ToList();

    public static IReadOnlyList<Domain> ParseDomains(JsonNode? body)
        => Items(body, "domains", "id").Select(x => new Domain(x.Id, Str(x.Item, "name") ?? Str(x.Item, "domain"), Str(x.Item, "status"), Str(x.Item, "expires"), Str(x.Item, "next_due"))).ToList();

    public static IReadOnlyList<Invoice> ParseInvoices(JsonNode? body)
        => Items(body, "invoices", "id").Select(x => new Invoice(x.Id, Str(x.Item, "number"), Str(x.Item, "date"), Str(x.Item, "duedate"), Str(x.Item, "total"), Str(x.Item, "currency"), Str(x.Item, "status"))).ToList();

    public static IReadOnlyList<Ticket> ParseTickets(JsonNode? body)
        => Items(body, "tickets", "ticket_number").Select(x => new Ticket(x.Id, Str(x.Item, "subject"), Str(x.Item, "status"), Str(x.Item, "deptname"), Str(x.Item, "lastreply"))).ToList();

    public static IReadOnlyList<DnsZone> ParseDnsZones(JsonNode? body)
        => Items(body, "zones", "domain_id")
            .Select(x => new DnsZone(x.Id, Str(x.Item, "name"), Str(x.Item, "service_id") ?? string.Empty))
            .Where(z => z.ServiceId.Length > 0)
            .ToList();

    public static IReadOnlyList<DnsRecord> ParseDnsRecords(JsonNode? body)
        => Items(body, "records", "id").Select(x => new DnsRecord(x.Id, Str(x.Item, "name"), Str(x.Item, "type"), FormatContent(x.Item["content"]), Str(x.Item, "ttl"), Str(x.Item, "priority"))).ToList();

    /// <summary>Nameservers come back either as an array or as ns1..ns4 fields.</summary>
    public static IReadOnlyList<string> ParseNameservers(JsonNode? body)
    {
        JsonObject record = Obj(body);
        foreach (JsonNode? candidate in new[] { record["nameservers"], record["ns"], Obj(record["domain"])["nameservers"] })
        {
            if (candidate is JsonArray array)
            {
                return array.Select(Scalar).Where(s => !string.IsNullOrEmpty(s)).Select(s => s!).ToList();
            }
        }

        JsonObject source = record.Any(p => IsNsKey(p.Key)) ? record : Obj(record["nameservers"]);
        return source.Where(p => IsNsKey(p.Key))
            .OrderBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => Scalar(p.Value))
            .Where(s => !string.IsNullOrEmpty(s))
            .Select(s => s!)
            .ToList();
    }

    public static string FormatContent(JsonNode? content) => content switch
    {
        null => string.Empty,
        JsonArray array => string.Join(" ", array.Select(p => Scalar(p) ?? p?.ToJsonString() ?? string.Empty)),
        JsonValue => Scalar(content) ?? string.Empty,
        _ => content.ToJsonString(),
    };

    private static bool IsNsKey(string key) => key.Length > 2 && key.StartsWith("ns", StringComparison.Ordinal) && key.Skip(2).All(char.IsDigit);

    private static IEnumerable<(string Id, JsonObject Item)> Items(JsonNode? body, string listKey, string idKey)
    {
        if (Obj(body)[listKey] is not JsonArray array)
        {
            yield break;
        }

        foreach (JsonObject item in array.OfType<JsonObject>())
        {
            string? id = Str(item, idKey);
            if (!string.IsNullOrEmpty(id))
            {
                yield return (id!, item);
            }
        }
    }

    private static JsonObject Obj(JsonNode? node) => node as JsonObject ?? new JsonObject();

    private static string? Str(JsonObject obj, string key) => Scalar(obj[key]);

    private static string? Scalar(JsonNode? node)
    {
        if (node is not JsonValue v)
        {
            return null;
        }

        if (v.TryGetValue(out string? s))
        {
            return s;
        }

        if (v.TryGetValue(out long l))
        {
            return l.ToString(CultureInfo.InvariantCulture);
        }

        if (v.TryGetValue(out double d))
        {
            return d.ToString(CultureInfo.InvariantCulture);
        }

        return v.TryGetValue(out bool b) ? (b ? "true" : "false") : v.ToJsonString();
    }
}
