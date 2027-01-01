using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LiveStatus;

/// <summary>The hub's part of the vault (emberjar/hub/lib/vault.mjs), as far as the tray app needs it, and with ways to cheat.</summary>
sealed class VaultHub : HttpMessageHandler
{
    public JsonObject? Kept;
    public List<JsonObject> Used { get; } = [];
    public List<string> Said { get; } = [];
    public Action<JsonObject>? Cheat;
    public bool IsDown, IsOld;
    static HttpResponseMessage Tell(HttpStatusCode code, JsonNode body) => new(code) { Content = new StringContent(body.ToJsonString()) };
    static bool Fits(string token, JsonNode? way) => way is not null && Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant() == (string?)way["check"];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage q, CancellationToken stop)
    {
        if (IsDown) throw new HttpRequestException("no route");
        if (IsOld) return Tell(HttpStatusCode.NotFound, new JsonObject { ["error"] = "There is no such thing here." });
        var text = q.Content is null ? "" : await q.Content.ReadAsStringAsync(stop);
        lock (Said)
        {
            Said.Add(text);
            var m = text == "" ? null : JsonNode.Parse(text)!.AsObject();
            var device = m is null ? q.RequestUri!.Query.Replace("?device=", "") : (string?)m["device"] ?? "";
            if (m is not null && (string?)m["do"] == "used") { Used.Add(m); return Tell(HttpStatusCode.OK, Give("")); }
            if (m is not null && Act(m, device) is { } not) return Tell(HttpStatusCode.Conflict, new JsonObject { ["error"] = not });
            var give = Give(device);
            Cheat?.Invoke(give);
            return Tell(HttpStatusCode.OK, give);
        }
    }
    JsonArray Devices => Kept!["devices"]!.AsArray();
    JsonArray Items => Kept!["items"]!.AsArray();
    JsonNode? Of(JsonArray all, string id) => all.FirstOrDefault(d => (string?)d!["id"] == id);
    string? Act(JsonObject m, string device)
    {
        var what = (string?)m["do"];
        if (what == "make")
        {
            if (Kept is not null) return "There is a vault already.";
            Kept = new() { ["id"] = (string?)m["vault"], ["rescue"] = m["rescue"]!.DeepClone(), ["master"] = null, ["devices"] = new JsonArray(new JsonObject { ["id"] = device, ["name"] = "Desk", ["state"] = "in" }), ["items"] = new JsonArray() };
            return null;
        }
        if (Kept is null || (string?)m["vault"] != (string?)Kept["id"]) return "This is not the vault that is here.";
        switch (what)
        {
            case "ask": Devices.Add(new JsonObject { ["id"] = device, ["name"] = "Laptop", ["state"] = "asks", ["pub"] = (string?)m["pub"], ["proof"] = (string?)m["proof"] }); return null;
            case "back":
                if (!Fits((string)m["token"]!, Kept["rescue"]) && !Fits((string)m["token"]!, Kept["master"])) return "That is not right for this vault.";
                Devices.Add(new JsonObject { ["id"] = device, ["name"] = "New", ["state"] = "in" }); return null;
            case "leave": if (Of(Devices, device) is { } l) Devices.Remove(l); return null;
        }
        if ((string?)Of(Devices, device)?["state"] != "in") return "This computer has not been let in.";
        switch (what)
        {
            case "let": var d = Of(Devices, (string)m["id"]!)!; d["state"] = "in"; d["wrap"] = (string?)m["wrap"]; d["by"] = (string?)m["by"]; break;
            case "put": var i = m["item"]!.DeepClone(); if (Of(Items, (string)i["id"]!) is { } old) Items.Remove(old); Items.Add(i); break;
            case "drop": Items.Remove(Of(Items, (string)m["id"]!)); break;
            case "rescue": Kept["rescue"] = m["rescue"]!.DeepClone(); break;
            case "master": Kept["master"] = m["master"]?.DeepClone(); break;
        }
        return null;
    }
    JsonObject Give(string device)
    {
        if (Kept is null) return new() { ["id"] = null, ["items"] = new JsonArray(), ["devices"] = new JsonArray() };
        var (all, isIn) = (Kept.DeepClone().AsObject(), (string?)Of(Devices, device)?["state"] == "in");
        if (isIn) all["rescue"] = (string?)Kept["rescue"]!["box"]; else { all.Remove("rescue"); foreach (var i in all["items"]!.AsArray()) i!.AsObject().Remove("box"); }
        if (all["master"] is JsonObject m) { m.Remove("check"); if (!isIn) m.Remove("box"); }
        return all;
    }
}

static class VaultTests
{
    const string Pass = "correct horse battery", Secret = "ghp_Made+Up/0123\"456789", Master = "a master password of my own";
    static void Same<T>(T want, T got, string what = "") { if (!Equals(want, got)) throw new Exception($"{what} wanted <{want}>, got <{got}>"); }
    static void Not(string words, Action act)
    {
        try { act(); } catch (VaultProblem e) when (e.Message.Contains(words)) { return; } catch (VaultProblem e) { throw new Exception($"wanted <{words}>, got <{e.Message}>"); }
        throw new Exception($"wanted <{words}>, but it went through");
    }
    static T Now<T>(this Task<T> t) => t.GetAwaiter().GetResult();
    static void Now(this Task t) => t.GetAwaiter().GetResult();
    static Credential Item(string name = "github-token", string env = "GITHUB_TOKEN", params string[] only) => new("", name, "GitHub", env, only, 0);

    /// <summary>What the tests let run: says things about a credential, or does what a program may do.</summary>
    public static int Child(string[] a)
    {
        var s = Environment.GetEnvironmentVariable("GITHUB_TOKEN") ?? "none";
        using var o = Console.OpenStandardOutput();
        void Say(string t) { o.Write(Encoding.UTF8.GetBytes(t)); o.Flush(); }
        switch (a[0])
        {
            case "is": Say(s == a[1] ? "right" : "wrong"); return 7;
            case "forms": Say($"plain {s} base {Convert.ToBase64String(Encoding.UTF8.GetBytes("user:" + s + ":x"))} hex {Convert.ToHexString(Encoding.UTF8.GetBytes(s))} web {Uri.EscapeDataString(s)} end"); Console.Error.Write("bad " + s); return 0;
            case "slow": foreach (var c in "<" + s + ">") { Say(c.ToString()); Thread.Sleep(5); } return 0;
            case "in": Say("got " + Console.In.ReadToEnd().Trim()); return 0;
            case "env": Say($"{Environment.GetEnvironmentVariable("FROM_CALLER") ?? "nothing"} {Environment.CurrentDirectory}"); return 0;
            case "wait": File.WriteAllText(a[1], Environment.ProcessId.ToString()); Say("waits\n"); Thread.Sleep(60_000); return 0;
            default: Say(string.Join('|', a)); return 0;
        }
    }

