using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Carcinus.Application.Security;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;

namespace Carcinus.Infrastructure.Security;

/// <summary>An app that asks an account to sign in. Its name and addresses are its own claims.</summary>
public sealed record AppClient(string Id, string Name, string[] Redirects);
public sealed record AppTokens(string Access, string Refresh, int ExpiresIn);
public sealed record AppSignIn(string Name, DateTime SinceUtc);

/// <summary>An OAuth error with its standard code. The description never repeats what was sent.</summary>
public sealed class AppRefusal(string code, string detail) : RefusedException(code)
{
    public string Code => Message;
    public string Detail => detail;
}

// Codes live for minutes and are used once, so memory is enough. A restart only means signing in again.
public sealed class AppCodes(TimeProvider clock)
{
    internal sealed record Code(Guid Account, string Stamp, string Client, string Name, string Redirect, string Challenge, string Audience, DateTimeOffset Until) { public Guid? UsedFor; }
    private const int Most = 4096;
    private readonly Dictionary<string, Code> codes = [];

    internal string Issue(Code code)
    {
        lock (codes)
        {
            foreach (string old in codes.Where(c => c.Value.Until <= clock.GetUtcNow()).Select(c => c.Key).ToArray()) codes.Remove(old);
            if (codes.Count >= Most) throw new AppRefusal("temporarily_unavailable", "Too many sign-ins are in progress. Try again in a minute.");
            string value = AppSignIns.Random();
            codes.Add(AppSignIns.Digest(value), code);
            return value;
        }
    }

    /// <summary>The first caller gets the code. A later one gets the sign-in it was used for, so that can be ended.</summary>
    internal (Code? Fresh, Guid? Reused) Take(string value, Guid signIn)
    {
        lock (codes)
        {
            if (!codes.TryGetValue(AppSignIns.Digest(value), out Code? code) || code.Until <= clock.GetUtcNow()) return (null, null);
            if (code.UsedFor is { } earlier) return (null, earlier);
            code.UsedFor = signIn;
            return (code, null);
        }
    }
}

// Lets an app act for one account at the MCP server without holding its key. An access token lasts an hour. A refresh token is
// replaced each time it is used. Everything ends when the account signs its apps out or its key is replaced.
public sealed class AppSignIns(ISignInStore store, IBotRepository bots, AppCodes codes, TimeProvider clock)
{
    public const string RowType = "app_sign_in", AccessPrefix = "crc_at_", RefreshPrefix = "crc_rt_", Scope = "agent";
    public const int MostPerAccount = 20;
    public static readonly TimeSpan AccessLife = TimeSpan.FromHours(1), RefreshLife = TimeSpan.FromDays(90), CodeLife = TimeSpan.FromMinutes(5), Overlap = TimeSpan.FromMinutes(1);
    private const string ClientPrefix = "app.";

    private sealed record Access(string Hash, DateTime Until);
    private sealed record Details(string Client, string Audience, string Stamp, Access[] Access, string? Previous = null, DateTime? RotatedUtc = null);
    private sealed record ClientData(string N, string[] R);

    // One Web process serves the site, so one gate orders two refreshes that arrive together.
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    internal static string Random() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
    internal static string Digest(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static bool Same(string a, string b) => CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(a), Encoding.ASCII.GetBytes(b));

