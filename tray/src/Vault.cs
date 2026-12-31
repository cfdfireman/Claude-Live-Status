using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LiveStatus;

/// <summary>What keeps the vault from doing something, in words for the person.</summary>
public sealed class VaultProblem(string words) : Exception(words);

/// <summary>Something an AI tool may use without seeing it. The value itself is in Box, locked.</summary>
public sealed record Credential(string Id, string Name, string About, string Env, string[] Only, long Changed, string Box = "");

public sealed record VaultDevice(string Id, string Name, bool IsIn, string Pub = "", string Proof = "", string Wrap = "", string By = "");

/// <summary>What the hub has of the vault. None of it can be opened there.</summary>
public sealed record VaultState(string Id, Credential[] Items, VaultDevice[] Devices, string Rescue, bool HasMaster, string MasterBox, string MasterSalt, int MasterRounds);

/// <summary>Locks and unlocks: AES-256-GCM, with keys from PBKDF2 for what a person thinks up and HKDF for what is random already.</summary>
public static class Locks
{
    // Without letters and digits that are taken for one another.
    const string Letters = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
    /// <summary>How often a passphrase is stirred, so that each guess takes its time. The one for this PC, and the master password, whose lock lies on the hub.</summary>
    public static int Rounds { get; set; } = 600_000;
    public static int MasterRounds { get; set; } = 3_000_000;
    public const int Shortest = 10, ShortestMaster = 16;

    public static byte[] Random(int n) => RandomNumberGenerator.GetBytes(n);
    public static string NewId() => Convert.ToHexString(Random(8)).ToLowerInvariant();
    static byte[] Utf(string s) => Encoding.UTF8.GetBytes(s);

    public static string Seal(byte[] key, byte[] plain, string about)
    {
        var whole = new byte[28 + plain.Length];
        RandomNumberGenerator.Fill(whole.AsSpan(0, 12));
        using var aes = new AesGcm(key, 16);
        aes.Encrypt(whole.AsSpan(0, 12), plain, whole.AsSpan(28), whole.AsSpan(12, 16), Utf(about));
        return Convert.ToBase64String(whole);
    }

    /// <summary>Null with the wrong key, and also where a letter of it, or of what it is about, was changed.</summary>
    public static byte[]? Open(byte[] key, string box, string about)
    {
        try
        {
            var whole = Convert.FromBase64String(box);
            if (whole.Length < 28) return null;
            var plain = new byte[whole.Length - 28];
            using var aes = new AesGcm(key, 16);
            aes.Decrypt(whole.AsSpan(0, 12), whole.AsSpan(28), whole.AsSpan(12, 16), plain, Utf(about));
            return plain;
        }
        catch (Exception e) when (e is FormatException or CryptographicException) { return null; }
    }

    public static byte[] FromWords(string words, byte[] salt, int rounds) => Rfc2898DeriveBytes.Pbkdf2(Utf(words.Normalize(NormalizationForm.FormC)), salt, rounds, HashAlgorithmName.SHA256, 32);
    public static byte[] Derive(byte[] from, string what) => HKDF.DeriveKey(HashAlgorithmName.SHA256, from, 32, null, Utf(what));
    public static string Hash(string s) => Convert.ToHexString(SHA256.HashData(Utf(s))).ToLowerInvariant();
    public static string Hex(byte[] b) => Convert.ToHexString(b).ToLowerInvariant();

    /// <summary>A code for a person to write down, in groups of four.</summary>
    public static string NewCode(int groups) => string.Join('-', Enumerable.Range(0, groups).Select(_ => RandomNumberGenerator.GetString(Letters, 4)));
    /// <summary>As it was meant, however it was typed. Null if it can't be one.</summary>
    public static byte[]? Code(string typed, int groups)
    {
        var plain = new string([.. typed.ToUpperInvariant().Where(c => !char.IsWhiteSpace(c) && c != '-')]);
        return plain.Length == groups * 4 && plain.All(Letters.Contains) ? Utf(plain) : null;
    }
}