    /// <summary>With a real hub, a made-up token and the real windows. What emberjar asks for in this time is allowed, by typing the passphrase.</summary>
    public static void Real(string into, string url, string key, string pipe, double seconds) => Picture.OnScreen(() =>
    {
        var folder = Directory.CreateTempSubdirectory("emberjar-real-").FullName; Directory.CreateDirectory(into);
        void Shot(Form w, string name) { Picture.Wait(300); using var b = new Bitmap(w.Width, w.Height); w.DrawToBitmap(b, new(Point.Empty, w.Size)); b.Save(Path.Combine(into, name + ".png")); }
        T Of<T>(Form w, string name) where T : Control => Picture.All(w).OfType<T>().Single(c => c.Name == name);
        void Press(VaultWindow w, string name, string then, params (string, string)[] typed) { foreach (var (f, x) in typed) Of<TextBox>(w, f).Text = x; Of<Button>(w, name).PerformClick(); Picture.Wait(20_000, () => !w.IsBusy && Picture.All(w).Any(c => c.Name == then)); if (!Picture.All(w).Any(c => c.Name == then)) throw new Exception(w.Word); }
        var vault = new Vault(Path.Combine(folder, "vault.json"), () => (url, key));
        using var w = new VaultWindow(vault) { Sure = _ => true }; w.Show(); Picture.Wait(8000, () => Picture.All(w).Any(c => c.Name == "create")); Shot(w, "1-start");
        var clock = Stopwatch.StartNew(); Press(w, "create", "code", ("pass", Pass), ("pass2", Pass), ("master", Master), ("master2", Master)); Console.WriteLine($"made in {clock.ElapsedMilliseconds} ms"); Shot(w, "2-code"); var code = Of<TextBox>(w, "code").Text; Of<CheckBox>(w, "had").Checked = true; Press(w, "next", "list"); Press(w, "add", "save"); Shot(w, "3-add");
        Press(w, "save", "list", ("name", "github-token"), ("about", "Releases of the shop"), ("env", "GITHUB_TOKEN"), ("value", Secret)); Press(w, "add", "save"); Press(w, "save", "list", ("name", "npm-publish"), ("about", "Publishes packages"), ("env", "NPM_TOKEN"), ("value", "npm_madeup0123456"), ("only", "npm publish")); Shot(w, "4-list"); Press(w, "ways", "newcode"); Shot(w, "5-ways"); w.Close();
        using (var other = new VaultWindow(new Vault(Path.Combine(folder, "b", "vault.json"), () => (url, key)))) { other.Show(); Picture.Wait(8000, () => Picture.All(other).Any(c => c.Name == "restore")); Shot(other, "6-in"); Press(other, "join", "code", ("pass", Pass), ("pass2", Pass)); Shot(other, "7-code"); }
        foreach (var way in new[] { code, Master }) { var back = new Vault(Path.Combine(folder, "c" + way.Length, "vault.json"), () => (url, key)); clock.Restart(); Task.Run(() => back.Restore(way, Pass)).Now(); Console.WriteLine($"back in: {back.Open(back.Unlock(Pass), Task.Run(back.Here).Now().Items.First(c => c.Name == "github-token")) == Secret}, {clock.ElapsedMilliseconds} ms"); }
        var ui = new Form(); _ = ui.Handle; using var runner = new Runner(vault, (wish, stop) => AskWindow.Ask(ui, wish, vault, stop), pipe); runner.Start(); Console.WriteLine("ready");
        for (var n = 0; clock.Elapsed.TotalSeconds < seconds && !File.Exists(Path.Combine(into, "stop")); Picture.Wait(100)) if (Application.OpenForms.OfType<AskWindow>().FirstOrDefault(a => a.Once.Enabled) is { } a) { Shot(a, $"ask-{++n}"); a.Pass.Text = Pass; a.Once.PerformClick(); Picture.Wait(5000, () => a.IsDisposed); }
        Directory.Delete(folder, true);
    });

