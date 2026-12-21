using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Kiota.Abstractions;
using Soenneker.Cloudflare.D1.Abstract;
using Soenneker.Cloudflare.OpenApiClient.Accounts.Item.D1.Database;
using Soenneker.Cloudflare.OpenApiClient.Accounts.Item.D1.Database.Item;
using Soenneker.Cloudflare.OpenApiClient.Models;
using Soenneker.Cloudflare.Utils.Client.Abstract;
using Soenneker.Extensions.Task;
using Soenneker.Extensions.ValueTask;

namespace Soenneker.Cloudflare.D1;

public sealed class CloudflareD1Util(ICloudflareClientUtil clientUtil) : ICloudflareD1Util
{
    public async ValueTask<D1ListDatabases200Response?> ListDatabases(string accountId, string apiKey, string? name = null, int? page = null, int? perPage = null, CancellationToken cancellationToken = default)
    {
        ValidateAccount(accountId, apiKey);
        if (page is < 1) throw new ArgumentOutOfRangeException(nameof(page));
        if (perPage is < 1) throw new ArgumentOutOfRangeException(nameof(perPage));
        cancellationToken.ThrowIfCancellationRequested();
        IRequestAdapter adapter = await clientUtil.GetRequestAdapter(apiKey, cancellationToken).NoSync();
        var builder = BuildDatabaseList(adapter, accountId);

        if (name is null && page is null && perPage is null)
            return await builder.GetAsync(cancellationToken: cancellationToken).NoSync();

        // Keep the captured query values off the unfiltered path.
        {
            var queryName = name;
            var queryPage = page;
            var queryPerPage = perPage;

            return await builder.GetAsync(config =>
            {
                config.QueryParameters.Name = queryName;
                config.QueryParameters.Page = queryPage;
                config.QueryParameters.PerPage = queryPerPage;
            }, cancellationToken).NoSync();
        }
    }

    public async ValueTask<D1CreateDatabase200Response?> CreateDatabase(string accountId, string apiKey, D1CreateDatabaseRequest body, CancellationToken cancellationToken = default)
    {
        ValidateAccount(accountId, apiKey);
        ArgumentNullException.ThrowIfNull(body);
        ArgumentException.ThrowIfNullOrWhiteSpace(body.Name);
        cancellationToken.ThrowIfCancellationRequested();
        IRequestAdapter adapter = await clientUtil.GetRequestAdapter(apiKey, cancellationToken).NoSync();
        return await BuildDatabaseList(adapter, accountId).PostAsync(body, cancellationToken: cancellationToken).NoSync();
    }

