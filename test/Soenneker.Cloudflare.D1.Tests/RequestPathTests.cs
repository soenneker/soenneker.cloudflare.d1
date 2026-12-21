using System;
using Microsoft.Kiota.Abstractions.Authentication;
using Microsoft.Kiota.Http.HttpClientLibrary;

namespace Soenneker.Cloudflare.D1.Tests;

public sealed class RequestPathTests
{
    [Test]
    public void Builders_preserve_the_configured_base_url_and_path_parameters()
    {
        using var adapter = new HttpClientRequestAdapter(new AnonymousAuthenticationProvider()) { BaseUrl = "https://example.invalid/custom" };

        Uri databaseList = CloudflareD1Util.BuildDatabaseList(adapter, "acc").ToGetRequestInformation().URI;
        if (databaseList.AbsoluteUri != "https://example.invalid/custom/accounts/acc/d1/database")
            throw new InvalidOperationException($"Unexpected request URI {databaseList}");

        Uri database = CloudflareD1Util.BuildDatabase(adapter, "acc", "db").ToGetRequestInformation().URI;
        if (database.AbsoluteUri != "https://example.invalid/custom/accounts/acc/d1/database/db")
            throw new InvalidOperationException($"Unexpected request URI {database}");
    }
}