    public static void All(Action<string, Action> test, string temp)
    {
        (Locks.Rounds, Locks.MasterRounds) = (1000, 2000);
        var n = 0;
        string At() => Path.Combine(temp, $"vault{++n}", "vault.json");
        Vault Pc(VaultHub hub, string? at = null) => new(at ?? At(), () => ("http://hub", "ej_x"), hub);

        test("vault: a credential is locked before it leaves the PC, and opens only with the passphrase", () =>
        {
            var (hub, at) = (new VaultHub(), At()); var v = Pc(hub, at);
            Same(null, v.Look().Now()); Same((false, false, ""), (v.IsIn, v.IsAsking, v.Device)); Not("not in the vault", () => v.Unlock(Pass)); Not("not in the vault", () => v.Here().Now()); Not("at least 10", () => v.Create("short").Now());
            var code = v.Create(Pass).Now(); Same(34, code.Length); Same(true, v.IsIn); Not("not the passphrase", () => v.Unlock("another one here"));
            var key = v.Unlock(Pass); v.Put(key, Item(only: "gh"), Secret).Now(); var c = v.Here().Now().Items.Single(); Same(("github-token", "GITHUB_TOKEN", "gh", Secret), (c.Name, c.Env, c.Only[0], v.Open(key, c)));
            // Neither what went to the hub nor what lies on this PC has any of it.
            var all = string.Concat(hub.Said) + File.ReadAllText(at) + hub.Kept!.ToJsonString();
            foreach (var secret in new[] { Secret, Secret[..12], Pass, code, code.Replace("-", ""), Convert.ToBase64String(key), Convert.ToHexString(key) }) Same(false, all.Contains(secret, StringComparison.OrdinalIgnoreCase), secret);
            v.Put(key, c with { About = "changed" }, "another-value").Now(); Same("another-value", v.Open(key, v.Here().Now().Items.Single())); v.Change(Pass, "a new passphrase"); Not("not the passphrase", () => v.Unlock(Pass)); Same(Convert.ToHexString(key), Convert.ToHexString(v.Unlock("a new passphrase")));
            v.Drop(c.Id).Now(); Same(0, v.Here().Now().Items.Length); File.WriteAllText(at, "{"); Same(false, v.IsIn);
        });

        test("vault: what was changed on the hub is not used", () =>
        {
            var hub = new VaultHub(); var v = Pc(hub); v.Create(Pass).Now(); var key = v.Unlock(Pass); v.Put(key, Item(only: "gh"), Secret).Now(); v.Put(key, Item("aws", "AWS"), "other-secret").Now();
            void Changed(Action<JsonObject> how) { hub.Cheat = g => { if (g["items"]!.AsArray().FirstOrDefault(i => (string?)i!["name"] is "github-token" or "gitlab") is JsonObject i) how(i); }; var c = v.Here().Now().Items.First(i => i.Name != "aws"); Not("changed outside", () => v.Open(key, c)); }
            Changed(i => i["only"] = new JsonArray()); Changed(i => i["env"] = "PATH"); Changed(i => i["about"] = "x"); Changed(i => i["name"] = "gitlab"); Changed(i => i["changed"] = 5); Changed(i => i["id"] = "0000000000000000");
            Changed(i => { var b = Convert.FromBase64String((string)i["box"]!); b[^1] ^= 1; i["box"] = Convert.ToBase64String(b); }); Changed(i => i["box"] = "AAAA"); Changed(i => i["box"] = "?"); Changed(i => i["box"] = (string?)hub.Kept!["items"]![1]!["box"]);
            hub.Cheat = g => g["id"] = "ffffffffffffffff"; Not("no longer on your server", () => v.Here().Now()); hub.Cheat = null; Same(2, v.Here().Now().Items.Length);
            hub.IsDown = true; Not("can't be reached", () => v.Here().Now()); hub.IsDown = false; hub.IsOld = true; Not("0.1.14", () => v.Here().Now()); Not("Connect this PC", () => new Vault(At(), () => ("", ""), hub).Look().Now());
        });

        test("vault: after a new Windows the recovery code or the master password brings everything back", () =>
        {
            var hub = new VaultHub(); var old = Pc(hub); var code = old.Create(Pass).Now(); var key = old.Unlock(Pass); old.Put(key, Item(), Secret).Now();
            Vault Fresh() { var v = Pc(hub); return v; }
            void Works(Vault v, string pass) => Same(Secret, v.Open(v.Unlock(pass), v.Here().Now().Items.Single()));
            var a = Fresh(); Not("at least 10", () => a.Restore(code, "x").Now()); a.Restore($"  {code.ToLowerInvariant().Replace("-", " ")} ", "another passphrase").Now(); Works(a, "another passphrase");
            Not("not right", () => Fresh().Restore(Locks.NewCode(Vault.RescueGroups), Pass).Now()); Not("no master password", () => Fresh().Restore(Master, Pass).Now());
            Not("at least 16", () => old.SetMaster(key, "too short").Now()); old.SetMaster(key, Master).Now(); Same(true, old.Here().Now().HasMaster); var b = Fresh(); b.Restore(Master, "third passphrase").Now(); Works(b, "third passphrase"); Works(a, "another passphrase");
            Not("not right", () => Fresh().Restore("a wrong master password", Pass).Now()); Same(false, string.Concat(hub.Said).Contains(Master));
            var same = Pc(new()); same.Create("the same words twice").Now(); Not("another one", () => same.SetMaster(same.Unlock("the same words twice"), "the same words twice").Now());
            // A false hub that asks for something quick to guess from gets nothing.
            hub.Cheat = g => g["master"]!["rounds"] = 1; var said = hub.Said.Count; Not("no master password", () => Fresh().Restore(Master, Pass).Now()); Same(said + 1, hub.Said.Count); hub.Cheat = null;
            hub.Cheat = g => { if (g["rescue"] is not null) g["rescue"] = Locks.Seal(Locks.Random(32), Locks.Random(32), "x"); }; var c = Fresh(); Not("does not fit", () => c.Restore(code, Pass).Now()); Same(false, c.IsIn); hub.Cheat = null;
            var next = old.NewCode(key).Now(); Not("not right", () => Fresh().Restore(code, Pass).Now()); var d = Fresh(); d.Restore(next, Pass).Now(); Works(d, Pass);
            // A forgotten passphrase: the PC comes back under a new entry, and the old one goes.
            var was = old.Device; old.Restore(next, "now I know it").Now(); Works(old, "now I know it"); Same(false, old.Here().Now().Devices.Any(x => x.Id == was));
            old.SetMaster(old.Unlock("now I know it"), "").Now(); Not("no master password", () => Fresh().Restore(Master, Pass).Now()); Not("no vault", () => Pc(new()).Restore(code, Pass).Now());
        });

        test("vault: another PC gets in by the code on its screen, and a hub that swaps keys gets nothing", () =>
        {
            var hub = new VaultHub(); var desk = Pc(hub); desk.Create(Pass).Now(); var key = desk.Unlock(Pass); desk.Put(key, Item(), Secret).Now();
            Not("no vault", () => Pc(new()).Join(Pass).Now()); var lap = Pc(hub); var code = lap.Join("laptop passphrase").Now(); Same((false, true, false), (lap.IsIn, lap.IsAsking, lap.IsLetIn().Now()));
            Not("not in the vault", () => lap.Unlock("laptop passphrase")); Not("not let in yet", () => lap.Finish("laptop passphrase").Now()); Not("four groups", () => desk.Let(key, "ABC").Now()); Not("No PC with this code", () => desk.Let(key, Locks.NewCode(4)).Now());
            Same("Laptop", desk.Let(key, code.ToLowerInvariant()).Now()); Same(true, lap.IsLetIn().Now()); Not("not the passphrase", () => lap.Finish("something else").Now()); lap.Finish("laptop passphrase").Now(); Same(Secret, lap.Open(lap.Unlock("laptop passphrase"), lap.Here().Now().Items.Single())); Not("did not ask", () => lap.Finish("laptop passphrase").Now());
            // The hub puts a key of its own where that of the new PC stood.
            var two = Pc(hub); var second = two.Join("laptop passphrase").Now(); using var own = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256); var pub = Convert.ToBase64String(own.ExportSubjectPublicKeyInfo());
            hub.Cheat = g => { foreach (var d in g["devices"]!.AsArray()) if ((string?)d!["state"] == "asks") d["pub"] = pub; }; Not("No PC with this code", () => desk.Let(key, second).Now()); hub.Cheat = null;
            // Or it answers the new PC itself, with a vault key it knows.
            hub.Cheat = g => { foreach (var d in g["devices"]!.AsArray()) if ((string?)d!["id"] == two.Device) { d["state"] = "in"; d["by"] = pub; d["wrap"] = Locks.Seal(Locks.Random(32), Locks.Random(32), "emberjar join\n" + (string?)g["id"]); } };
            Same(true, two.IsLetIn().Now()); Not("does not fit the code", () => two.Finish("laptop passphrase").Now()); Same(false, two.IsIn); hub.Cheat = null;
            var device = two.Device; two.Leave().Now(); Same((false, false), (two.IsAsking, hub.Kept!.ToJsonString().Contains(device))); two.Leave().Now();
        });