    public async ValueTask<D1GetDatabase200Response?> GetDatabase(string accountId, string apiKey, string databaseId, CancellationToken cancellationToken = default)
    {
        ValidateAccount(accountId, apiKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
        cancellationToken.ThrowIfCancellationRequested();
        IRequestAdapter adapter = await clientUtil.GetRequestAdapter(apiKey, cancellationToken).NoSync();
        return await BuildDatabase(adapter, accountId, databaseId).GetAsync(cancellationToken: cancellationToken).NoSync();
    }

    public async ValueTask<D1DeleteDatabase200Response?> DeleteDatabase(string accountId, string apiKey, string databaseId, CancellationToken cancellationToken = default)
    {
        ValidateAccount(accountId, apiKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
        cancellationToken.ThrowIfCancellationRequested();
        IRequestAdapter adapter = await clientUtil.GetRequestAdapter(apiKey, cancellationToken).NoSync();
        return await BuildDatabase(adapter, accountId, databaseId).DeleteAsync(cancellationToken: cancellationToken).NoSync();
    }

    public async ValueTask<D1UpdateDatabase200Response?> UpdateDatabase(string accountId, string apiKey, string databaseId, D1DatabaseUpdateRequestBody body, CancellationToken cancellationToken = default)
    {
        ValidateAccount(accountId, apiKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
        ArgumentNullException.ThrowIfNull(body);
        cancellationToken.ThrowIfCancellationRequested();
        IRequestAdapter adapter = await clientUtil.GetRequestAdapter(apiKey, cancellationToken).NoSync();
        return await BuildDatabase(adapter, accountId, databaseId).PutAsync(body, cancellationToken: cancellationToken).NoSync();
    }

    public async ValueTask<D1UpdatePartialDatabase200Response?> UpdateDatabasePartial(string accountId, string apiKey, string databaseId, D1DatabaseUpdatePartialRequestBody body, CancellationToken cancellationToken = default)
    {
        ValidateAccount(accountId, apiKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
        ArgumentNullException.ThrowIfNull(body);
        cancellationToken.ThrowIfCancellationRequested();
        IRequestAdapter adapter = await clientUtil.GetRequestAdapter(apiKey, cancellationToken).NoSync();
        return await BuildDatabase(adapter, accountId, databaseId).PatchAsync(body, cancellationToken: cancellationToken).NoSync();
    }

    public async ValueTask<D1QueryDatabase200Response?> Query(string accountId, string apiKey, string databaseId, D1BatchQuery body, CancellationToken cancellationToken = default)
    {
        ValidateAccount(accountId, apiKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
        ValidateQuery(body);
        cancellationToken.ThrowIfCancellationRequested();
        IRequestAdapter adapter = await clientUtil.GetRequestAdapter(apiKey, cancellationToken).NoSync();
        return await BuildDatabase(adapter, accountId, databaseId).Query.PostAsync(body, cancellationToken: cancellationToken).NoSync();
    }

    public async ValueTask<JsonDocument> QueryDocument(string accountId, string apiKey, string databaseId, D1BatchQuery body, CancellationToken cancellationToken = default)
    {
        ValidateAccount(accountId, apiKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
        ValidateQuery(body);
        cancellationToken.ThrowIfCancellationRequested();
        IRequestAdapter adapter = await clientUtil.GetRequestAdapter(apiKey, cancellationToken).NoSync();
        var handler = new NativeResponseHandler();
        await BuildDatabase(adapter, accountId, databaseId).Query.PostAsync(body,
            config => config.Options.Add(new ResponseHandlerOption { ResponseHandler = handler }), cancellationToken).NoSync();
        using var response = handler.Value as HttpResponseMessage ?? throw new InvalidDataException("D1 returned an empty response.");
        response.EnsureSuccessStatusCode();
        await using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken).NoSync();
        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).NoSync();
    }

    public async ValueTask<D1RawDatabaseQuery200Response?> QueryRaw(string accountId, string apiKey, string databaseId, D1BatchQuery body, CancellationToken cancellationToken = default)
    {
        ValidateAccount(accountId, apiKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
        ValidateQuery(body);
        cancellationToken.ThrowIfCancellationRequested();
        IRequestAdapter adapter = await clientUtil.GetRequestAdapter(apiKey, cancellationToken).NoSync();
        return await BuildDatabase(adapter, accountId, databaseId).Raw.PostAsync(body, cancellationToken: cancellationToken).NoSync();
    }

    public async ValueTask<D1ExportDatabaseSuccessResponse?> ExportDatabase(string accountId, string apiKey, string databaseId, D1ExportDatabaseRequest body, CancellationToken cancellationToken = default)
    {
        ValidateAccount(accountId, apiKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
        ArgumentNullException.ThrowIfNull(body);
        cancellationToken.ThrowIfCancellationRequested();
        IRequestAdapter adapter = await clientUtil.GetRequestAdapter(apiKey, cancellationToken).NoSync();
        return await BuildDatabase(adapter, accountId, databaseId).Export.PostAsync(body, cancellationToken: cancellationToken).NoSync();
    }

    public async ValueTask<D1ImportDatabaseSuccessResponse?> ImportDatabase(string accountId, string apiKey, string databaseId, D1ImportDatabaseRequest body, CancellationToken cancellationToken = default)
    {
        ValidateAccount(accountId, apiKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
        ArgumentNullException.ThrowIfNull(body);
        cancellationToken.ThrowIfCancellationRequested();
        IRequestAdapter adapter = await clientUtil.GetRequestAdapter(apiKey, cancellationToken).NoSync();
        return await BuildDatabase(adapter, accountId, databaseId).Import.PostAsync(body, cancellationToken: cancellationToken).NoSync();
    }

    public async ValueTask<D1TimeTravelGetBookmark200Response?> GetTimeTravelBookmark(string accountId, string apiKey, string databaseId, DateTimeOffset? timestamp = null, CancellationToken cancellationToken = default)
    {
        ValidateAccount(accountId, apiKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
        cancellationToken.ThrowIfCancellationRequested();
        IRequestAdapter adapter = await clientUtil.GetRequestAdapter(apiKey, cancellationToken).NoSync();
        return await BuildDatabase(adapter, accountId, databaseId).Time_travel.Bookmark.GetAsync(config => config.QueryParameters.Timestamp = timestamp, cancellationToken).NoSync();
    }

    public async ValueTask<D1TimeTravelRestore200Response?> RestoreDatabase(string accountId, string apiKey, string databaseId, string bookmark, CancellationToken cancellationToken = default)
    {
        ValidateAccount(accountId, apiKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
        ArgumentException.ThrowIfNullOrWhiteSpace(bookmark);
        cancellationToken.ThrowIfCancellationRequested();
        IRequestAdapter adapter = await clientUtil.GetRequestAdapter(apiKey, cancellationToken).NoSync();
        return await BuildDatabase(adapter, accountId, databaseId).Time_travel.Restore.PostAsync(config => config.QueryParameters.Bookmark = bookmark, cancellationToken).NoSync();
    }

    private static void ValidateAccount(string accountId, string apiKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accountId);
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);
    }

    private static void ValidateQuery(D1BatchQuery body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if ((body.D1SingleQuery is null) == (body.D1BatchQueryMultipleQueries is null))
            throw new ArgumentException("Specify exactly one single query or batch.", nameof(body));

        if (body.D1SingleQuery is { } query)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(query.Sql);
            return;
        }

        var batch = body.D1BatchQueryMultipleQueries!.Batch;
        if (batch is null || batch.Count == 0)
            throw new ArgumentException("A batch must contain at least one query.", nameof(body));
        foreach (var statement in batch)
        {
            ArgumentNullException.ThrowIfNull(statement);
            ArgumentException.ThrowIfNullOrWhiteSpace(statement.Sql);
        }
    }

    internal static DatabaseRequestBuilder BuildDatabaseList(IRequestAdapter adapter, string accountId)
    {
        string baseUrl = adapter.BaseUrl ?? throw new InvalidOperationException("The Cloudflare request adapter has no base URL.");
        return new DatabaseRequestBuilder(new Dictionary<string, object> { ["baseurl"] = baseUrl, ["accountId"] = accountId }, adapter);
    }

    internal static WithDatabaseItemRequestBuilder BuildDatabase(IRequestAdapter adapter, string accountId, string databaseId)
    {
        string baseUrl = adapter.BaseUrl ?? throw new InvalidOperationException("The Cloudflare request adapter has no base URL.");
        return new WithDatabaseItemRequestBuilder(new Dictionary<string, object> { ["baseurl"] = baseUrl, ["accountId"] = accountId, ["databaseId"] = databaseId }, adapter);
    }
}
