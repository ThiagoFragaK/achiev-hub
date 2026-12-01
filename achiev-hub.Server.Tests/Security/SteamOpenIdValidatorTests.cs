using System.Collections.Concurrent;
using achiev_hub.Server.Application.Auth.Interfaces;
using achiev_hub.Server.Infrastructure.Auth;
using achiev_hub.Server.Infrastructure.Options;
using Microsoft.AspNetCore.Http;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace achiev_hub.Server.Tests.Security;

public class SteamOpenIdValidatorTests
{
    private static SteamOpenIdValidator Create(
        HttpMessageHandler handler,
        out InMemoryAuthOneTimeTokenRepository tokens,
        SteamOpenIdOptions? options = null)
    {
        tokens = new InMemoryAuthOneTimeTokenRepository();
        var opts = MsOptions.Create(options ?? new SteamOpenIdOptions
        {
            ReturnTo = "https://app.example/api/auth/steam/callback",
            Realm = "https://app.example/",
            OpEndpoint = "https://steamcommunity.com/openid/login",
            ClaimedIdPrefix = "https://steamcommunity.com/openid/id/"
        });
        return new SteamOpenIdValidator(new HttpClient(handler), tokens, opts);
    }

    private static HttpRequest FakeRequest(string host = "app.example", string scheme = "https")
    {
        var context = new DefaultHttpContext();
        context.Request.Scheme = scheme;
        context.Request.Host = new HostString(host);
        return context.Request;
    }

    private static async Task<(string State, string ReturnTo)> BeginLoginAsync(
        SteamOpenIdValidator validator,
        HttpRequest? request = null)
    {
        var state = validator.CreateState();
        var uri = await validator.BuildLoginRedirectUriAsync(state, request ?? FakeRequest());
        var returnTo = Microsoft.AspNetCore.WebUtilities.QueryHelpers
            .ParseQuery(uri.Query)["openid.return_to"].ToString();
        return (state, returnTo);
    }