        test("vault: credentials are hidden in what a program prints, however it comes", () =>
        {
            string Hide(string secret, byte[] all, int step) { var (r, got) = (new Redactor([secret]), new MemoryStream()); for (var i = 0; i < all.Length; i += step) got.Write(r.Feed(all.AsSpan(i, Math.Min(step, all.Length - i)))); got.Write(r.End()); return Encoding.Latin1.GetString(got.ToArray()); }
            string[] forms = [Secret, Uri.EscapeDataString(Secret), JsonSerializer.Serialize(Secret)[1..^1], Secret.Replace("\"", "\\\""), Convert.ToHexString(Encoding.UTF8.GetBytes(Secret)), Convert.ToHexString(Encoding.UTF8.GetBytes(Secret)).ToLowerInvariant()];
            foreach (var step in new[] { 1, 3, 7, 4096 })
            {
                foreach (var f in forms) Same("a [hidden] b", Hide(Secret, Encoding.UTF8.GetBytes($"a {f} b"), step), f);
                Same("[hidden][hidden]!", Hide(Secret, Encoding.UTF8.GetBytes(Secret + Secret + "!"), step)); Same("a[hidden]", Hide(Secret, [(byte)'a', .. Encoding.Unicode.GetBytes(Secret)], step));
                // What only begins like one is printed after all.
                Same("x " + Secret[..9], Hide(Secret, Encoding.UTF8.GetBytes("x " + Secret[..9]), step)); Same("ghghp_ and more", Hide(Secret, "ghghp_ and more"u8.ToArray(), step));
                for (var before = 0; before < 4; before++)
                    foreach (var after in new[] { "", ":x", "tail" })
                    {
                        var whole = Convert.ToBase64String(Encoding.UTF8.GetBytes(new string('u', before) + Secret + after)); var got = Hide(Secret, Encoding.UTF8.GetBytes(whole), step);
                        // At most a letter at each end is left, which holds less than one byte of it.
                        Same(true, got.Contains("[hidden]") && got.Replace("[hidden]", "").Length <= whole.Length - Secret.Length * 8 / 6 + 2, whole);
                    }
            }
            Same("k\r\n[hidden]\r\n[hidden]\r\n", Hide("-----BEGIN KEY-----\nMIIBmadeupmadeup\n", "k\r\n-----BEGIN KEY-----\r\nMIIBmadeupmadeup\r\n"u8.ToArray(), 5));
        });

        test("vault: which program a command is, and what a rule allows", () =>
        {
            var (dir, folder) = (Directory.CreateDirectory(Path.Combine(temp, "bin")).FullName, Directory.CreateDirectory(Path.Combine(temp, "work")).FullName);
            foreach (var f in new[] { Path.Combine(dir, "tool.cmd"), Path.Combine(dir, "both.exe"), Path.Combine(dir, "both.cmd"), Path.Combine(folder, "planted.exe"), Path.Combine(folder, "tool.exe") }) File.WriteAllText(f, "");
            string? Of(string p) => Runner.Find(p, folder, $"relative;{dir}") is { } f ? Path.GetRelativePath(temp, f) : null;
            // What only lies in the folder is not taken for a program of that name.
            Same((@"bin\tool.cmd", @"bin\both.exe", @"bin\both.cmd", null, @"work\planted.exe", @"work\planted.exe"), (Of("tool"), Of("both"), Of("both.cmd"), Of("planted"), Of(@".\planted"), Of("./planted.exe"))); Same((null, null, null), (Of(""), Of("a\"b"), Of("nothing")));
            bool Ok(string rule, params string[] c) => Runner.IsAllowed([rule], c);
            Same((true, true, true, false, false, false, false), (Ok("gh", "gh", "x"), Ok("gh", "GH.exe"), Ok("gh release", "gh", "release", "list"), Ok("gh release", "gh", "repo"), Ok("gh release", "gh"), Ok("gh", @"C:\evil\gh.exe"), Ok(" ", "gh"))); Same(true, Runner.IsAllowed([], ["x"]));
            Same(("Claude Code", "Codex", "pwsh.exe", "A program"), (Runner.AiOf(["emberjar.exe", "bash.exe", "claude.exe", "Code.exe"]), Runner.AiOf(["emberjar.exe", "codex.exe"]), Runner.AiOf(["emberjar.exe", "pwsh.exe"]), Runner.AiOf([])));
            var w = new Wish("x", [], @"C:\a\gh.exe", ["a b", "say \"x\"", ""], folder, "", []); Same("gh.exe \"a b\" \"say \\\"x\\\"\" \"\"", w.Command); Same((false, true), (w.IsOpenEnded, (w with { Program = @"C:\pwsh.exe" }).IsOpenEnded)); Same(true, Runner.SearchPath().Contains("System32", StringComparison.OrdinalIgnoreCase));
            Same(true, Host.Above(Environment.ProcessId)[0].StartsWith("Tests", StringComparison.OrdinalIgnoreCase)); Same(0, Host.Above(-5).Length);
        });