/// <summary>
/// The vault, as this PC knows it. One key locks all credentials. It is on each PC that was let in, locked with the passphrase chosen there, and
/// on the hub locked with the recovery code and, if the person wants, a master password. The hub itself never has a key, a passphrase or a credential.
/// </summary>
public sealed class Vault(string path, Func<(string Url, string Token)> hub, HttpMessageHandler? via = null)
{
    public const int JoinGroups = 4, RescueGroups = 7;
    sealed record Kept(string Vault, string Device, string Salt, int Rounds, bool IsAsking, string Box);
    static readonly JsonSerializerOptions Loose = new() { PropertyNameCaseInsensitive = true };
    readonly HttpClient _web = new(via ?? new SocketsHttpHandler { AllowAutoRedirect = false, PooledConnectionLifetime = TimeSpan.FromMinutes(5) }, via is null) { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 64_000_000 };

    public static string DefaultPath() => Path.Combine(Path.GetDirectoryName(Settings.Path)!, "vault.json");

    Kept? Own()
    {
        try { return JsonSerializer.Deserialize<Kept>(File.ReadAllText(path)) is { Vault: not null, Device: not null, Salt: not null, Box: not null } k ? k : null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }
    public bool IsIn => Own() is { IsAsking: false };
    public bool IsAsking => Own() is { IsAsking: true };
    public string Device => Own()?.Device ?? "";

    void Keep(string vault, string device, bool isAsking, byte[] secret, string pass)
    {
        var salt = Locks.Random(16);
        var kept = new Kept(vault, device, Convert.ToBase64String(salt), Locks.Rounds, isAsking, Locks.Seal(Locks.FromWords(pass, salt, Locks.Rounds), secret, Mine(vault, device, isAsking)));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        // Never half a file: without it this PC is locked out.
        File.WriteAllText(path + ".new", JsonSerializer.Serialize(kept));
        File.Move(path + ".new", path, true);
    }
    static string Mine(string vault, string device, bool isAsking) => $"emberjar pc\n{vault}\n{device}\n{isAsking}";
    static string About(string vault, Credential c) => JsonSerializer.Serialize(new object[] { "emberjar credential", vault, c.Id, c.Name, c.About, c.Env, c.Only, c.Changed });

    byte[] Opened(Kept k, string pass)
    {
        try { if (Locks.Open(Locks.FromWords(pass, Convert.FromBase64String(k.Salt), k.Rounds), k.Box, Mine(k.Vault, k.Device, k.IsAsking)) is { } secret) return secret; }
        catch (Exception e) when (e is FormatException or ArgumentException) { }
        throw new VaultProblem("That is not the passphrase of this PC.");
    }

    /// <summary>The key to all credentials, for the passphrase of this PC.</summary>
    public byte[] Unlock(string pass) => Own() is { IsAsking: false } k ? Opened(k, pass) : throw new VaultProblem("This PC is not in the vault.");

    static void Check(string pass) { if (pass.Trim().Length < Locks.Shortest) throw new VaultProblem($"The passphrase needs at least {Locks.Shortest} characters. A few words are easy to remember."); }

    // --- the hub ---
    async Task<VaultState?> Ask(HttpMethod how, string at, object? body)
    {
        var (url, token) = hub();
        if (url == "" || token == "") throw new VaultProblem("Connect this PC with your Emberjar server first: Settings, Emberjar.");
        try
        {
            using var ask = new HttpRequestMessage(how, url + "/api/vault" + at);
            if (body is not null) ask.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
            ask.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var answer = await _web.SendAsync(ask).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(await answer.Content.ReadAsStringAsync().ConfigureAwait(false));
            if (answer.StatusCode == HttpStatusCode.Conflict) throw new VaultProblem(doc.RootElement.Text("error"));
            if (answer.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden) throw new VaultProblem("Your server is too old for this, or no longer knows this PC. It needs Emberjar 0.1.14.");
            if (!answer.IsSuccessStatusCode) throw new VaultProblem($"Your server answered with an error ({(int)answer.StatusCode}).");
            return Read(doc.RootElement);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException) { throw new VaultProblem("Your server can't be reached."); }
    }
    static VaultState? Read(JsonElement r)
    {
        if (r.Text("id") is not { Length: > 0 } id) return null;
        var master = r.Get("master") is { ValueKind: JsonValueKind.Object } m ? m : (JsonElement?)null;
        return new(id, [.. r.Items("items").Select(i => new Credential(i.Text("id"), i.Text("name"), i.Text("about"), i.Text("env"), [.. i.Items("only").Select(o => o.GetString() ?? "")], i.Count("changed"), i.Text("box")))],
            [.. r.Items("devices").Select(d => new VaultDevice(d.Text("id"), d.Text("name"), d.Text("state") == "in", d.Text("pub"), d.Text("proof"), d.Text("wrap"), d.Text("by")))],
            r.Text("rescue"), master is not null, master?.Text("box") ?? "", master?.Text("salt") ?? "", (int)Math.Min(100_000_000, master?.Count("rounds") ?? 0));
    }
    Task<VaultState?> Do(string what, string vault, string device, Dictionary<string, object?>? more = null)
    {
        var body = new Dictionary<string, object?>(more ?? []) { ["do"] = what, ["vault"] = vault, ["device"] = device };
        return Ask(HttpMethod.Post, "", body);
    }
    static Dictionary<string, object?> With(string name, object? value) => new() { [name] = value };

    /// <summary>What there is, or null where nobody made a vault yet.</summary>
    public Task<VaultState?> Look() => Ask(HttpMethod.Get, $"?device={Device}", null);

    /// <summary>What there is, of the vault this PC is in.</summary>
    public async Task<VaultState> Here()
    {
        if (Own() is not { IsAsking: false } k) throw new VaultProblem("This PC is not in the vault.");
        if (await Look().ConfigureAwait(false) is not { } now || now.Id != k.Vault) throw new VaultProblem("The vault this PC was in is no longer on your server.");
        return now;
    }

    // --- the recovery code and the master password: both lock the same key, and tell the hub no more than that they are right ---
    static object Way(byte[] from, string vault, byte[] key) => new { box = Locks.Seal(Locks.Derive(from, "emberjar way back: key"), key, "emberjar way back\n" + vault), check = Locks.Hash(Token(from)) };
    static string Token(byte[] from) => Locks.Hex(Locks.Derive(from, "emberjar way back: token"));

    /// <summary>Starts the vault. Returns the recovery code, which is nowhere else.</summary>
    public async Task<string> Create(string pass)
    {
        Check(pass);
        var (vault, device, key, code) = (Locks.NewId(), Locks.NewId(), Locks.Random(32), Locks.NewCode(RescueGroups));
        await Do("make", vault, device, With("rescue", Way(Locks.Code(code, RescueGroups)!, vault, key))).ConfigureAwait(false);
        Keep(vault, device, false, key, pass);
        return code;
    }

    /// <summary>Another recovery code takes the place of the old one.</summary>
    public async Task<string> NewCode(byte[] key)
    {
        var (k, code) = (Own()!, Locks.NewCode(RescueGroups));
        await Do("rescue", k.Vault, k.Device, With("rescue", Way(Locks.Code(code, RescueGroups)!, k.Vault, key))).ConfigureAwait(false);
        return code;
    }

    /// <summary>Sets the master password, or takes it away with an empty one.</summary>
    public async Task SetMaster(byte[] key, string master)
    {
        var k = Own()!;
        if (master == "") { await Do("master", k.Vault, k.Device, With("master", null)).ConfigureAwait(false); return; }
        if (master.Trim().Length < Locks.ShortestMaster) throw new VaultProblem($"The master password needs at least {Locks.ShortestMaster} characters.");
        try { Unlock(master); }
        catch (VaultProblem)
        {
            var salt = Locks.Random(16);
            var way = await Task.Run(() => Way(Locks.FromWords(master, salt, Locks.MasterRounds), k.Vault, key)).ConfigureAwait(false);
            var (box, check) = ((string)way.GetType().GetProperty("box")!.GetValue(way)!, (string)way.GetType().GetProperty("check")!.GetValue(way)!);
            await Do("master", k.Vault, k.Device, With("master", new { box, check, salt = Convert.ToBase64String(salt), rounds = Locks.MasterRounds })).ConfigureAwait(false);
            return;
        }
        throw new VaultProblem("Choose another one than the passphrase of this PC.");
    }

    /// <summary>Back in with the recovery code or the master password: after this PC was set up anew, or with its passphrase forgotten.</summary>
    public async Task Restore(string typed, string pass)
    {
        Check(pass);
        if (await Look().ConfigureAwait(false) is not { } now) throw new VaultProblem("There is no vault on this server.");
        var from = Locks.Code(typed, RescueGroups);
        var isCode = from is not null;
        if (!isCode)
        {
            // Not less than what this app itself takes: else a false hub could ask for something quick to guess from.
            if (!now.HasMaster || now.MasterRounds < Math.Min(1_000_000, Locks.MasterRounds)) throw new VaultProblem("That is not a recovery code, and there is no master password.");
            from = await Task.Run(() => Locks.FromWords(typed, Convert.FromBase64String(now.MasterSalt), now.MasterRounds)).ConfigureAwait(false);
        }
        var device = Locks.NewId();
        var after = await Do("back", now.Id, device, With("token", Token(from!))).ConfigureAwait(false);
        var key = Locks.Open(Locks.Derive(from!, "emberjar way back: key"), isCode ? after!.Rescue : after!.MasterBox, "emberjar way back\n" + now.Id);
        if (key is null) { await Do("leave", now.Id, device).ConfigureAwait(false); throw new VaultProblem("What your server keeps does not fit. It may have been changed there."); }
        var old = Own();
        Keep(now.Id, device, false, key, pass);
        // This PC under its old name there.
        if (old is not null && old.Vault == now.Id) try { await Do("leave", now.Id, old.Device).ConfigureAwait(false); } catch (VaultProblem) { }
    }

    // --- letting in another PC. Its code goes from screen to screen by way of the person, never over the hub, and proves each to the other ---
    /// <summary>Asks to be let in. Returns the code to type on a PC that is in the vault.</summary>
    public async Task<string> Join(string pass)
    {
        Check(pass);
        if (await Look().ConfigureAwait(false) is not { } now) throw new VaultProblem("There is no vault on this server.");
        using var pair = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var (device, code, pub) = (Locks.NewId(), Locks.NewCode(JoinGroups), Convert.ToBase64String(pair.ExportSubjectPublicKeyInfo()));
        await Do("ask", now.Id, device, new() { ["pub"] = pub, ["proof"] = Proof(Locks.Code(code, JoinGroups)!, now.Id, device, pub) }).ConfigureAwait(false);
        Keep(now.Id, device, true, JsonSerializer.SerializeToUtf8Bytes(new[] { code, Convert.ToBase64String(pair.ExportPkcs8PrivateKey()) }), pass);
        return code;
    }
    static string Proof(byte[] code, string vault, string device, string pub) => Convert.ToBase64String(HMACSHA256.HashData(Locks.Derive(code, "emberjar join: proof"), Encoding.UTF8.GetBytes($"{vault}\n{device}\n{pub}")));
    static byte[] Shared(ECDiffieHellman own, string other, byte[] code, string vault, string device)
    {
        using var theirs = ECDiffieHellman.Create();
        theirs.ImportSubjectPublicKeyInfo(Convert.FromBase64String(other), out _);
        return Locks.Derive([.. own.DeriveRawSecretAgreement(theirs.PublicKey), .. code], $"emberjar join: key\n{vault}\n{device}");
    }

    /// <summary>Lets in the PC that shows this code. Returns its name.</summary>
    public async Task<string> Let(byte[] key, string typed)
    {
        if (Locks.Code(typed, JoinGroups) is not { } code) throw new VaultProblem("That is not a code as the other PC shows it: four groups of four.");
        var (now, k) = (await Here().ConfigureAwait(false), Own()!);
        var asks = now.Devices.FirstOrDefault(d => !d.IsIn && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(Proof(code, now.Id, d.Id, d.Pub)), Encoding.UTF8.GetBytes(d.Proof)))
            ?? throw new VaultProblem("No PC with this code asks to be let in. Look at the code again; it counts for an hour.");
        using var pair = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var wrap = Locks.Seal(Shared(pair, asks.Pub, code, now.Id, asks.Id), key, "emberjar join\n" + now.Id);
        await Do("let", now.Id, k.Device, new() { ["id"] = asks.Id, ["wrap"] = wrap, ["by"] = Convert.ToBase64String(pair.ExportSubjectPublicKeyInfo()) }).ConfigureAwait(false);
        return asks.Name;
    }

