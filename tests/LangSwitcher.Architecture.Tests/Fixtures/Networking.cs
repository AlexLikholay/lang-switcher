using System.Net;
using System.Net.Http;

// Deliberate violations used only by the negative tests of rules 6 and 7: networking outside Updates.
namespace LangSwitcher.Architecture.Tests.Fixtures.Networking;

public static class UsesHttpClient
{
    public static Uri? BaseAddress()
    {
        using var client = new HttpClient();
        return client.BaseAddress;
    }
}

public static class UsesDns
{
    public static string HostName() => Dns.GetHostName();
}

/// <summary>Clean: <see cref="Uri"/> lives in <c>System</c>, not <c>System.Net</c>.</summary>
public static class UsesUriOnly
{
    public static string Host(Uri uri) => uri.Host;
}