        // --- the whole way: the emberjar program, the tray app's part, a command ---
        var cli = new Lazy<string>(() => { var at = Path.Combine(temp, "cli", "emberjar.exe"); Directory.CreateDirectory(Path.GetDirectoryName(at)!); using var from = typeof(Vault).Assembly.GetManifestResourceStream("emberjar.exe")!; using var to = File.Create(at); from.CopyTo(to); return at; });
        var self = Environment.ProcessPath!;
        (int Code, string Out, string Err) Emberjar(string pipe, string[] args, string input = "", string? folder = null, Action<Process>? meanwhile = null)
        {
            var i = new ProcessStartInfo(cli.Value, args) { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, WorkingDirectory = folder ?? temp, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8 };
            i.Environment["EMBERJAR_PIPE"] = pipe; i.Environment["FROM_CALLER"] = "leaks";
            using var p = Process.Start(i)!; var (o, e) = (p.StandardOutput.ReadToEndAsync(), p.StandardError.ReadToEndAsync());
            meanwhile?.Invoke(p); if (!p.HasExited) { p.StandardInput.Write(input); p.StandardInput.Close(); }
            if (!p.WaitForExit(20_000)) { p.Kill(true); throw new Exception("emberjar did not end: " + string.Join(' ', args)); }
            return (p.ExitCode, o.Now(), e.Now());
        }
        (VaultHub, Vault, List<Wish>, string) Ready(Func<Wish, Vault, CancellationToken, Task<Verdict>> say, out Runner runner, Func<DateTimeOffset>? clock = null, params string[] only)
        {
            var hub = new VaultHub(); var v = Pc(hub); v.Create(Pass).Now(); v.Put(v.Unlock(Pass), Item(only: only), Secret).Now();
            var (asked, pipe) = (new List<Wish>(), $"emberjar-test-{Environment.ProcessId}-{++n}"); runner = new Runner(v, (w, stop) => { lock (asked) asked.Add(w); return say(w, v, stop); }, pipe, clock); runner.Start(); return (hub, v, asked, pipe);
        }
        string[] Go(params string[] child) => ["run", "--with", "github-token", "--why", "to try it", "--", self, "child", .. child];

        test("emberjar: an approved command gets the credential, the caller never does", () =>
        {
            var (hub, v, asked, pipe) = Ready((w, v, _) => Task.FromResult(new Verdict(v.Unlock(Pass))), out var runner); using var _ = runner;
            var a = Emberjar(pipe, Go("is", Secret)); Same((7, "right"), (a.Code, a.Out), a.Err); Same(true, a.Err.Contains("Waiting for the person")); var w = asked.Single(); Same((self, "to try it", temp, "github-token"), (w.Program, w.Why, w.Folder, w.With[0].Name)); Same("emberjar.exe", w.Above[0]);
            var b = Emberjar(pipe, Go("forms")); foreach (var bad in new[] { Secret, Secret[..10], Convert.ToHexString(Encoding.UTF8.GetBytes(Secret)), Uri.EscapeDataString(Secret) }) Same(false, (b.Out + b.Err).Contains(bad), bad); Same(true, b.Out.StartsWith("plain [hidden] base ") && b.Out.EndsWith("web [hidden] end") && b.Err.EndsWith("bad [hidden]"), b.Out + b.Err);
            Same("<[hidden]>", Emberjar(pipe, Go("slow")).Out); Same("got hello", Emberjar(pipe, Go("in"), "hello").Out); Same("args|a b|\"q\"|\u00fc|", Emberjar(pipe, Go("args", "a b", "\"q\"", "\u00fc", "")).Out);
            // A variable of the caller could send the credential elsewhere: it does not come along.
            Same($"nothing {temp}", Emberjar(pipe, Go("env")).Out);
            Same((0, "github-token  as GITHUB_TOKEN  GitHub"), (Emberjar(pipe, ["list"]) is var l ? l.Code : 0, l.Out.Trim())); Thread.Sleep(200); var used = hub.Used[0]; Same(("once", "to try it", true, false), ((string?)used["how"], (string?)used["why"], ((string)used["what"]!).Contains("child is"), string.Concat(hub.Said).Contains(Secret[..12]) && !((string)used["what"]!).Contains(Secret[..12])));
        });

        test("emberjar: no is no, and what does not fit is not even asked", () =>
        {
            var isLate = false; var (hub, v, asked, pipe) = Ready((_, _, _) => Task.FromResult(new Verdict(null, false, isLate)), out var runner, null, "tool", Path.GetFileName(self)); using var _ = runner;
            var bin = Path.Combine(temp, "bin2"); Directory.CreateDirectory(bin); File.WriteAllText(Path.Combine(bin, "tool.cmd"), "@echo ran"); var before = Environment.GetEnvironmentVariable("PATH"); Environment.SetEnvironmentVariable("PATH", before + ";" + bin + ";" + Path.GetDirectoryName(self));
            try
            {
                void Never(string words, params string[] a) { var had = asked.Count; var r = Emberjar(pipe, ["run", .. a]); Same((Runner.Refused, "", true), (r.Code, r.Out, r.Err.Contains(words)), r.Err); Same(had, asked.Count); }
                Never("no credential named x", "--with", "x", "--", "tool"); Never("was not found", "--with", "github-token", "--", "not-there-at-all"); Never("only for commands that begin with tool or", "--with", "github-token", "--", "cmd", "/c", "set");
                foreach (var bad in new[] { "a&b", "%PATH%", "x|y", "a\"b", "^", "a\nb" }) Never("is a batch file", "--with", "github-token", "--", "tool", bad);
                Never("emberjar run --with <name>", "--", "tool"); Never("emberjar run --with <name>", "--with", "github-token"); Never("emberjar run --with <name>", "--with", "github-token", "--wat");
                var no = Emberjar(pipe, ["run", "--with", "github-token", "--", "tool", "x"]); Same((125, "", true), (no.Code, no.Out, no.Err.Contains("The person said no"))); isLate = true; var late = Emberjar(pipe, ["run", "--with", "github-token", "tool"]).Err; Same(true, late.Contains("within 5 minutes"), "late: " + late);
                Same(2, asked.Count); Thread.Sleep(200); Same("late,no,refused", string.Join(',', hub.Used.Select(u => (string?)u["how"]).Distinct().Order()));
                hub.IsDown = true; var down = Emberjar(pipe, ["list"]).Err; Same(true, down.Contains("can't be reached"), "down: " + down); hub.IsDown = false; v.Leave().Now(); var left = Emberjar(pipe, ["list"]).Err; Same(true, left.Contains("not in the vault"), "left: " + left);
                var h = Emberjar(pipe, ["--help"]); Same((0, true), (h.Code, h.Out.Contains("emberjar list")), "help: " + h.Out); Same((125, true), (Emberjar("nobody-here", ["list"]) is var none ? none.Code : 0, none.Err.Contains("does not answer")));
            }
            finally { Environment.SetEnvironmentVariable("PATH", before); }
        });

