// Behavioral check for TechnitiumSoftware/DnsServer#2266: DHCP DNS updates must be
// written to the closest authoritative zone (child zone or child zone apex), not
// blindly to the zone named after the scope's domain name.
using System;
using System.IO;
using System.Net;
using System.Reflection;
using DnsServerCore;
using DnsServerCore.Dhcp;
using DnsServerCore.Dns;
using TechnitiumLibrary.Net.Dns.ResourceRecords;

const BindingFlags NonPublic = BindingFlags.NonPublic | BindingFlags.Instance;

string root = Path.Combine(Path.GetTempPath(), "fix2266-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(Path.Combine(root, "zones"));
Directory.CreateDirectory(Path.Combine(root, "scopes"));

LogManager log = new LogManager(true, root);
DnsServer dns = new DnsServer(root, Path.Combine(root, "www"), new IPEndPoint(IPAddress.Loopback, 15353), log, "test.local");

Type authManagerType = typeof(DhcpServer).Assembly.GetType("DnsServerCore.Auth.AuthManager", true);
object authManager = Activator.CreateInstance(authManagerType, BindingFlags.Public | NonPublic, null, new object[] { null, root, log }, null);

foreach (string zone in new[] { "example.net", "alice.example.net", "srv.example.net", "cerebro.example.net", "2.0.192.in-addr.arpa" })
    dns.AuthZoneManager.CreatePrimaryZone(zone);

DhcpServer dhcp = new DhcpServer(Path.Combine(root, "scopes"), log) { DnsServer = dns };
typeof(DhcpServer).GetProperty("AuthManager", NonPublic).SetValue(dhcp, authManager);

Scope scope = new Scope("test", false, IPAddress.Parse("192.0.2.10"), IPAddress.Parse("192.0.2.200"), IPAddress.Parse("255.255.255.0"), log, dhcp)
{
    DomainName = "example.net",
    DnsUpdates = true
};

MethodInfo add = typeof(DhcpServer).GetMethod("AddDnsEntries", NonPublic, new[] { typeof(Scope), typeof(string), typeof(IPAddress), typeof(bool) });
MethodInfo remove = typeof(DhcpServer).GetMethod("RemoveDnsEntries", NonPublic, new[] { typeof(Scope), typeof(string), typeof(IPAddress) });

(string Fqdn, string Ip, string Zone)[] cases =
{
    ("phone.alice.example.net", "192.0.2.50", "alice.example.net"),   // inside child zone
    ("kvm.srv.example.net",     "192.0.2.53", "srv.example.net"),     // inside child zone
    ("cerebro.example.net",     "192.0.2.55", "cerebro.example.net"), // apex of child zone
    ("clock-1.bob.example.net", "192.0.2.52", "example.net"),         // no 'bob' zone: parent
    ("plain.example.net",       "192.0.2.54", "example.net"),         // plain host
};

// Records that really belong to a zone (apex + its own subdomains, incl. parent-side
// delegation nodes). GetRecords() is not used for this: its zone filtering differs
// between releases (e.g. v15.6.1 returns child zone records for a parent zone name).
bool ZoneHasA(string zone, string fqdn, IPAddress ip)
{
    var records = new System.Collections.Generic.List<DnsResourceRecord>();
    dns.AuthZoneManager.ListAllZoneRecords(zone, new[] { DnsResourceRecordType.A }, records);
    return records.Exists(r => r.Name.Equals(fqdn, StringComparison.OrdinalIgnoreCase) && (r.RDATA as DnsARecordData).Address.Equals(ip));
}

int failures = 0;
void Check(bool ok, string message)
{
    Console.WriteLine((ok ? "  PASS " : "  FAIL ") + message);
    if (!ok) failures++;
}

foreach (var c in cases)
{
    IPAddress ip = IPAddress.Parse(c.Ip);
    string[] o = c.Ip.Split('.');
    string reverse = $"{o[3]}.{o[2]}.{o[1]}.{o[0]}.in-addr.arpa";

    Console.WriteLine($"{c.Fqdn} (expected zone {c.Zone})");
    add.Invoke(dhcp, new object[] { scope, c.Fqdn, ip, true });

    Check(ZoneHasA(c.Zone, c.Fqdn, ip), $"A record in {c.Zone}");

    if (c.Zone != "example.net")
        Check(!ZoneHasA("example.net", c.Fqdn, ip), "no A record leaked into parent example.net");

    Check(dns.AuthZoneManager.GetRecords("2.0.192.in-addr.arpa", reverse, DnsResourceRecordType.PTR).Count == 1, "PTR record");

    remove.Invoke(dhcp, new object[] { scope, c.Fqdn, ip });
    Check(!ZoneHasA(c.Zone, c.Fqdn, ip) && !ZoneHasA("example.net", c.Fqdn, ip), "A record removed");
}

Console.WriteLine(failures == 0 ? "RESULT: PASS" : $"RESULT: FAIL ({failures})");
try { Directory.Delete(root, true); } catch { }
Environment.Exit(failures == 0 ? 0 : 1);