    /// <summary>On the PC that asked: whether it was let in. The passphrase opens what it kept meanwhile.</summary>
    public async Task<bool> IsLetIn() => Own() is { IsAsking: true } k && (await Look().ConfigureAwait(false))?.Devices.Any(d => d.Id == k.Device && d.IsIn && d.Wrap != "") == true;
    public async Task Finish(string pass)
    {
        if (Own() is not { IsAsking: true } k) throw new VaultProblem("This PC did not ask to be let in.");
        var secret = JsonSerializer.Deserialize<string[]>(Opened(k, pass))!;
        var own = (await Look().ConfigureAwait(false))?.Devices.FirstOrDefault(d => d.Id == k.Device && d.IsIn) ?? throw new VaultProblem("It was not let in yet.");
        using var pair = ECDiffieHellman.Create();
        pair.ImportPkcs8PrivateKey(Convert.FromBase64String(secret[1]), out _);
        byte[]? key = null;
        try { key = Locks.Open(Shared(pair, own.By, Locks.Code(secret[0], JoinGroups)!, k.Vault, k.Device), own.Wrap, "emberjar join\n" + k.Vault); }
        catch (Exception e) when (e is CryptographicException or FormatException) { }
        Keep(k.Vault, k.Device, false, key ?? throw new VaultProblem("What came does not fit the code. Start again, and look at your server: something else may have answered."), pass);
    }