        test("emberjar: for an hour means this very command only", () =>
        {
            var now = DateTimeOffset.UtcNow; var (hub, v, asked, pipe) = Ready((w, v, _) => Task.FromResult(new Verdict(v.Unlock(Pass), true)), out var runner, () => now); using var _ = runner; var other = Directory.CreateDirectory(Path.Combine(temp, "other")).FullName;
            int Asks(string? folder, params string[] c) { var had = asked.Count; Same(0, Emberjar(pipe, Go(c), "", folder).Code); return asked.Count - had; }
            Same((1, 0, 1, 1), (Asks(null, "a", "1"), Asks(null, "a", "1"), Asks(null, "a", "2"), Asks(other, "a", "1"))); Same(3, runner.Allowed);
            now += TimeSpan.FromMinutes(61); Same((0, 1, 0), (runner.Allowed, Asks(null, "a", "1"), Asks(null, "a", "1"))); runner.Forget(); Same(1, Asks(null, "a", "1"));
            // Once it was changed, the answer from before no longer counts.
            v.Put(v.Unlock(Pass), v.Here().Now().Items.Single(), "another-value").Now(); Same(1, Asks(null, "a", "1"));
        });

        test("emberjar: input that the question does not show is told, and is allowed once only", () =>
        {
            var (_, _, asked, pipe) = Ready((w, v, _) => Task.FromResult(new Verdict(v.Unlock(Pass), true)), out var runner); using var _ = runner;
            Same(("got hello", 1), (Emberjar(pipe, Go("in"), "hello").Out, asked.Count)); Same((Input.Some, 0), (asked[0].Input, runner.Allowed), "not for an hour"); Same("got hello", Emberjar(pipe, Go("in"), "hello").Out); Same(2, asked.Count);
            Same("got ", Emberjar(pipe, Go("in")).Out); Same((3, Input.None, 1), (asked.Count, asked[2].Input, runner.Allowed)); Same(("got ", 3), (Emberjar(pipe, Go("in")).Out, asked.Count));
            // Allowed without input, and some comes after all: before it runs it is asked anew, and later it is ended.
            Same(("got hello", 4), (Emberjar(pipe, Go("in"), "hello").Out, asked.Count));
            var late = Emberjar(pipe, Go("in"), "too late", null, _ => Thread.Sleep(2500)); Same((true, false, 4), (late.Err.Contains("now it was given some"), late.Out.Contains("too late"), asked.Count), late.Err);
        });

        test("emberjar: when the caller goes away, so do the question and the command", () =>
        {
            var gone = false; var (_, _, asked, pipe) = Ready(async (_, _, stop) => { try { await Task.Delay(15_000, stop); } catch (OperationCanceledException) { gone = true; throw; } return new(null); }, out var runner); using (runner)
            {
                Emberjar(pipe, Go("a"), "", null, p => { Picture.Wait(8000, () => asked.Count > 0); p.Kill(); }); Picture.Wait(3000, () => gone); Same(true, gone);
            }
            var (_, _, _, second) = Ready((w, v, _) => Task.FromResult(new Verdict(v.Unlock(Pass))), out var other); using var __ = other; var file = Path.Combine(temp, "runs.txt");
            Emberjar(second, Go("wait", file), "", null, p => { Picture.Wait(8000, () => File.Exists(file) && new FileInfo(file).Length > 0); p.Kill(); });
            var pid = int.Parse(File.ReadAllText(file)); Picture.Wait(5000, () => !Host.IsAlive(pid)); Same(false, Host.IsAlive(pid), "the command still runs");
        });

        test("emberjar: the line belongs to the person and nobody else, also where the app runs as administrator", () =>
        {
            var me = System.Security.Principal.WindowsIdentity.GetCurrent().User!; var sid = typeof(System.Security.Principal.SecurityIdentifier);
            void Mine(System.IO.Pipes.PipeSecurity s) { Same(me, s.GetOwner(sid)); Same(me.Value, string.Join(',', s.GetAccessRules(true, true, sid).Cast<System.Security.AccessControl.AuthorizationRule>().Select(r => r.IdentityReference.Value))); }
            Mine(Runner.Access());
            var (_, _, _, pipe) = Ready((_, _, _) => Task.FromResult(new Verdict(null)), out var runner); using var _ = runner;
            using var line = new System.IO.Pipes.NamedPipeClientStream(".", pipe); line.Connect(3000); Mine(System.IO.Pipes.PipesAclExtensions.GetAccessControl(line));
            // Shut to this program, as it is from below when the app runs as administrator.
            var others = Runner.Access(); others.AddAccessRule(new(new System.Security.Principal.SecurityIdentifier("S-1-5-18"), System.IO.Pipes.PipeAccessRights.FullControl, System.Security.AccessControl.AccessControlType.Allow)); others.RemoveAccessRuleSpecific(new(me, System.IO.Pipes.PipeAccessRights.FullControl, System.Security.AccessControl.AccessControlType.Allow));
            using var shut = System.IO.Pipes.NamedPipeServerStreamAcl.Create("shut-" + pipe, System.IO.Pipes.PipeDirection.InOut, 1, System.IO.Pipes.PipeTransmissionMode.Byte, System.IO.Pipes.PipeOptions.None, 0, 0, others);
            var r = Emberjar("shut-" + pipe, ["list"]); Same((Runner.Refused, true), (r.Code, r.Err.Contains("started as administrator")), r.Err);
        });

        test("emberjar: when the app closes, a command does not run on, and what it does not understand it says", () =>
        {
            var (_, _, _, pipe) = Ready((w, v, _) => Task.FromResult(new Verdict(v.Unlock(Pass))), out var runner); var file = Path.Combine(temp, "closes.txt");
            Emberjar(pipe, Go("wait", file), "", null, _ => { Picture.Wait(8000, () => File.Exists(file) && new FileInfo(file).Length > 0); runner.Dispose(); });
            var pid = int.Parse(File.ReadAllText(file)); Picture.Wait(5000, () => !Host.IsAlive(pid)); Same(false, Host.IsAlive(pid), "the command still runs");
            var (_, _, asked, second) = Ready((w, v, _) => Task.FromResult(new Verdict(v.Unlock(Pass))), out var other); using var __ = other;
            foreach (var odd in new byte[][] { [(byte)'Z', 0, 0, 0, 0], [(byte)'R', 2, 0, 0, 0, 9, 9], [(byte)'R', 4, 0, 0, 0, 255, 255, 255, 255] })
            {
                using var raw = new System.IO.Pipes.NamedPipeClientStream(".", second); raw.Connect(3000); raw.Write(odd); var head = new byte[5]; raw.ReadExactly(head); var words = new byte[BitConverter.ToInt32(head, 1)]; raw.ReadExactly(words);
                Same(('M', true), ((char)head[0], Encoding.UTF8.GetString(words).Contains("do not fit together")));
            }
            Same(0, asked.Count);
            var broken = Path.Combine(temp, "broken.exe"); File.WriteAllText(broken, "not a program"); var r = Emberjar(second, ["run", "--with", "github-token", "--", broken]);
            Same((Runner.Refused, true, false), (r.Code, r.Err.Contains("could not be started"), r.Err.Contains(Secret)), r.Err);
        });