    [Fact]
    public async Task ValidateCallback_rejects_forged_params_without_check_authentication()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage
        {
            Content = new StringContent("ns:http://specs.openid.net/auth/2.0\nis_valid:false\n")
        });
        var validator = Create(handler, out _);
        var (state, returnTo) = await BeginLoginAsync(validator);

        var query = new QueryCollection(new Dictionary<string, Microsoft.Extensions.Primitives.StringValues>
        {
            ["openid.mode"] = "id_res",
            ["openid.op_endpoint"] = "https://steamcommunity.com/openid/login",
            ["openid.return_to"] = returnTo,
            ["openid.claimed_id"] = "https://steamcommunity.com/openid/id/76561198000000001",
            ["openid.identity"] = "https://steamcommunity.com/openid/id/76561198000000001",
            ["openid.response_nonce"] = "2026-01-01T00:00:00Zunique1",
            ["state"] = state
        });

        var result = await validator.ValidateCallbackAsync(query, state);
        Assert.False(result.Success);
        Assert.Contains("check_authentication", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ValidateCallback_accepts_valid_steam_response_once_only()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage
        {
            Content = new StringContent("ns:http://specs.openid.net/auth/2.0\nis_valid:true\n")
        });
        var validator = Create(handler, out _);
        var (state, returnTo) = await BeginLoginAsync(validator);
        const string nonce = "2026-01-01T00:00:00Zunique2";

        var query = new QueryCollection(new Dictionary<string, Microsoft.Extensions.Primitives.StringValues>
        {
            ["openid.mode"] = "id_res",
            ["openid.op_endpoint"] = "https://steamcommunity.com/openid/login",
            ["openid.return_to"] = returnTo,
            ["openid.claimed_id"] = "https://steamcommunity.com/openid/id/76561198000000001",
            ["openid.identity"] = "https://steamcommunity.com/openid/id/76561198000000001",
            ["openid.response_nonce"] = nonce,
            ["state"] = state
        });

        var first = await validator.ValidateCallbackAsync(query, state);
        Assert.True(first.Success);
        Assert.Equal("76561198000000001", first.SteamId);

        // State already consumed — replay with same state fails even before nonce.
        var (state2, returnTo2) = await BeginLoginAsync(validator);
        var queryReplay = new QueryCollection(new Dictionary<string, Microsoft.Extensions.Primitives.StringValues>
        {
            ["openid.mode"] = "id_res",
            ["openid.op_endpoint"] = "https://steamcommunity.com/openid/login",
            ["openid.return_to"] = returnTo2,
            ["openid.claimed_id"] = "https://steamcommunity.com/openid/id/76561198000000001",
            ["openid.identity"] = "https://steamcommunity.com/openid/id/76561198000000001",
            ["openid.response_nonce"] = nonce,
            ["state"] = state2
        });

        var second = await validator.ValidateCallbackAsync(queryReplay, state2);
        Assert.False(second.Success);
        Assert.Contains("Replay", second.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ValidateCallback_rejects_wrong_op_endpoint()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage
        {
            Content = new StringContent("is_valid:true\n")
        });
        var validator = Create(handler, out _);
        var (state, returnTo) = await BeginLoginAsync(validator);

        var query = new QueryCollection(new Dictionary<string, Microsoft.Extensions.Primitives.StringValues>
        {
            ["openid.mode"] = "id_res",
            ["openid.op_endpoint"] = "https://evil.example/openid",
            ["openid.return_to"] = returnTo,
            ["openid.claimed_id"] = "https://steamcommunity.com/openid/id/76561198000000001",
            ["openid.identity"] = "https://steamcommunity.com/openid/id/76561198000000001",
            ["openid.response_nonce"] = "n",
            ["state"] = state
        });

        var result = await validator.ValidateCallbackAsync(query, state);
        Assert.False(result.Success);
        Assert.Contains("op_endpoint", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task BuildLoginRedirectUri_uses_request_host_when_config_empty()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage());
        var validator = Create(handler, out _, new SteamOpenIdOptions
        {
            PublicOrigin = "",
            ReturnTo = "",
            Realm = "",
            OpEndpoint = "https://steamcommunity.com/openid/login",
            ClaimedIdPrefix = "https://steamcommunity.com/openid/id/"
        });

        var state = validator.CreateState();
        var uri = await validator.BuildLoginRedirectUriAsync(state, FakeRequest("prod.example"));
        var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(uri.Query);

        Assert.Equal(
            $"https://prod.example/api/auth/steam/callback?state={state}",
            query["openid.return_to"].ToString());
        Assert.Equal("https://prod.example/", query["openid.realm"].ToString());
    }

    [Fact]
    public async Task BuildLoginRedirectUri_prefers_PublicOrigin_over_request_host()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage());
        var validator = Create(handler, out _, new SteamOpenIdOptions
        {
            PublicOrigin = "https://canonical.example",
            ReturnTo = "",
            Realm = "",
            OpEndpoint = "https://steamcommunity.com/openid/login",
            ClaimedIdPrefix = "https://steamcommunity.com/openid/id/"
        });

        var state = validator.CreateState();
        var uri = await validator.BuildLoginRedirectUriAsync(state, FakeRequest("internal.example"));
        var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(uri.Query);

        Assert.StartsWith(
            "https://canonical.example/api/auth/steam/callback?",
            query["openid.return_to"].ToString(),
            StringComparison.Ordinal);
        Assert.Equal("https://canonical.example/", query["openid.realm"].ToString());
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) => _responder = responder;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromResult(_responder(request));
    }

    internal sealed class InMemoryAuthOneTimeTokenRepository : IAuthOneTimeTokenRepository
    {
        private readonly ConcurrentDictionary<string, (string? Payload, DateTimeOffset ExpiresAt, DateTimeOffset? ConsumedAt)> _store = new();

        private static string Compose(string purpose, string key) => $"{purpose}\n{key}";

        public Task<bool> TryInsertAsync(
            string purpose,
            string key,
            string? payload,
            DateTimeOffset expiresAt,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(_store.TryAdd(Compose(purpose, key), (payload, expiresAt, null)));
        }

        public Task<string?> TryGetPayloadAsync(
            string purpose,
            string key,
            CancellationToken cancellationToken = default)
        {
            if (!_store.TryGetValue(Compose(purpose, key), out var entry))
            {
                return Task.FromResult<string?>(null);
            }

            if (entry.ConsumedAt is not null || entry.ExpiresAt <= DateTimeOffset.UtcNow)
            {
                return Task.FromResult<string?>(null);
            }

            return Task.FromResult(entry.Payload);
        }

        public Task<(bool Success, string? Payload)> TryConsumeAsync(
            string purpose,
            string key,
            CancellationToken cancellationToken = default)
        {
            var composed = Compose(purpose, key);
            while (true)
            {
                if (!_store.TryGetValue(composed, out var entry))
                {
                    return Task.FromResult((false, (string?)null));
                }

                if (entry.ConsumedAt is not null || entry.ExpiresAt <= DateTimeOffset.UtcNow)
                {
                    return Task.FromResult((false, (string?)null));
                }

                var consumed = entry with { ConsumedAt = DateTimeOffset.UtcNow };
                if (_store.TryUpdate(composed, consumed, entry))
                {
                    return Task.FromResult((true, entry.Payload));
                }
            }
        }

        public Task<int> PurgeExpiredAsync(CancellationToken cancellationToken = default)
        {
            var now = DateTimeOffset.UtcNow;
            var removed = 0;
            foreach (var key in _store.Keys)
            {
                if (!_store.TryGetValue(key, out var entry))
                {
                    continue;
                }

                if (entry.ExpiresAt < now || entry.ConsumedAt is not null)
                {
                    if (_store.TryRemove(key, out _))
                    {
                        removed++;
                    }
                }
            }

            return Task.FromResult(removed);
        }
    }
}