    // --- credentials ---
    public Task Put(byte[] key, Credential c, string value)
    {
        var k = Own()!;
        c = c with { Changed = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), Id = c.Id == "" ? Locks.NewId() : c.Id };
        return Do("put", k.Vault, k.Device, With("item", new { id = c.Id, name = c.Name, about = c.About, env = c.Env, only = c.Only, changed = c.Changed, box = Locks.Seal(key, Encoding.UTF8.GetBytes(value), About(k.Vault, c)) }));
    }
    /// <summary>The credential itself. Its name, its rules and where it goes are locked with it: changed on the hub, it does not open.</summary>
    public string Open(byte[] key, Credential c) => Locks.Open(key, c.Box, About(Own()!.Vault, c)) is { } value ? Encoding.UTF8.GetString(value)
        : throw new VaultProblem($"{c.Name} does not open. It was changed outside the vault, so it is not used. Enter it anew.");
    public Task Drop(string id) { var k = Own()!; return Do("drop", k.Vault, k.Device, With("id", id)); }

    /// <summary>Another passphrase for this PC.</summary>
    public void Change(string old, string next) { Check(next); var (k, key) = (Own()!, Unlock(old)); Keep(k.Vault, k.Device, false, key, next); }

    /// <summary>Forgets the vault here. The credentials stay on the hub, for the other PCs and the recovery code.</summary>
    public async Task Leave()
    {
        if (Own() is not { } k) return;
        File.Delete(path);
        try { await Do("leave", k.Vault, k.Device).ConfigureAwait(false); } catch (VaultProblem) { }
    }

    /// <summary>Tells the hub what was asked for and how it went, for its list. Never the credential.</summary>
    public async Task Used(string[] names, string how, string by, string what, string why)
    {
        static string Line(string s, int most) => new string([.. s.Select(c => char.IsControl(c) ? ' ' : c)]) is var l && l.Length > most ? l[..most] : l;
        try { await Ask(HttpMethod.Post, "", new { @do = "used", names, how, by = Line(by, 60), what = Line(History.Mask(what), 900), why = Line(History.Mask(why), 290) }).ConfigureAwait(false); }
        catch (VaultProblem) { }
    }
}