        // --- the windows ---
        static T Of<T>(Form w, string name) where T : Control => Picture.All(w).OfType<T>().Single(c => c.Name == name);
        static bool Has(Form w, string name) => Picture.All(w).Any(c => c.Name == name);
        static void Press(VaultWindow w, string name, params (string Field, string Text)[] typed) { foreach (var (f, x) in typed) Of<TextBox>(w, f).Text = x; Of<Button>(w, name).PerformClick(); Picture.Wait(8000, () => !w.IsBusy); }
        static void Until(VaultWindow w, string name) { Picture.Wait(8000, () => !w.IsBusy && Has(w, name)); if (!Has(w, name)) throw new Exception($"no {name}: {w.Word} [{string.Join(", ", Picture.All(w).Select(c => c.Name).Where(x => x != ""))}]"); }

        test("credentials window: from the first passphrase to a credential, and back in after a new Windows", () => Picture.OnScreen(() =>
        {
            var (hub, changed) = (new VaultHub { IsDown = true }, 0); var v = Pc(hub); using var w = new VaultWindow(v, () => changed++) { Sure = _ => true }; w.Show(); Until(w, "again"); hub.IsDown = false; Press(w, "again"); Until(w, "create");
            Press(w, "create", ("pass", Pass), ("pass2", Pass + "x")); Same(true, w.Word.Contains("not the same")); Press(w, "create", ("pass2", Pass), ("master", "short"), ("master2", "short")); Same(true, w.Word.Contains("at least 16")); Press(w, "create", ("pass", Master), ("pass2", Master), ("master", Master), ("master2", Master)); Same(true, w.Word.Contains("Choose another"));
            Press(w, "create", ("pass", Pass), ("pass2", Pass)); Until(w, "code"); var code = Of<TextBox>(w, "code").Text; Same(1, changed); Same(false, Of<Button>(w, "next").Enabled); Of<CheckBox>(w, "had").Checked = true; Press(w, "next"); Until(w, "list");
            Press(w, "edit"); Same(true, w.Word.Contains("Choose one")); Press(w, "add"); Press(w, "save", ("name", "Git Hub")); Same(true, w.Word.Contains("small letters")); Of<TextBox>(w, "name").Text = "github-token"; Same("GITHUB_TOKEN", Of<TextBox>(w, "env").Text);
            foreach (var (value, about, words) in new[] { ("short", "", "at least 8"), (Secret, "it is " + Secret, "AI tools can read"), ("", "", "at least 8") }) { Press(w, "save", ("value", value), ("about", about)); Same(true, w.Word.Contains(words), w.Word); }
            Press(w, "save", ("env", "Path"), ("value", Secret), ("about", "GitHub")); Same(true, w.Word.Contains("Choose another variable")); Press(w, "save", ("env", "GITHUB_TOKEN"), ("only", "gh release\r\n\r\n gh pr ")); Until(w, "list"); var c = v.Here().Now().Items.Single(); Same(("gh release,gh pr", Secret), (string.Join(',', c.Only), v.Open(v.Unlock(Pass), c)));
            Of<ListView>(w, "list").Items[0].Selected = true; Press(w, "edit"); Until(w, "save"); Same("", Of<TextBox>(w, "value").Text); Press(w, "save", ("about", "for releases")); Until(w, "list"); c = v.Here().Now().Items.Single(); Same(("for releases", Secret), (c.About, v.Open(v.Unlock(Pass), c)));
            Press(w, "ways"); Press(w, "setmaster"); Same(true, w.Word.Contains("Type a master")); Press(w, "setmaster", ("master", Master), ("master2", Master)); Until(w, "list"); Same(true, w.Word.Contains("is set")); Press(w, "ways"); Until(w, "nomaster"); Press(w, "nomaster"); Until(w, "list"); Same(false, v.Here().Now().HasMaster);
            Press(w, "ways"); Press(w, "newcode"); Until(w, "code"); var next = Of<TextBox>(w, "code").Text; Same(false, next == code); Of<CheckBox>(w, "had").Checked = true; Press(w, "next"); Until(w, "list");
            Press(w, "change"); Press(w, "ok", ("old", "wrong"), ("pass", "a new passphrase"), ("pass2", "a new passphrase")); Same(true, w.Word.Contains("not the passphrase")); Press(w, "ok", ("old", Pass)); Until(w, "list"); v.Unlock("a new passphrase");
            // Closed, everything is locked again.
            w.Close(); using var x = new VaultWindow(v) { Sure = _ => true }; x.Show(); Until(x, "unlock"); Press(x, "unlock", ("pass", "nonsense")); Same(true, x.Word.Contains("not the passphrase")); Press(x, "unlock", ("pass", "a new passphrase")); Until(x, "list");
            // Another PC, by its code.
            using var lap = new VaultWindow(Pc(hub)); lap.Show(); Until(lap, "join"); Press(lap, "join", ("pass", "laptop passphrase"), ("pass2", "laptop passphrase")); Until(lap, "code"); Press(x, "let"); Press(x, "ok", ("code", "no code")); Same(true, x.Word.Contains("four groups")); Press(x, "ok", ("code", Of<TextBox>(lap, "code").Text)); Until(x, "list"); Same(true, x.Word.StartsWith("Laptop is in")); Until(lap, "list"); lap.Close();
            // Windows set up anew: a PC that knows nothing gets back in.
            using var fresh = new VaultWindow(Pc(hub)); fresh.Show(); Until(fresh, "restore"); Press(fresh, "restore", ("pass", Pass), ("pass2", Pass), ("way", code)); Same(true, fresh.Word.Contains("not right")); Press(fresh, "restore", ("way", next)); Until(fresh, "list"); fresh.Close();
            Of<ListView>(x, "list").Items[0].Selected = true; Press(x, "remove"); Until(x, "list"); Same(0, v.Here().Now().Items.Length); Press(x, "leave"); Until(x, "restore"); Same(false, v.IsIn); x.Close();
            // Asked, and the app was started anew before the answer came.
            var late = Pc(hub); var shown = late.Join("laptop passphrase").Now(); using var y = new VaultWindow(late); y.Show(); Until(y, "anew"); Same(false, Has(y, "code")); var other = Pc(hub); other.Restore(next, Pass).Now(); other.Let(other.Unlock(Pass), shown).Now(); Until(y, "finish"); Press(y, "finish", ("pass", "laptop passphrase")); Until(y, "list"); y.Close();
            using var z = new VaultWindow(Pc(hub)); z.Show(); Until(z, "join"); Press(z, "join", ("pass", Pass), ("pass2", Pass)); Until(z, "anew"); Press(z, "anew"); Until(z, "join");
        }));