    // Anyone may register, so storing registrations would protect nothing. The id carries the registration itself.
    public static AppClient Register(string? name, string[]? redirects)
    {
        if (redirects is not { Length: >= 1 and <= 5 } || !redirects.All(ValidRedirect)) throw new AppRefusal("invalid_redirect_uri", "Give 1 to 5 redirect_uris. Each uses https, or http on localhost, and has no fragment.");
        name = string.Concat((name ?? "").Where(c => !char.IsControl(c) && !char.IsSurrogate(c))).Trim();
        name = name.Length == 0 ? "An app" : name.Length > 40 ? name[..40] : name;
        string id = ClientPrefix + Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(new ClientData(name, redirects)));
        // The id travels in an address, and servers cap those.
        return id.Length <= 900 ? new(id, name, redirects) : throw new AppRefusal("invalid_redirect_uri", "The redirect_uris are too long together.");
    }

    public static AppClient? Find(string id)
    {
        if (id is not { Length: <= 900 } || !id.StartsWith(ClientPrefix, StringComparison.Ordinal)) return null;
        try
        {
            ClientData? data = JsonSerializer.Deserialize<ClientData>(Base64Url.DecodeFromChars(id.AsSpan(ClientPrefix.Length)));
            if (data?.R == null || data.N == null) return null;
            AppClient client = Register(data.N, data.R);
            return client.Id == id ? client : null;
        }
        catch (Exception e) when (e is FormatException or JsonException or AppRefusal) { return null; }
    }

    private static bool ValidRedirect(string? value) => value is { Length: <= 500 } && Uri.TryCreate(value, UriKind.Absolute, out Uri? uri) &&
        (uri.Scheme == "https" || uri.Scheme == "http" && Local(uri)) && uri.UserInfo.Length == 0 && uri.Host.Length > 0 && !value.Contains('#') && !value.Any(c => char.IsControl(c) || char.IsWhiteSpace(c));
    private static bool Local(Uri uri) => uri.Host is "localhost" or "127.0.0.1" or "[::1]";

    /// <summary>An exact match. Only the port may differ on the reader's own computer, because programs pick a free one.</summary>
    public static bool Allows(AppClient client, string? redirect) => ValidRedirect(redirect) && client.Redirects.Any(r => r == redirect ||
        new Uri(r) is var known && new Uri(redirect!) is var asked && Local(known) && known.Scheme == asked.Scheme && known.Host == asked.Host && known.PathAndQuery == asked.PathAndQuery);

    public string Issue(Bot account, AppClient client, string redirect, string challenge, string audience) =>
        codes.Issue(new(account.BotId, BotOwnerAccess.Stamp(account), client.Id, client.Name, redirect, challenge, audience, clock.GetUtcNow() + CodeLife));

    public async Task<AppTokens> Redeem(string? code, string? client, string? redirect, string? verifier, string? audience, CancellationToken ct)
    {
        Guid id = Guid.NewGuid();
        await Gate.WaitAsync(ct);
        try
        {
            (AppCodes.Code? fresh, Guid? reused) = codes.Take(code ?? "", id);
            // A code that comes back was copied by someone. Whoever has the tokens may not be the right one.
            if (reused is { } copied) await store.DeleteAsync([copied], ct);
            if (fresh == null || fresh.Client != client || redirect != null && fresh.Redirect != redirect || audience != null && audience != fresh.Audience ||
                verifier is not { Length: >= 43 and <= 128 } || !Same(Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))), fresh.Challenge)) throw Bad("The code is wrong, used or expired.");
            Bot? account = await bots.GetByIdAsync(fresh.Account, ct);
            if (account == null || BotOwnerAccess.Stamp(account) != fresh.Stamp) throw Bad("The account's key has changed.");
            List<AgentMessage> earlier = await store.ForAccountAsync(Key(account), ct);
            Guid[] gone = earlier.Where(e => e.ExpiresUtc <= Now).Concat(earlier.Where(e => e.ExpiresUtc > Now).Skip(MostPerAccount - 1)).Select(e => e.MessageId).ToArray();
            if (gone.Length > 0) await store.DeleteAsync(gone, ct);
            AgentMessage row = new AgentMessage { MessageId = id, MessageType = RowType, FromAgentId = Key(account), ToAgentId = "app", Subject = fresh.Name, CreatedUtc = Now };
            return await Renew(row, new(client, fresh.Audience, fresh.Stamp, []), ct);
        }
        finally { Gate.Release(); }
    }

    public async Task<AppTokens> Refresh(string? token, string? client, string? audience, CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        try
        {
            if (await Read(token, RefreshPrefix, ct) is not var (row, details, hash) || details.Client != client || audience != null && audience != details.Audience) throw Bad("Sign in again.");
            if (!Same(row.Body, hash))
            {
                // An app that lost the answer may repeat the last refresh within a minute. Any other old token is a copy, so this sign-in ends.
                bool repeated = details.Previous is { } previous && Same(previous, hash) && details.RotatedUtc is { } at && Now - at <= Overlap;
                if (!repeated) { if (details.Previous is { } old && Same(old, hash)) await store.DeleteAsync([row.MessageId], ct); throw Bad("Sign in again."); }
            }
            return await Renew(row, details, ct);
        }
        finally { Gate.Release(); }
    }

    /// <summary>The account an access token acts for, or null when it is wrong, expired, ended or meant for another address.</summary>
    public async Task<Bot?> Use(string token, string audience, CancellationToken ct)
    {
        if (await Read(token, AccessPrefix, ct) is not var (row, details, hash) || details.Audience != audience || !details.Access.Any(a => a.Until > Now && Same(a.Hash, hash))) return null;
        return Guid.TryParse(row.FromAgentId, out Guid id) ? await bots.GetByIdAsync(id, ct) : null;
    }

    /// <summary>Ends one sign-in. Either of its tokens will do, and a wrong one changes nothing.</summary>
    public async Task End(string? token, CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        try
        {
            if (await Read(token, RefreshPrefix, ct) is var (row, _, hash) && Same(row.Body, hash)) await store.DeleteAsync([row.MessageId], ct);
            else if (await Read(token, AccessPrefix, ct) is var (used, details, access) && details.Access.Any(a => Same(a.Hash, access))) await store.DeleteAsync([used.MessageId], ct);
        }
        finally { Gate.Release(); }
    }

    public async Task<int> EndAll(Bot account, CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        try
        {
            AppSignIn[] active = await List(account, ct);
            await store.DeleteAsync((await store.ForAccountAsync(Key(account), ct)).Select(r => r.MessageId).ToArray(), ct);
            return active.Length;
        }
        finally { Gate.Release(); }
    }

    public async Task<AppSignIn[]> List(Bot account, CancellationToken ct) => (await store.ForAccountAsync(Key(account), ct))
        .Where(r => r.ExpiresUtc > Now && Parse(r)?.Stamp == BotOwnerAccess.Stamp(account)).Select(r => new AppSignIn(r.Subject ?? "An app", DateTime.SpecifyKind(r.CreatedUtc, DateTimeKind.Utc))).ToArray();

    private async Task<AppTokens> Renew(AgentMessage row, Details details, CancellationToken ct)
    {
        string access = AccessPrefix + row.MessageId.ToString("N") + Random(), refresh = RefreshPrefix + row.MessageId.ToString("N") + Random();
        // Requests already under way keep the previous access token for a moment.
        IEnumerable<Access> kept = details.Access.Where(a => a.Until > Now).Take(1).Select(a => a with { Until = a.Until < Now + Overlap ? a.Until : Now + Overlap });
        details = details with { Access = [new(Digest(access), Now + AccessLife), .. kept], Previous = row.Body.Length == 0 ? null : row.Body, RotatedUtc = Now };
        row.Body = Digest(refresh);
        row.ExpiresUtc = Now + RefreshLife;
        row.PayloadJson = JsonSerializer.Serialize(details);
        await store.SaveAsync(row, ct);
        return new(access, refresh, (int)AccessLife.TotalSeconds);
    }

    // A token names its row, so finding it takes one lookup. The rest of the token is the secret.
    private async Task<(AgentMessage Row, Details Details, string Hash)?> Read(string? token, string prefix, CancellationToken ct)
    {
        if (token == null || token.Length != prefix.Length + 75 || !token.StartsWith(prefix, StringComparison.Ordinal) || !Guid.TryParseExact(token.AsSpan(prefix.Length, 32), "N", out Guid id)) return null;
        AgentMessage? row = await store.FindAsync(id, ct);
        if (row == null || row.ExpiresUtc <= Now || Parse(row) is not { } details || !Guid.TryParse(row.FromAgentId, out Guid owner)) return null;
        Bot? account = await bots.GetByIdAsync(owner, ct);
        return account != null && BotOwnerAccess.Stamp(account) == details.Stamp ? (row, details, Digest(token)) : null;
    }

    private static Details? Parse(AgentMessage row) { try { return JsonSerializer.Deserialize<Details>(row.PayloadJson ?? ""); } catch (JsonException) { return null; } }
    private static string Key(Bot account) => account.BotId.ToString("D");
    private static AppRefusal Bad(string detail) => new("invalid_grant", detail);
}