        test("credentials window: a code can be read whole at any scaling, and Enter presses no button that is gone", () => Picture.OnScreen(() =>
        {
            var v = Pc(new()); using var w = new VaultWindow(v) { Sure = _ => true }; w.Show(); Until(w, "create"); Picture.ScaleTo(w, 192); Press(w, "create", ("pass", Pass), ("pass2", Pass)); Until(w, "code");
            var box = Of<TextBox>(w, "code"); Same(true, box.ClientSize.Width > TextRenderer.MeasureText(box.Text, box.Font).Width, $"{box.Width} {w.DeviceDpi}"); Same(true, w.RectangleToClient(box.RectangleToScreen(box.ClientRectangle)).Right <= w.ClientSize.Width); Same((true, false), (w.IsShowingCode, w.MinimizeBox));
            Of<CheckBox>(w, "had").Checked = true; Press(w, "next"); Until(w, "list"); Same((false, null), (w.IsShowingCode, w.AcceptButton)); Press(w, "add"); var save = w.AcceptButton; Same(true, save is Button { IsDisposed: false }); w.Close();
        }));

        test("approval window: shows all of the command, takes only the passphrase, and no answer is no", () => Picture.OnScreen(() =>
        {
            var v = Pc(new()); v.Create(Pass).Now(); var wish = new Wish("Claude Code", ["emberjar.exe", "bash.exe", "claude.exe"], @"C:\x\powershell.exe", ["-c", "a\nb\u202ec"], temp, "to test", [Item()]);
            using (var w = new AskWindow(wish, v))
            {
                w.Show(); var text = string.Join('\n', Picture.All(w).Select(c => c.Text)); foreach (var part in new[] { "Claude Code wants to use github-token", "to test", @"C:\x\powershell.exe", temp, "bash.exe, from claude.exe", "runs whatever" }) Same(true, text.Contains(part), part); Same(false, text.Contains("\\u000aIn")); Same("powershell.exe -c \"a\\u000ab\\u202ec\"", w.Command.Text);
                w.Once.PerformClick(); Same(true, w.Word.Text.StartsWith("Type the")); w.Pass.Text = "wrong wrong"; w.Once.PerformClick(); Picture.Wait(5000, () => w.Once.Enabled); Same((true, "", false), (w.Word.Text.Contains("not the passphrase"), w.Pass.Text, w.Said.IsCompleted));
                w.Pass.Text = Pass; w.Hour.PerformClick(); Picture.Wait(5000, () => w.Said.IsCompleted); Same((true, true), (w.Said.Now().Key is not null, w.Said.Now().IsForAnHour));
            }
            // All the credentials' names, the reason and the program's path can be read whole.
            foreach (var names in new string[][] { ["github-token", "production-database-password"], ["github-token", "production-database-password", "payment-provider-key", new string('k', 90)] })
                using (var w = new AskWindow(wish with { Why = new string('y', 390), Program = @"C:\" + new string('p', 200) + ".exe", Input = Input.Some, With = [.. names.Select(n => Item() with { Name = n })] }, v)) { w.Show(); Same("", Picture.CutOff(w)); Same(true, names.All(n => Picture.All(Picture.All(w).Single(c => c.Name == "Banner")).Any(c => c.Text.Contains(n)))); w.No.PerformClick(); }
            using (var w = new AskWindow(wish with { Program = "gh.exe", Why = "", Above = [] }, v)) { w.Show(); Same(false, Picture.All(w).Any(c => c.Text.Contains("runs whatever"))); w.No.PerformClick(); Same((null, false), (w.Said.Now().Key, w.Said.Now().IsLate)); }
            using (var w = new AskWindow(wish with { Input = Input.Some, Why = new string('y', 9000) }, v)) { w.Show(); Same((false, true, true), (w.Hour.Visible, Picture.All(w).Any(c => c.Text.Contains("something to read, which is not shown")), Picture.All(w).Any(c => c.AccessibleName == "Its reason"))); Same(true, w.Height < 900 * w.DeviceDpi / 96, $"{w.Height}"); Same((true, false), (Layer.IsAbove(w.Handle), w.TopMost)); }
            using (var w = new AskWindow(wish with { Input = Input.Open }, v)) { w.Show(); Same((true, true), (w.Hour.Visible, Picture.All(w).Any(c => c.Text.Contains("while it runs")))); }
            var before = AskWindow.Patience; AskWindow.Patience = TimeSpan.FromMilliseconds(100); using (var w = new AskWindow(wish, v)) { w.Show(); Picture.Wait(4000, () => w.Said.IsCompleted); Same(true, w.Said.Now().IsLate); } AskWindow.Patience = before;
            using var ui = new Form(); _ = ui.Handle; using var stop = new CancellationTokenSource(); var asked = AskWindow.Ask(ui, wish, v, stop.Token); Picture.Wait(300); Same(false, asked.IsCompleted); stop.Cancel(); Picture.Wait(4000, () => asked.IsCompleted); Same(null, asked.Now().Key);
        }));

        test("emberjar: the program is put on the PATH once, and taken out again", () =>
        {
            var (folder, path) = (Path.Combine(temp, "own", "bin"), new FakePath { Value = @"%USERPROFILE%\tools;C:\x;" }); Cli.Install(folder, path); Same($@"%USERPROFILE%\tools;C:\x;{folder}", path.Value); Cli.Install(folder, path); Same(2, path.Sets); Same(true, new FileInfo(Path.Combine(folder, "emberjar.exe")).Length > 4000);
            path.Value += "\\"; Cli.Remove(folder, path); Same(@"%USERPROFILE%\tools;C:\x", path.Value); Same(false, Directory.Exists(folder)); Cli.Remove(folder, path); path.Value = null; Cli.Remove(folder, path); Cli.Install(folder, path); Same(folder, path.Value); Same(true, Cli.Folder().EndsWith(@"own\bin"));
        });
    }
}

sealed class FakePath : Cli.IPath { string? _value; public int Sets { get; private set; } public string? Value { get => _value; set { _value = value; Sets++; } } }
