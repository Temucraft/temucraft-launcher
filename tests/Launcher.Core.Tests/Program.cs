using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Launcher.Core;

// A small test runner (no test framework needed): each test throws on failure.
int failed = 0;
SelfCheck.RetryWait = TimeSpan.Zero;   // the automatic second try after a checksum mismatch waits 5 s in the launcher
List<(string Name, Func<Task> Body)> tests =
[
    ("Manifest round-trips and lists locales", ManifestRoundTrip),
    ("Manifest refuses paths outside the folder", ManifestRejectsUnsafePaths),
    ("Manifest refuses absolute urls and bad hashes", ManifestRejectsBadUrlsAndHashes),
    ("launcher.env needs SERVER_URL and https", EnvParsing),
    ("Planner picks patches, chosen locales, addons and client", PlannerChoices),
    ("Outdated finds missing, wrong-size and changed files", OutdatedFiles),
    ("Hash cache reuses and refreshes hashes", HashCacheReuse),
    ("Download installs a file only when its checksum matches", DownloadVerifies),
    ("Download resumes a partial file with a range request", DownloadResumes),
    ("Download never resumes a part of another version of the file", DownloadSkipsStalePart),
    ("A wrong password and a blocked address give the same message", LoginErrors),
    ("Realmlist goes to every locale; obsolete files are removed", GameFolderChanges),
    ("File names with spaces and # download from the right address", DownloadEscapesNames),
    ("Parses make-manifest.py's output (LAUNCHER_SAMPLE_MANIFEST)", SampleManifest),
    ("Option groups install the picked option and remove the others", OptionGroups),
    ("Config.wtf values are read, changed and removed", ConfigWtfEdits),
    ("Debug mode turns the game's debug settings on and only undoes its own", DebugModeSettings),
    ("Large Address Aware flips one header bit and keeps a backup", LargeAddressAwareBit),
    ("addons.json refuses bad repositories and paths", CatalogRules),
    ("Untracked patches skip stock and server files", UntrackedPatches),
    ("Backups restore WTF; macros export and import", BackupsAndMacros),
    ("Settings save and load with no window position (NaN crash)", SettingsSaveDefaults),
    ("Config.wtf keeps accented names (UTF-8, no BOM)", ConfigWtfKeepsUtf8),
    ("An empty file downloads", DownloadEmptyFile),
    ("Manifest refuses urls that leave the files folder", ManifestRejectsRootUrls),
    ("An addon in a sub folder downloads only its own files", AddonFromSubFolder),
    ("An addon falls back to the zip when GitHub's API fails", AddonZipFallback),
    ("README Markdown becomes plain text", MarkdownPlainText),
    ("The log writes details, rotates and tells the window", LoggerWritesAndRotates),
    ("CERT_SHA256 is read and checked", CertPinParsing),
    ("A pinned self-signed certificate is trusted, others are refused", CertPinOverTls),
    ("The same file twice in an update is downloaded once and copied", SameFileDownloadedOnce),
    ("A locale file another installed locale already has is copied, not downloaded", LocaleFileCopiedFromOtherLocale),
    ("A copy source that changed is not used", ChangedSourceIsDownloaded),
    ("The server's policy enforces settings and option groups", PolicyEnforces),
    ("The policy reads every kind of setting and tweak", PolicyReadsEverything),
    ("Only what the server lists is read and sent, one header each", ClientInfoSent),
    ("Remember me works through the Linux keyring (secret-tool)", LinuxKeyring),
    ("Only real MACs and useful local addresses are reported", ClientInfoFilters),
    ("News dates read as 18th of November 2026 (18/11/2026), numbered per day", NewsDates),
    ("Website links and the header switches are read from launcher.env", NavAndHeader),
    ("Realm status: address from NAV or the policy, counts read, player map link", RealmStatusBlock),
    ("DXVK settings go to dxvk.conf, the rest to Config.wtf", DxvkTweaks),
    ("Text files are read and the launcher's words translated", Translating),
    ("Themes mix a mode and a theme; the server can enforce them", ThemeMixing),
    ("Settings copy to text and import back", SettingsCopy),
    ("Speeds, sizes, counts, update hours and the download cap", SpeedsAndSizes),
    ("Settings, key bindings and macros are shared between accounts", SharingSettings),
    ("Shared settings write the game's cache.md5, so the game keeps them", SharingKeepsCacheMd5),
    ("Changelog tags are found and coloured", NewsTags),
    ("The server sets how News and Changelog show; the last ones are kept", FeedRules),
    ("Needed addons are turned back on in every AddOns.txt", RequiredAddonsEnabled),
    ("Diagnostics mark files against the server's copy", DiagnosticsMarks),
    ("Diagnostics read the crash helper's report", DiagnosticsCrashHelper),
    ("A new launcher is required unless the server says recommended", LauncherUpdateRule),
    ("Login screen scenes are read and turned on or off", LoginScenes),
    ("Self cast, focus cast and auto loot keys go to bindings-cache.wtf", ModifiedClicks),
    ("Key bindings are the game's defaults with the file's changes over them", DefaultKeyBindings),
    ("Macro files read and write back the same; new ids and limits", MacroFileRoundTrip),
    ("Per character settings go to the character's config-cache.wtf", PerCharacterOptions),
    ("The old launcher a self update leaves behind is removed at the next start", SelfUpdateLeftovers),
    ("A new launcher asks Update now / Later, required or optional; Later lasts until the next start or a newer one", LauncherUpdateAsks),
    ("The launcher self update reports its progress, stops cleanly on Cancel and carries on from there", SelfUpdateProgressAndCancel),
    ("testing.env copies test files in and takes them out again", TestingFilesInAndOut),
    ("Character screen scenes: Classic / HD defaults and the player's picks in TemucraftScenes.lua", CharacterScenesFile),
    ("HD character models: patch-K and patch-_ built per race from the pieces", HdModelsBuild),
    ("PTR: its manifest goes over Live's, from ptr/, and its addons are told apart", PtrManifestMerge),
    ("PTR: each version's realm goes into its own Config.wtf", PtrRealms),
    ("PTR: made from Live with linked MPQs and copies, never writing into Live", PtrInstallFromLive),
    ("PTR: account data, key bindings and addons copied from Live, with backups", PtrCopyFromLive),
    ("Server settings skipGameAgreements and ptrCopyLiveSettings: read, enforced, and what they do", AgreementsAndPtrSettings),
    ("PTR: a cancelled install from Live isn't taken for a game", PtrInstallCancelled),
    ("Character summary: Lua escaping, the file format, and a failure keeps the old file", CharacterSummaryFile),
    ("Launcher self update reads manifest.json again before downloading, and retries a checksum mismatch once from zero", SelfUpdateFreshManifest),
    ("Character ticket: saved encrypted for one server, never in plain text, cleared", CharacterTicketSaved),
    ("Character login: asks once, Not now until restart, a dropped ticket asks again once", CharacterLoginFlow),
    ("Character login: the server's answers, and the request the launcher sends", CharacterLoginAnswers),
    ("Launcher versions: only a higher version is offered or downloaded; the progress words change 4 times a second", LauncherVersionRules),
    ("A file the other install (Live / PTR) already has is linked or copied, not downloaded", OtherInstallReused),
    ("Web login: the one-time address only for the same site, the plain address otherwise", WebLoginLinks),
];

static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }

static async Task WebLoginLinks()
{
    Uri page = new("https://db.example.com:4002/?item=19019");
    string one = "https://db.example.com:4002/temucraft-login#t=" + new string('a', 43);
    Check(WebLogin.ReadLinkAnswer(page, new(200, $$"""{"url": "{{one}}", "expires": 60}""")) == one, "same site");
    Check(WebLogin.ReadLinkAnswer(page, new(200, """{"url": "https://evil.example.com:4002/temucraft-login#t=x"}""")) is null, "other host");
    Check(WebLogin.ReadLinkAnswer(page, new(200, """{"url": "https://db.example.com:4003/temucraft-login#t=x"}""")) is null, "other port");
    Check(WebLogin.ReadLinkAnswer(page, new(200, """{"url": "http://db.example.com:4002/temucraft-login#t=x"}""")) is null, "other scheme");
    Check(WebLogin.ReadLinkAnswer(page, new(200, """{"url": "https://me:pw@db.example.com:4002/"}""")) is null, "no user info");
    Check(WebLogin.ReadLinkAnswer(page, new(404, """{"error": "site"}""")) is null && WebLogin.ReadLinkAnswer(page, new(200, "<html>")) is null, "no link");

    Dictionary<string, string>? sent = null;
    string got = await WebLogin.LinkAsync((form, _) => { sent = new(form); return Task.FromResult(new ServerAnswer(200, $$"""{"url": "{{one}}"}""")); }, page.ToString());
    Check(got == one && sent is { } f && f["action"] == "link" && f["url"] == page.ToString(), "asks with action=link and the page");
    Check(await WebLogin.LinkAsync((_, _) => Task.FromResult(new ServerAnswer(404, """{"error": "site"}""")), page.ToString()) == page.ToString(), "unknown site: plain address");
    Check(await WebLogin.LinkAsync((_, _) => throw new HttpRequestException("down"), page.ToString()) == page.ToString(), "no answer: plain address");
    bool asked = false;
    Check(await WebLogin.LinkAsync((_, _) => { asked = true; return Task.FromResult(new ServerAnswer(200, "{}")); }, "mailto:x@example.com") == "mailto:x@example.com" && !asked, "not http: never asks");
}

static Task PtrManifestMerge()
{
    byte[] exe = "live exe"u8.ToArray(), ptrExe = "ptr exe"u8.ToArray(), patch = "patch"u8.ToArray(), tilde = "races 30"u8.ToArray();
    Manifest live = new()
    {
        Realmlist = "logon.example.com", RealmName = "Temucraft", ClientVersion = "Temucraft 1.5.0",
        Files = [File1("Wow.exe", exe), File1("Data/patch-A.MPQ", patch), File1("Data/patch-~.MPQ", patch)],
        Obsolete = ["Data/patch-D.MPQ"],
        OptionGroups = [new OptionGroup { Name = "Night sky", Options = ["On", "Off"] }],
    };
    Manifest ptr = new()
    {
        Realmlist = "", RealmName = "[PTR] Falric", ClientVersion = "Temucraft 1.6.0 PTR",
        Files = [new ManifestFile { Path = "wow.exe", Url = "client/Wow.exe", Size = ptrExe.Length, Sha256 = Sha(ptrExe), Category = FileCategory.Patch },
                 new ManifestFile { Path = "Data/patch-~.MPQ", Url = "patches/patch-~.MPQ", Size = tilde.Length, Sha256 = Sha(tilde), Category = FileCategory.Patch }],
        // a PTR file that is gone from the PTR but Live still has is not deleted
        Obsolete = ["Data/patch-A.MPQ", "Data/patch-^.MPQ"],
    };
    Manifest merged = Manifest.Parse(GameVersions.MergePtr(live, ptr).ToJson());
    Check(merged.Files.Count == 3, "three files: " + string.Join(", ", merged.Files.Select(f => f.Path)));
    Check(merged.Files.Single(f => f.Path.Equals("Wow.exe", StringComparison.OrdinalIgnoreCase)) is { Url: "ptr/client/Wow.exe" } w && w.Sha256 == Sha(ptrExe), "the PTR's Wow.exe from ptr/");
    Check(merged.Files.Single(f => f.Path == "Data/patch-~.MPQ").Url == "ptr/patches/patch-~.MPQ", "the PTR's patch-~");
    Check(merged.Files.Single(f => f.Path == "Data/patch-A.MPQ").Url == "files/Data/patch-A.MPQ", "Live's other files as they are");
    Check(merged.Obsolete.SequenceEqual(["Data/patch-D.MPQ", "Data/patch-^.MPQ"]), "obsolete: " + string.Join(", ", merged.Obsolete));
    Check(merged is { Realmlist: "logon.example.com", RealmName: "[PTR] Falric", ClientVersion: "Temucraft 1.6.0 PTR" } && merged.OptionGroups.Count == 1, "realm and version");
    Check(live.Files[0].Url == "files/Wow.exe" && ptr.Files[0].Url == "client/Wow.exe", "the two manifests are left as they were");

    IReadOnlyList<CatalogAddon> catalog = GameVersions.MergeCatalog(
        [new CatalogAddon { Name = "Leatrix", Repo = "a/leatrix" }, new CatalogAddon { Name = "Plater", Repo = "a/plater" }],
        [new CatalogAddon { Name = "Plater", Repo = "a/plater-ptr" }, new CatalogAddon { Name = "NewThing", Repo = "a/new" }], out HashSet<string> ptrOnly);
    Check(catalog.Count == 3 && catalog.Single(a => a.Name == "Plater").Repo == "a/plater-ptr", "the PTR's entry wins");
    Check(ptrOnly.SetEquals(["NewThing"]), "PTR-only addons: " + string.Join(", ", ptrOnly));

    Check(GameVersions.DefaultPtrFolder(Path.Combine("games", "Temucraft") + Path.DirectorySeparatorChar) == Path.Combine("games", "Temucraft PTR"), "default PTR folder: " + GameVersions.DefaultPtrFolder(Path.Combine("games", "Temucraft")));
    Check(GameVersions.DefaultPtrFolder("") == "", "no Live folder, no PTR folder");
    Check(GameVersions.Overlap("/a/b", "/a/b/c") && GameVersions.Overlap("/a/b", "/a/b") && !GameVersions.Overlap("/a/b", "/a/b PTR"), "folders apart");
    return Task.CompletedTask;
}

static Task PtrRealms()
{
    LauncherPolicy none = LauncherPolicy.From(null);
    RealmStatus realms = RealmStatus.Parse("""{"realms":[{"id":1,"name":"Temucraft","online":true},{"id":3,"name":"[PTR] Falric Test","online":true}]}""");
    Check(realms.Realms[1].Id == 3, "realm ids are read");
    Check(GameVersions.LiveRealmName(null, none, realms) == "Temucraft", "Live from the realm list");
    Check(GameVersions.PtrRealmName(null, none, realms) == "[PTR] Falric Test", "PTR is realm 3 of the realm list");
    Check(GameVersions.PtrRealmName(null, none, null) == "[PTR] Falric", "PTR default");
    Check(GameVersions.PtrRealmDown(null, none, realms) is null, "PTR up: PLAY goes ahead");
    Check(GameVersions.PtrRealmDown(null, none, RealmStatus.Parse("""{"realms":[{"id":1,"name":"Temucraft","online":true},{"id":3,"name":"[PTR] Falric","online":false}]}""")) == "[PTR] Falric", "PTR offline: PLAY stops");
    Check(GameVersions.PtrRealmDown(new Manifest { RealmName = "[PTR] Falric" }, none, RealmStatus.Parse("""{"realms":[{"id":1,"name":"Temucraft","online":true}]}""")) == "[PTR] Falric", "PTR not listed: PLAY stops");
    Check(GameVersions.PtrRealmDown(null, none, null) is null, "no realm list: can't tell, PLAY goes ahead");
    Check(GameVersions.LiveRealmName(null, none, null) is null, "Live unknown without a list");
    Check(GameVersions.LiveRealmName(null, none, RealmStatus.Parse("""{"realms":[{"id":2,"name":"A"},{"id":4,"name":"B"}]}""")) is null, "two realms, no id 1: not guessed");
    LauncherPolicy set = LauncherPolicy.From(System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, System.Text.Json.JsonElement>>(
        """{"liveRealmName":{"value":"Live Realm"},"ptrRealmName":"Test Realm"}"""));
    Check(set.Unknown.Count == 0, "realm names are known policy settings");
    Check(GameVersions.LiveRealmName(null, set, realms) == "Live Realm" && GameVersions.PtrRealmName(null, set, realms) == "Test Realm", "the policy's names");
    Check(GameVersions.LiveRealmName(new Manifest { RealmName = "From file" }, set, realms) == "From file", "realm-name.txt first");

    string wow = TempDir();
    Directory.CreateDirectory(Path.Combine(wow, "WTF"));
    File.WriteAllLines(Path.Combine(wow, "WTF", "Config.wtf"), ["SET realmName \"Old\"", "SET gxWindow \"1\""]);
    Check(GameVersions.WriteRealm(wow, "[PTR] Falric", "logon.example.com"), "written");
    ConfigWtf config = ConfigWtf.Load(wow);
    Check(config.Get("realmName") == "[PTR] Falric" && config.Get("realmList") == "logon.example.com" && config.Get("gxWindow") == "1", "Config.wtf has the realm");
    Check(!GameVersions.WriteRealm(wow, "[PTR] Falric", "logon.example.com"), "nothing to change the second time");
    Check(!GameVersions.WriteRealm(wow, null, "") && ConfigWtf.Load(wow).Get("realmName") == "[PTR] Falric", "unknown values leave it alone");
    Check(GameVersions.AgreementCVars.All(c => config.Get(c) is null), "the realm alone doesn't touch the agreement screens");
    string fresh = TempDir();
    GameVersions.WriteRealm(fresh, "Temucraft", "logon.example.com");
    Check(ConfigWtf.Load(fresh).Get("realmName") == "Temucraft", "a fresh install gets a Config.wtf");
    return Task.CompletedTask;
}

/// <summary>Every file under a folder with its content, to show a folder was left alone.</summary>
static Dictionary<string, string> Snapshot(string folder) =>
    Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
        .ToDictionary(f => Path.GetRelativePath(folder, f), f => Sha(File.ReadAllBytes(f)) + File.GetLastWriteTimeUtc(f).Ticks);

static bool SameSnapshot(Dictionary<string, string> a, Dictionary<string, string> b) =>
    a.Count == b.Count && a.All(p => b.TryGetValue(p.Key, out string? v) && v == p.Value);

static async Task PtrInstallFromLive()
{
    string root = TempDir(), live = Path.Combine(root, "Temucraft"), ptr = GameVersions.DefaultPtrFolder(live);
    void Put(string relative, string text) { string f = Path.Combine(live, relative); Directory.CreateDirectory(Path.GetDirectoryName(f)!); File.WriteAllText(f, text); }
    Put("Wow.exe", "exe");
    Put(Path.Combine("Data", "common.MPQ"), "common");
    Put(Path.Combine("Data", "patch-A.MPQ"), "patch A");
    Put(Path.Combine("Data", "enUS", "realmlist.wtf"), "set realmlist live");
    Put(Path.Combine("Data", "enUS", "patch-enUS-T.MPQ"), "locale T");
    Put(Path.Combine("Interface", "loginui.lua"), "login");
    Put(Path.Combine("Interface", "AddOns", "Leatrix", "Leatrix.toc"), "## Title: Leatrix");
    Put(Path.Combine("WTF", "Config.wtf"), "SET realmName \"Temucraft\"");
    Put(Path.Combine("Cache", "WDB", "item.wdb"), "cache");
    Put(Path.Combine("Data", "patch-B.MPQ.part"), "half");
    Put(Path.Combine("_Temucraft", "Kept", HexOf('a')), "kept option");

    HashCache cache = HashCache.Load(Path.Combine(root, "hash-cache.json"));
    string patchA = Path.Combine(live, "Data", "patch-A.MPQ");
    await cache.GetAsync(patchA);
    Dictionary<string, string> before = Snapshot(live);
    PtrInstall.Result result = PtrInstall.Prepare(live, ptr, cache);
    Check(GameFolder.LooksLikeClient(ptr), "the PTR is a game folder");
    Check(result is { Linked: 4, Copied: 3 }, $"linked {result.Linked} (the MPQs and the kept file), copied {result.Copied}");
    foreach (string gone in new[] { "WTF", "Cache", Path.Combine("Interface", "AddOns"), Path.Combine("Data", "patch-B.MPQ.part") })
        Check(!Path.Exists(Path.Combine(ptr, gone)), gone + " is not made");
    Check(File.ReadAllText(Path.Combine(ptr, "Data", "patch-A.MPQ")) == "patch A" && File.ReadAllText(Path.Combine(ptr, "Interface", "loginui.lua")) == "login", "content");
    Check(cache.Known(Path.Combine(ptr, "Data", "patch-A.MPQ")) == cache.Known(patchA) && cache.Known(patchA) is not null, "the known hash is carried over");

    // the PTR's own changes never reach Live: realmlist.wtf is a copy, an update moves a new file over a linked MPQ
    GameFolder.WriteRealmlist(ptr, "ptr.example.com");
    GameVersions.WriteRealm(ptr, "[PTR] Falric", "ptr.example.com");
    string fresh = Path.Combine(ptr, "Data", "patch-A.MPQ.part");
    File.WriteAllText(fresh, "patch A for the PTR");
    File.Move(fresh, Path.Combine(ptr, "Data", "patch-A.MPQ"), overwrite: true);
    File.Delete(Path.Combine(ptr, "Data", "common.MPQ"));
    Check(SameSnapshot(before, Snapshot(live)), "Live is left exactly as it was");

    // a linked file really is the same file (on Linux and Windows test machines on one drive)
    if (result.Linked > 0)
    {
        using (FileStream s = new(Path.Combine(live, "Data", "enUS", "patch-enUS-T.MPQ"), FileMode.Append)) s.WriteByte((byte)'!');
        Check(File.ReadAllText(Path.Combine(ptr, "Data", "enUS", "patch-enUS-T.MPQ")) == "locale T!", "linked, not copied");
    }
    // again: only what's missing
    PtrInstall.Result again = PtrInstall.Prepare(live, ptr, cache);
    Check(again.Linked == 1 && again.Copied == 0, $"only the deleted file again: {again.Linked} + {again.Copied}");
    Throws<InvalidOperationException>(() => PtrInstall.Prepare(live, Path.Combine(live, "PTR")), "a PTR inside Live is refused");
    Check(PtrInstall.Linkable("Data/deDE/patch-deDE-2.MPQ") && !PtrInstall.Linkable("Wow.exe") && !PtrInstall.Linkable("Data/enUS/realmlist.wtf"), "what is linked");
}

static Task PtrCopyFromLive()
{
    string root = TempDir(), live = Path.Combine(root, "Live"), ptr = Path.Combine(root, "Live PTR");
    foreach (string f in new[] { live, ptr }) { Directory.CreateDirectory(Path.Combine(f, "Data")); File.WriteAllText(Path.Combine(f, "Wow.exe"), "exe"); }
    void Put(string folder, string relative, string text) { string f = Path.Combine(folder, relative); Directory.CreateDirectory(Path.GetDirectoryName(f)!); File.WriteAllText(f, text); }
    string acc = Path.Combine("WTF", "Account", "PLAYER"), hero = Path.Combine(acc, "Temucraft", "Hero");
    Put(live, Path.Combine(acc, "config-cache.wtf"), "SET autoLootDefault \"1\"");
    Put(live, Path.Combine(acc, "bindings-cache.wtf"), "bind A STRAFELEFT");
    Put(live, Path.Combine(acc, "macros-cache.txt"), "MACRO 1 \"Hi\"");
    Put(live, Path.Combine(acc, "SavedVariables", "Leatrix.lua"), "LeatrixDB = {}");
    Put(live, Path.Combine(acc, "SavedVariables", "Blizzard_Other.lua"), "x = 1");
    Put(live, Path.Combine(hero, "bindings-cache.wtf"), "bind B hero");
    Put(live, Path.Combine(hero, "macros-cache.txt"), "hero macros");
    Put(live, Path.Combine(hero, "layout-local.txt"), "layout");
    Put(live, Path.Combine(hero, "AddOns.txt"), "Leatrix: enabled");
    Put(live, Path.Combine(hero, "SavedVariables", "Leatrix.lua"), "LeatrixCharDB = {}");
    Put(live, Path.Combine("Interface", "AddOns", "Leatrix", "Leatrix.toc"), "## Title: Leatrix");
    Put(live, Path.Combine("Interface", "AddOns", "Leatrix", "Core.lua"), "-- live");
    // the PTR already has its own (older) settings and an older Leatrix
    Put(ptr, Path.Combine(acc, "config-cache.wtf"), "SET autoLootDefault \"0\"");
    Put(ptr, Path.Combine("Interface", "AddOns", "Leatrix", "Old.lua"), "-- old");
    Dictionary<string, string> before = Snapshot(live);

    PtrCopy.Result data = PtrCopy.CopyAccountData(live, ptr, "Temucraft", "[PTR] Falric");
    string ptrAcc = Path.Combine(ptr, acc), ptrHero = Path.Combine(ptrAcc, "[PTR] Falric", "Hero");
    Check(File.ReadAllText(Path.Combine(ptrAcc, "config-cache.wtf")).Contains("\"1\""), "account settings copied");
    Check(File.Exists(Path.Combine(ptrAcc, "macros-cache.txt")) && !File.Exists(Path.Combine(ptrAcc, "bindings-cache.wtf")), "account data, not key bindings");
    Check(File.ReadAllText(Path.Combine(ptrAcc, "SavedVariables", "Blizzard_Other.lua")) == "x = 1", "every SavedVariables file");
    Check(File.Exists(Path.Combine(ptrHero, "layout-local.txt")) && File.Exists(Path.Combine(ptrHero, "AddOns.txt")) && File.Exists(Path.Combine(ptrHero, "SavedVariables", "Leatrix.lua"))
          && !File.Exists(Path.Combine(ptrHero, "bindings-cache.wtf")), "the character goes to the PTR realm's folder, without its key bindings");
    byte[] md5 = File.ReadAllBytes(Path.Combine(ptrAcc, "cache.md5"));
    Check(md5.Length == 60 && md5.AsSpan(0, 16).SequenceEqual(MD5.HashData(File.ReadAllBytes(Path.Combine(ptrAcc, "config-cache.wtf")))), "the account's cache.md5 knows the copied file");
    Check(File.Exists(Path.Combine(ptrHero, "cache.md5")), "the character's cache.md5 is made");
    Check(data.BackupFolder is { } backup && File.ReadAllText(Path.Combine(backup, acc, "config-cache.wtf")).Contains("\"0\""), "the PTR's old account settings are kept");

    PtrCopy.Result keys = PtrCopy.CopyKeyBindings(live, ptr, "Temucraft", "[PTR] Falric");
    Check(keys.Files == 2 && File.ReadAllText(Path.Combine(ptrAcc, "bindings-cache.wtf")) == "bind A STRAFELEFT"
          && File.ReadAllText(Path.Combine(ptrHero, "bindings-cache.wtf")) == "bind B hero", "account and character key bindings: " + keys.Files);
    Check(File.ReadAllBytes(Path.Combine(ptrAcc, "cache.md5")).AsSpan(20, 16).SequenceEqual(MD5.HashData("bind A STRAFELEFT"u8.ToArray())), "bindings entry in cache.md5");

    // without the realm's name: the account's only realm folder is used
    string ptr2 = Path.Combine(root, "Other PTR");
    Directory.CreateDirectory(Path.Combine(ptr2, "Data")); File.WriteAllText(Path.Combine(ptr2, "Wow.exe"), "exe");
    PtrCopy.CopyKeyBindings(live, ptr2, null, "[PTR] Falric");
    Check(File.Exists(Path.Combine(ptr2, acc, "[PTR] Falric", "Hero", "bindings-cache.wtf")), "the only Live realm is used");

    PtrCopy.Result addons = PtrCopy.CopyAddons(live, ptr, "Temucraft", "[PTR] Falric");
    string leatrix = Path.Combine(ptr, "Interface", "AddOns", "Leatrix");
    Check(addons.Addons == 1 && File.ReadAllText(Path.Combine(leatrix, "Core.lua")) == "-- live" && !File.Exists(Path.Combine(leatrix, "Old.lua")), "Live's addon replaces the PTR's");
    Check(addons.BackupFolder is { } b2 && File.Exists(Path.Combine(b2, "Interface", "AddOns", "Leatrix", "Old.lua")), "the PTR's old addon is kept in the backup");
    Check(File.Exists(Path.Combine(ptrAcc, "SavedVariables", "Leatrix.lua")), "with its settings");

    Check(SameSnapshot(before, Snapshot(live)), "Live is left exactly as it was");
    Throws<InvalidOperationException>(() => PtrCopy.CopyKeyBindings(live, Path.Combine(root, "missing"), null, "x"), "no PTR installed: refused");
    Throws<InvalidOperationException>(() => PtrCopy.CopyKeyBindings(live, live, null, "x"), "Live as the PTR: refused");
    return Task.CompletedTask;
}

static Task AgreementsAndPtrSettings()
{
    // the policy: both are on/off settings the launcher knows; enforced = the server's value, else the player's choice
    LauncherPolicy none = LauncherPolicy.From(null);
    Check(none.Effective("skipGameAgreements", true) && !none.Effective("ptrCopyLiveSettings", false), "no policy: the player's choice");
    LauncherPolicy p = Manifest.Parse("""
        {"files": [], "policy": {"skipGameAgreements": {"value": false, "enforce": true}, "ptrCopyLiveSettings": {"value": true, "enforce": false},
                                 "_comment": "a note"}}
        """).Rules;
    Check(p.Unknown.Count == 0, "known settings: " + string.Join(", ", p.Unknown));
    Check(LauncherPolicy.OnOff.Contains("skipGameAgreements") && LauncherPolicy.OnOff.Contains("ptrCopyLiveSettings"), "on/off switches");
    Check(p.EnforcedBool("skipGameAgreements") == false && !p.Effective("skipGameAgreements", true), "enforced off wins over the player's on");
    Check(p.EnforcedBool("ptrCopyLiveSettings") is null && !p.Effective("ptrCopyLiveSettings", false) && p.Effective("ptrCopyLiveSettings", true),
          "a recommendation leaves the player's choice");
    Check(LauncherPolicy.From(System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, System.Text.Json.JsonElement>>(
        """{"ptrCopyLiveSettings": {"value": "on", "enforce": true}}""")).Effective("ptrCopyLiveSettings", false), "\"on\" enforced");

    // skipGameAgreements: the four first-start screens marked as seen, the rest of Config.wtf kept
    string wow = TempDir();
    Directory.CreateDirectory(Path.Combine(wow, "WTF"));
    File.WriteAllLines(Path.Combine(wow, "WTF", "Config.wtf"), ["SET readEULA \"0\"", "SET gxWindow \"1\""]);
    Check(GameVersions.SkipAgreements(wow), "written");
    ConfigWtf config = ConfigWtf.Load(wow);
    Check(GameVersions.AgreementCVars.All(c => config.Get(c) == "1") && config.Get("gxWindow") == "1", "all four seen, the rest kept");
    Check(!GameVersions.SkipAgreements(wow), "nothing to change the second time");
    string fresh = TempDir();
    Check(GameVersions.SkipAgreements(fresh) && ConfigWtf.Load(fresh).Get("readTOS") == "1", "a fresh install gets a Config.wtf");

    // ptrCopyLiveSettings: a new PTR gets Live's settings it doesn't have; its own realm, debug and launcher-written lines stay
    string root = TempDir(), live = Path.Combine(root, "Live"), ptr = Path.Combine(root, "Live PTR");
    Directory.CreateDirectory(Path.Combine(live, "WTF"));
    File.WriteAllLines(Path.Combine(live, "WTF", "Config.wtf"), ["SET realmName \"Temucraft\"", "SET realmList \"logon.example.com\"",
        "SET gxResolution \"1920x1080\"", "SET farclip \"777\"", "SET Sound_MasterVolume \"0.3\"", "SET scriptErrors \"1\"", "SET accountName \"PLAYER\""]);
    Dictionary<string, string> before = Snapshot(live);
    Check(!GameVersions.SeedConfigFromLive(Path.Combine(root, "none"), ptr), "no Live settings: nothing");
    Directory.CreateDirectory(Path.Combine(ptr, "WTF"));
    File.WriteAllLines(Path.Combine(ptr, "WTF", "Config.wtf"), ["SET realmName \"[PTR] Falric\"", "SET farclip \"1277\""]);   // written by the launcher before the first PLAY
    Check(GameVersions.SeedConfigFromLive(live, ptr), "seeded");
    ConfigWtf seeded = ConfigWtf.Load(ptr);
    Check(seeded.Get("gxResolution") == "1920x1080" && seeded.Get("Sound_MasterVolume") == "0.3" && seeded.Get("accountName") == "PLAYER", "Live's settings");
    Check(seeded.Get("realmName") == "[PTR] Falric" && seeded.Get("realmList") is null && seeded.Get("scriptErrors") is null, "realm and debug lines are the PTR's own");
    Check(seeded.Get("farclip") == "1277", "what the PTR already had stays");
    Check(!GameVersions.SeedConfigFromLive(live, ptr), "once only: the PTR is set up now");
    // Copy Account Data: every Live setting (but the realm and debug lines), the PTR's old file backed up first
    void SetPtr(string name, string value) { ConfigWtf c = ConfigWtf.Load(ptr); c.Set(name, value); c.Save(); }
    SetPtr("Sound_MasterVolume", "1.0");
    List<string> kept = [];
    Check(GameVersions.SeedConfigFromLive(live, ptr, force: true, keep: kept.Add), "copied on request");
    seeded = ConfigWtf.Load(ptr);
    Check(seeded.Get("farclip") == "777" && seeded.Get("Sound_MasterVolume") == "0.3" && seeded.Get("realmName") == "[PTR] Falric", "Live's values replace the PTR's");
    Check(kept.SequenceEqual([Path.Combine(ptr, "WTF", "Config.wtf")]), "the PTR's file is backed up first");
    Check(!GameVersions.SeedConfigFromLive(live, ptr, force: true), "the same values: nothing to copy");
    Check(SameSnapshot(before, Snapshot(live)), "Live is left exactly as it was");

    // Copy Account Data keeps copying the game settings (an explicit button), with the old Config.wtf in its backup
    foreach (string f in new[] { live, ptr }) { Directory.CreateDirectory(Path.Combine(f, "Data")); File.WriteAllText(Path.Combine(f, "Wow.exe"), "exe"); }
    SetPtr("farclip", "300");
    PtrCopy.Result data = PtrCopy.CopyAccountData(live, ptr, "Temucraft", "[PTR] Falric");
    Check(ConfigWtf.Load(ptr).Get("farclip") == "777" && data.Files >= 1, "Copy Account Data copies the game settings");
    Check(data.BackupFolder is { } backup && ConfigWtf.LoadFile(Path.Combine(backup, "WTF", "Config.wtf")).Get("farclip") == "300", "and keeps the PTR's old ones in its backup");
    return Task.CompletedTask;
}

static Task PtrInstallCancelled()
{
    string root = TempDir(), live = Path.Combine(root, "Temucraft"), ptr = GameVersions.DefaultPtrFolder(live);
    foreach (string f in new[] { "Wow.exe", Path.Combine("Data", "common.MPQ"), Path.Combine("Data", "patch-A.MPQ"), "Battle.net.dll" })
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(live, f))!);
        File.WriteAllText(Path.Combine(live, f), f);
    }
    using CancellationTokenSource cts = new();
    // stopped after the first file: Wow.exe comes last, so the half-made PTR isn't a game yet
    Throws<OperationCanceledException>(() => PtrInstall.Prepare(live, ptr, status: new SyncProgress(_ => cts.Cancel()), token: cts.Token), "cancelled");
    Check(!GameFolder.LooksLikeClient(ptr), "a half-made PTR isn't taken for a game");
    PtrInstall.Result done = PtrInstall.Prepare(live, ptr);
    Check(GameFolder.LooksLikeClient(ptr) && done.Linked + done.Copied == 3, $"made from Live again: {done.Linked} + {done.Copied}");
    return Task.CompletedTask;
}

static Task HdModelsBuild()
{
    string wow = Path.Combine(Path.GetTempPath(), "tc-hd-" + Guid.NewGuid().ToString("N"));
    try
    {
        Directory.CreateDirectory(Path.Combine(wow, "Data", "TemucraftHD"));
        File.WriteAllText(Path.Combine(wow, "Wow.exe"), "x");
        // a 21-column table: the race in columns 0..2 (every table's race column is one of those), a string in 4, 5, 6 and 20
        static byte[] Table(string text, params int[] races)
        {
            using MemoryStream m = new();
            byte[] strings = [0, .. System.Text.Encoding.ASCII.GetBytes(text), 0];
            m.Write("WDBC"u8); m.Write(BitConverter.GetBytes(races.Length)); m.Write(BitConverter.GetBytes(21)); m.Write(BitConverter.GetBytes(84));
            m.Write(BitConverter.GetBytes(strings.Length));
            foreach (int race in races)
                for (int c = 0; c < 21; c++) m.Write(BitConverter.GetBytes(c <= 2 ? race : c is 4 or 5 or 6 or 20 ? 1 : 0));
            m.Write(strings);
            return m.ToArray();
        }
        using (MpqWriter common = new(HdModels.PiecePath(wow, "common"), 3))
        {
            foreach (string name in new[] { "CharSections", "CharHairGeosets", "CharacterFacialHairStyles", "CreatureDisplayInfoExtra", "EmotesTextSound", "HelmetGeosetVisData" })
            {
                common.AddPlain($"Temucraft\\Classic\\{name}.dbc", Table("classic", 1, 2, 50));
                common.AddPlain($"Temucraft\\HD\\{name}.dbc", Table("hd", 1, 2, 50));
            }
            common.AddPlain("Textures\\GuildEmblems\\e.blp", [1, 2, 3]);
        }
        using (MpqWriter human = new(HdModels.PiecePath(wow, "human"), 3)) human.AddPlain("Character\\Human\\a.blp", [4, 5]);
        using (MpqWriter orc = new(HdModels.PiecePath(wow, "orc"), 3)) orc.AddPlain("Character\\Orc\\b.blp", [6]);

        Check(HdModels.Sync(wow, ["human"]) is not null, "built");
        using (MpqArchive k = MpqArchive.Open(Path.Combine(wow, "Data", "patch-K.MPQ")))
        {
            Check(k.Names.Contains("Character\\Human\\a.blp") && k.Names.Contains("Textures\\GuildEmblems\\e.blp"), "human and common in patch-K");
            Check(!k.Names.Contains("Character\\Orc\\b.blp") && !k.Names.Any(n => n.StartsWith("Temucraft")), "no Classic race, no source tables");
            Check(k.ReadPlain("Character\\Human\\a.blp").SequenceEqual(new byte[] { 4, 5 }), "file data copied unchanged");
        }
        using (MpqArchive data = MpqArchive.Open(Path.Combine(wow, "Data", "patch-_.MPQ")))
        {
            byte[] sections = data.ReadPlain("DBFilesClient\\CharSections.dbc");
            string text = System.Text.Encoding.ASCII.GetString(sections);
            Check(BitConverter.ToInt32(sections, 4) == 3, "one row per race");
            Check(text.Contains("hd") && text.Contains("classic"), "HD rows for the HD race, Classic for the rest: " + text);
            Check(data.ReadPlain("DBFilesClient\\HelmetGeosetVisData.dbc").Length > 20, "whole table taken");
        }
        // CharSections must come out in race, sex, section, variation, color order, not by id (the client sizes its
        // lists from runs of rows): the ids below are out of that order on purpose
        {
            static byte[] Sections(params (int Id, int Race, int Sex, int Section)[] rows)
            {
                using MemoryStream m = new();
                m.Write("WDBC"u8); m.Write(BitConverter.GetBytes(rows.Length)); m.Write(BitConverter.GetBytes(10)); m.Write(BitConverter.GetBytes(40));
                m.Write(BitConverter.GetBytes(1));
                foreach (var r in rows)
                    foreach (int v in new[] { r.Id, r.Race, r.Sex, r.Section, 0, 0, 0, 0, 0, 0 }) m.Write(BitConverter.GetBytes(v));
                m.WriteByte(0);
                return m.ToArray();
            }
            byte[] merged = Dbc.Merge(Sections((1, 2, 0, 0), (2, 1, 0, 0), (5, 1, 1, 0)), Sections((3, 1, 0, 0), (9, 1, 0, 1), (4, 1, 1, 0)), 1, [4, 5, 6],
                                      race => race == 1, [1, 2, 3, 8, 9]);
            int[] ids = [.. Enumerable.Range(0, BitConverter.ToInt32(merged, 4)).Select(i => BitConverter.ToInt32(merged, 20 + i * 40))];
            // race 1 from HD (Classic's race 1 row 5 is dropped), race 2 from Classic; by id it would be 1,3,4,9
            Check(ids.SequenceEqual(new[] { 3, 9, 4, 1 }), "CharSections sorted by race, sex, section: " + string.Join(",", ids));
        }
        Check(HdModels.Sync(wow, ["human"]) is null, "unchanged: not built again");
        Check(HdModels.Sync(wow, []) is not null && !File.Exists(Path.Combine(wow, "Data", "patch-K.MPQ"))
              && !File.Exists(Path.Combine(wow, "Data", "patch-_.MPQ")), "all Classic: both removed");
    }
    finally { try { Directory.Delete(wow, true); } catch (IOException) { } }
    return Task.CompletedTask;
}

static Task CharacterScenesFile()
{
    Check(CharacterScenes.DefaultScene("HUMAN", "old") == "Huma2" && CharacterScenes.DefaultScene("HUMAN", "new") == "KulTiran" && CharacterScenes.DefaultScene("KULTIRAN", "new") == "Human", "human defaults (swapped folders)");
    Check(CharacterScenes.DefaultScene("GNOME", "old") == "Dwar2" && CharacterScenes.DefaultScene("TROLL", "old") == "Or2", "shared originals");
    Check(CharacterScenes.DefaultScene("ORC", "faction") == "Horde" && CharacterScenes.DefaultScene("DRAENEI", "faction") == "Alliance", "faction scenes");
    string text = CharacterScenes.Text("new", new Dictionary<string, string> { ["draenei"] = "Human", ["GNOME"] = "Or2", ["BAD\\"] = "x", ["ORC"] = "a\"b" });
    Check(text.Contains("TEMUCRAFT_CHARACTER_SCENES = \"new\";") && text.Contains("[\"DRAENEI\"] = \"Human\",") && text.Contains("[\"GNOME\"] = \"Or2\","), "picks written: " + text);
    Check(!text.Contains("BAD") && !text.Contains("ORC"), "unsafe names left out");
    Check(CharacterScenes.Text("faction", new Dictionary<string, string>()).Contains("\"faction\""), "faction mode written");
    Check(CharacterScenes.ModeOf("HD") == "new" && CharacterScenes.ModeOf("Faction") == "faction" && CharacterScenes.ModeOf("Classic") == "old", "option to mode");
    string wow = Path.Combine(Path.GetTempPath(), "tc-scenes-" + Guid.NewGuid().ToString("N"));
    try
    {
        Check(CharacterScenes.Write(wow, "old", new Dictionary<string, string>()), "first write");
        Check(!CharacterScenes.Write(wow, "old", new Dictionary<string, string>()), "unchanged: not written again");
        Check(File.ReadAllText(Path.Combine(wow, "Interface", "TemucraftScenes.lua")).Contains("\"old\""), "Classic = old");
    }
    finally { try { Directory.Delete(wow, true); } catch (IOException) { } }
    return Task.CompletedTask;
}

static async Task CharacterSummaryFile()
{
    // Lua strings: quotes, backslashes and control characters escaped; UTF-8 names kept as they are
    Check(CharacterSummary.LuaString("a\"b\\c") == "\"a\\\"b\\\\c\"", "quote and backslash: " + CharacterSummary.LuaString("a\"b\\c"));
    Check(CharacterSummary.LuaString("x\ny\r\t") == "\"x\\ny\\r\\t\"", "new lines and tabs");
    Check(CharacterSummary.LuaString("\u00011") == "\"\\0011\"", "control characters as three digits: " + CharacterSummary.LuaString("\u00011"));
    Check(CharacterSummary.LuaString("Babý ]]") == "\"Babý ]]\"", "accents and brackets as they are");

    string json = """
        {"generated": 1, "realms": [
          {"id": 1, "name": "Temucraft", "characters": {
            "Thrall": {"spec": "Restoration", "professions": ["Mining", "Herbalism"], "money": 162575561, "mail": ["Jaina", "Auction House"]},
            "Babý": {"money": 0, "professions": [], "mail": []},
            "Odd\"Name": {"spec": "Fu\\ry", "money": -5, "mail": ["Mr \"X\""], "professions": "not a list"}}},
          {"id": 3, "name": "[PTR] Falric", "characters": {"Tester": {"money": 10}}}]}
        """;
    IReadOnlyList<CharacterSummaryRealm> realms = CharacterSummary.Parse(json);
    Check(realms.Count == 2 && realms[0].Characters.Count == 3, "two realms, three characters on Live");
    Check(CharacterSummary.Pick(realms, GameVersions.PtrRealmId, "whatever")?.Name == "[PTR] Falric", "the PTR by its realm id");
    Check(CharacterSummary.Pick(realms, 7, "temucraft ")?.Id == 1, "else by name");
    Check(CharacterSummary.Pick(realms, 7, "Other") is null, "a realm the server didn't send");
    CharacterSummaryEntry odd = realms[0].Characters["Odd\"Name"];
    Check(odd.Money is null && odd.Professions.Count == 0 && odd.Spec == "Fu\\ry", "bad values are left out");

    string text = CharacterSummary.Text(realms[0], ["Temucraft", "Temucraft", null, "Temucraft (old name)"]);
    Check(text.Contains("TEMUCRAFT_CHAR_SUMMARY = {\r\n"), "the table: " + text);
    Check(text.Contains("\t[\"Temucraft\"] = {\r\n") && text.Contains("\t[\"Temucraft (old name)\"] = {\r\n")
          && text.Split("[\"Temucraft\"]").Length == 2, "each realm key once");
    Check(text.Contains("\t\t[\"Thrall\"] = { spec = \"Restoration\", professions = { \"Mining\", \"Herbalism\" }, money = 162575561, mail = { \"Jaina\", \"Auction House\" } },\r\n"), "a full character: " + text);
    Check(text.Contains("\t\t[\"Babý\"] = { money = 0 },\r\n"), "no professions or mail: left out");
    Check(text.Contains("[\"Odd\\\"Name\"] = { spec = \"Fu\\\\ry\", mail = { \"Mr \\\"X\\\"\" } }"), "escaped names and senders: " + text);

    string wow = TempDir();
    string file = Path.Combine(wow, "Interface", "TemucraftCharSummary.lua");
    try
    {
        // written for the version's realm, under the launcher's realm name and the server's
        var first = await CharacterSummary.RefreshAsync(_ => Task.FromResult<string?>(json), wow, GameVersions.LiveRealmId, "Temucraft");
        Check(first.Outcome == CharacterSummary.Outcome.Written && first.Characters == 3, "written: " + first);
        string written = File.ReadAllText(file);
        Check(written.Contains("[\"Thrall\"]") && !written.Contains("Tester") && !File.Exists(file + ".tmp"), "only Live's characters");
        Check(File.ReadAllBytes(file)[0] == (byte)'-', "no BOM");
        Check((await CharacterSummary.RefreshAsync(_ => Task.FromResult<string?>(json), wow, GameVersions.LiveRealmId, "Temucraft")).Outcome == CharacterSummary.Outcome.Unchanged, "unchanged: not written again");

        // every failure keeps the old file
        var failed = await CharacterSummary.RefreshAsync(_ => throw new HttpRequestException("down"), wow, 1, "Temucraft");
        Check(failed.Outcome == CharacterSummary.Outcome.Failed && failed.Error == "down" && File.ReadAllText(file) == written, "no answer: old file kept");
        Check((await CharacterSummary.RefreshAsync(_ => Task.FromResult<string?>("{not json"), wow, 1, "Temucraft")).Outcome == CharacterSummary.Outcome.Failed && File.ReadAllText(file) == written, "bad JSON: old file kept");
        Check((await CharacterSummary.RefreshAsync(_ => Task.FromResult<string?>("""{"x": 1}"""), wow, 1, "Temucraft")).Outcome == CharacterSummary.Outcome.Failed && File.ReadAllText(file) == written, "no realms list: old file kept");
        Check((await CharacterSummary.RefreshAsync(_ => Task.FromResult<string?>(null), wow, 1, "Temucraft")).Outcome == CharacterSummary.Outcome.NotOnServer && File.ReadAllText(file) == written, "no char-summary on the server: old file kept");
        Check((await CharacterSummary.RefreshAsync(_ => Task.FromResult<string?>("""{"realms": []}"""), wow, 1, "Temucraft")).Outcome == CharacterSummary.Outcome.NoRealm && File.ReadAllText(file) == written, "realm missing: old file kept");
        using (CancellationTokenSource cancelled = new())
        {
            cancelled.Cancel();
            Check((await CharacterSummary.RefreshAsync(t => Task.FromCanceled<string?>(t), wow, 1, "Temucraft", cancelled.Token)).Outcome == CharacterSummary.Outcome.Failed && File.ReadAllText(file) == written, "timed out: old file kept");
        }

        // through the real client: the login goes along; a refused login keeps the old file
        ServerSettings settings = ServerSettings.Parse(["SERVER_URL=https://files.example.com/wow files/"]);
        FakeServer server = new(new Dictionary<string, byte[]> { [CharacterSummary.ServerPath] = System.Text.Encoding.UTF8.GetBytes("""{"realms": [{"id": 1, "name": "Temucraft", "characters": {}}]}""") });
        using (ServerClient client = new(settings, "ryan", "secret", server))
        {
            var empty = await CharacterSummary.RefreshAsync(t => client.GetTextAsync(CharacterSummary.ServerPath, t), wow, 1, "Temucraft");
            Check(empty.Outcome == CharacterSummary.Outcome.Written && server.LastAuth is { Length: > 0 } && server.Requests.Contains("wow%20files/char-summary"), "fetched with the login: " + string.Join(", ", server.Requests));
            Check(File.ReadAllText(file).Contains("\t[\"Temucraft\"] = {\r\n\t},") && !File.ReadAllText(file).Contains("Thrall"), "no characters any more: an empty realm (old mail badges go)");
        }
        string kept = File.ReadAllText(file);
        using (ServerClient refused = new(settings, "ryan", "wrong", new FakeServer([]) { ForceStatus = HttpStatusCode.Unauthorized }))
            Check((await CharacterSummary.RefreshAsync(t => refused.GetTextAsync(CharacterSummary.ServerPath, t), wow, 1, "Temucraft")).Outcome == CharacterSummary.Outcome.Failed && File.ReadAllText(file) == kept, "refused login: old file kept");
    }
    finally { try { Directory.Delete(wow, true); } catch (IOException) { } }
}

static Task CharacterTicketSaved()
{
    string dir = TempDir();
    try
    {
        Uri server = new("https://files.example.com/wow/"), other = new("https://elsewhere.example.com/wow/");
        XorProtector protector = new();
        CharacterTicketStore store = new(Path.Combine(dir, "sub", "char-ticket.dat"), protector);
        Check(store.IsSupported && store.Load(server) is null, "nothing saved yet");
        CharacterTicket ticket = new(server.ToString(), "RYAN", "abcdefghijklmnopqrstuvwxyz0123456789ABCDEFG");
        Check(store.Save(ticket) && protector.Calls == 1, "saved through the protector");
        byte[] raw = File.ReadAllBytes(store.File);
        string rawText = System.Text.Encoding.UTF8.GetString(raw);
        Check(!rawText.Contains(ticket.Ticket) && !rawText.Contains("RYAN") && rawText.StartsWith("TCT1"), "encrypted on disk");
        Check(store.Load(server) == ticket, "read back");
        Check(store.Load(other) is null, "never sent to another server");
        Check(new CharacterTicketStore(store.File, null).Load(server) is null && !new CharacterTicketStore(store.File, null).Save(ticket), "no protector: nothing kept");
        File.WriteAllBytes(store.File, [.. "TCT1"u8.ToArray(), 1, 2, 3]);
        Check(store.Load(server) is null, "a broken file: log in again");
        store.Save(ticket);
        store.Clear();
        Check(!File.Exists(store.File) && store.Load(server) is null, "cleared");
        store.Clear();   // twice is fine
        if (OperatingSystem.IsWindows())
        {
            CharacterTicketStore dpapi = new(Path.Combine(dir, "dpapi.dat"), new DpapiProtector());
            Check(dpapi.Save(ticket) && dpapi.Load(server) == ticket && !File.ReadAllText(dpapi.File).Contains(ticket.Ticket), "DPAPI round trip");
        }
        // the account name for the window comes from the game's Config.wtf
        Directory.CreateDirectory(Path.Combine(dir, "WTF"));
        File.WriteAllText(Path.Combine(dir, "WTF", "Config.wtf"), "SET realmName \"Temucraft\"\r\nSET accountName \"ryan\"\r\n");
        Check(CharacterLogin.AccountFromConfig(dir) == "ryan" && CharacterLogin.AccountFromConfig(Path.Combine(dir, "none")) is null, "accountName");
    }
    finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
    return Task.CompletedTask;
}

static async Task CharacterLoginFlow()
{
    string dir = TempDir();
    string wow = Path.Combine(dir, "wow");
    string file = Path.Combine(wow, "Interface", "TemucraftCharSummary.lua");
    try
    {
        Uri server = new("https://files.example.com/wow/");
        const string mine = """{"realms": [{"id": 1, "name": "Temucraft", "characters": {"Thrall": {"money": 5}}}]}""";
        const string nobody = """{"generated": 1, "realms": []}""";
        const string rejected = """{"error": "ticket", "reason": "expired"}""";
        HashSet<string> good = ["T1", "T2"];
        List<string?> sent = [];
        Task<ServerAnswer> Get(string? ticket, CancellationToken _)
        {
            sent.Add(ticket);
            return Task.FromResult(ticket is null ? new ServerAnswer(200, nobody) : good.Contains(ticket) ? new ServerAnswer(200, mine) : new ServerAnswer(403, rejected));
        }
        CharacterTicketStore store = new(Path.Combine(dir, "t.dat"), new XorProtector());
        CharacterLoginSession session = new();
        int asked = 0;
        CharacterTicket? answer = null;
        Task<CharacterTicket?> Ask() { asked++; return Task.FromResult(answer); }

        // no ticket: asked; "Not now" (null) keeps the old file and isn't asked again this session
        var r = await CharacterLogin.RefreshAsync(Get, () => { session.SayNotNow(); return Ask(); }, store, session, server, wow, 1, "Temucraft");
        Check(asked == 1 && r.Outcome == CharacterSummary.Outcome.NoRealm && !File.Exists(file), "Not now: nothing written " + r);
        r = await CharacterLogin.RefreshAsync(Get, Ask, store, session, server, wow, 1, "Temucraft");
        Check(asked == 1 && sent.All(t => t is null), "Not now: no window at the next PLAY");
        Check(!new CharacterLoginSession().NotNow, "a new launcher start asks again");

        // logged in (Remember me: saved by the window): the summary comes with the ticket
        session = new CharacterLoginSession();
        answer = new CharacterTicket(server.ToString(), "RYAN", "T1");
        sent.Clear();
        r = await CharacterLogin.RefreshAsync(Get, () => { store.Save(answer!); return Ask(); }, store, session, server, wow, 1, "Temucraft");
        Check(asked == 2 && r.Outcome == CharacterSummary.Outcome.Written && File.ReadAllText(file).Contains("Thrall") && sent.SequenceEqual([null, "T1"]), "logged in: " + string.Join(",", sent));
        sent.Clear();
        r = await CharacterLogin.RefreshAsync(Get, Ask, store, session, server, wow, 1, "Temucraft");
        Check(asked == 2 && sent.SequenceEqual(["T1"]) && r.Outcome == CharacterSummary.Outcome.Unchanged, "saved ticket: one request, no window");

        // the server no longer takes it: dropped, asked again once; a new ticket is used straight away
        good.Remove("T1");
        answer = new CharacterTicket(server.ToString(), "RYAN", "T2");
        sent.Clear();
        r = await CharacterLogin.RefreshAsync(Get, () => { store.Save(answer!); return Ask(); }, store, session, server, wow, 1, "Temucraft");
        Check(asked == 3 && r.Dropped == "expired" && sent.SequenceEqual(["T1", null, "T2"]) && store.Load(server)?.Ticket == "T2", "re-asked once: " + string.Join(",", sent) + " " + r);

        // dropped again and the new login is refused too: asked only once, the old file stays
        string kept = File.ReadAllText(file);
        good.Clear();
        answer = new CharacterTicket(server.ToString(), "RYAN", "T3");
        sent.Clear();
        r = await CharacterLogin.RefreshAsync(Get, () => { store.Save(answer!); return Ask(); }, store, session, server, wow, 1, "Temucraft");
        Check(asked == 4 && sent.SequenceEqual(["T2", null, "T3"]) && store.Load(server) is null && File.ReadAllText(file) == kept, "never twice: " + string.Join(",", sent));

        // Remember me off: the ticket lives in the session only
        good.Add("T4");
        session = new CharacterLoginSession { SessionTicket = new CharacterTicket(server.ToString(), "RYAN", "T4") };
        sent.Clear();
        r = await CharacterLogin.RefreshAsync(Get, Ask, store, session, server, wow, 1, "Temucraft");
        Check(asked == 4 && sent.SequenceEqual(["T4"]) && !File.Exists(store.File), "session ticket, nothing on disk");

        // a server whose launcher login already finds the account: no window
        session = new CharacterLoginSession();
        r = await CharacterLogin.RefreshAsync((_, _) => Task.FromResult(new ServerAnswer(200, mine)), Ask, store, session, server, wow, 1, "Temucraft");
        Check(asked == 4 && r.Outcome == CharacterSummary.Outcome.Unchanged, "no ticket needed: no window");
        // no char-summary (404), or a timeout: no window, the old file stays
        r = await CharacterLogin.RefreshAsync((_, _) => Task.FromResult(new ServerAnswer(404, "")), Ask, store, session, server, wow, 1, "Temucraft");
        Check(asked == 4 && r.Outcome == CharacterSummary.Outcome.NotOnServer, "404: no window");
        r = await CharacterLogin.RefreshAsync((_, t) => Task.FromException<ServerAnswer>(new TaskCanceledException()), Ask, store, session, server, wow, 1, "Temucraft");
        Check(asked == 4 && r.Outcome == CharacterSummary.Outcome.Failed && File.ReadAllText(file) == kept, "timeout: old file kept");
        r = await CharacterLogin.RefreshAsync((_, _) => Task.FromResult(new ServerAnswer(500, "{}")), Ask, store, session, server, wow, 1, "Temucraft");
        Check(r.Outcome == CharacterSummary.Outcome.Failed && File.ReadAllText(file) == kept, "500: old file kept");
        // an older server without logins: the window isn't shown again this session
        session.ServerHasNoLogin();
        Check(!session.ShouldAsk(null), "no login on the server: not asked");
        session.Reset();
        Check(session.ShouldAsk(null) && !session.ShouldAsk(new CharacterTicket("", "A", "B")), "Log in on the Settings page asks again");

        // Log out: the character screen's lines go
        Check(CharacterSummary.Clear(wow) && !File.ReadAllText(file).Contains("Thrall") && File.ReadAllText(file).Contains("TEMUCRAFT_CHAR_SUMMARY = {\r\n};"), "cleared after Log out");
        Check(!CharacterSummary.Clear(Path.Combine(dir, "no-game")), "no file: nothing written");
    }
    finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
}

static async Task CharacterLoginAnswers()
{
    Uri server = new("https://files.example.com/wow/");
    TicketLoginResult ok = CharacterLogin.ReadLoginAnswer(server, new(200, """{"ticket": "abcdefghijklmnopqrstuvwxyz", "account": "RYAN", "expires": 0}"""));
    Check(ok.Status == TicketLoginStatus.LoggedIn && ok.Ticket == new CharacterTicket(server.ToString(), "RYAN", "abcdefghijklmnopqrstuvwxyz"), "logged in");
    Check(CharacterLogin.ReadLoginAnswer(server, new(403, """{"error": "login"}""")).Status == TicketLoginStatus.WrongLogin, "wrong password");
    TicketLoginResult rate = CharacterLogin.ReadLoginAnswer(server, new(429, """{"error": "rate", "retry_after": 125}"""));
    Check(rate.Status == TicketLoginStatus.TooManyTries && rate.RetryAfterSeconds == 125, "too many tries");
    Check(CharacterLogin.ReadLoginAnswer(server, new(405, """{"error": "GET only"}""")).Status == TicketLoginStatus.NotOnServer, "an older char-summary");
    Check(CharacterLogin.ReadLoginAnswer(server, new(404, "")).Status == TicketLoginStatus.NotOnServer, "no char-summary");
    Check(CharacterLogin.ReadLoginAnswer(server, new(200, """{"realms": []}""")).Status == TicketLoginStatus.NotOnServer, "a summary, not a ticket");
    Check(CharacterLogin.ReadLoginAnswer(server, new(401, "<html>")).Status == TicketLoginStatus.Failed, "the launcher login refused");
    Check(CharacterLogin.RejectedTicket(new(403, """{"error": "ticket", "reason": "ip"}""")) == "ip" && CharacterLogin.RejectedTicket(new(403, "<html>Forbidden</html>")) is null
          && CharacterLogin.RejectedTicket(new(200, """{"error": "ticket"}""")) is null, "a rejected ticket, not Apache's 403");

    // through the real client: the form, the header and the launcher login all go along
    ServerSettings settings = ServerSettings.Parse(["SERVER_URL=https://files.example.com/wow/"]);
    FakeCharSummary fake = new();
    using ServerClient client = new(settings, "temucraft", "shared", fake);
    TicketLoginResult wrong = await CharacterLogin.LoginAsync((form, t) => client.RequestAsync(CharacterSummary.ServerPath, form, token: t), settings.ServerUrl, " ryan ", "nope");
    Check(wrong.Status == TicketLoginStatus.WrongLogin && fake.LastBody == "action=login&account=ryan&password=nope", "wrong: " + fake.LastBody);
    TicketLoginResult right = await CharacterLogin.LoginAsync((form, t) => client.RequestAsync(CharacterSummary.ServerPath, form, token: t), settings.ServerUrl, "ryan", "right!");
    Check(right.Status == TicketLoginStatus.LoggedIn && right.Ticket!.Server == settings.ServerUrl.ToString(), "right");
    fake.Good.Add(right.Ticket.Ticket);
    ServerAnswer summary = await client.RequestAsync(CharacterSummary.ServerPath, headers: new Dictionary<string, string> { [CharacterLogin.Header] = right.Ticket.Ticket });
    Check(summary.Status == 200 && summary.Body.Contains("Thrall") && fake.Seen.Last() == $"GET /wow/char-summary {right.Ticket.Ticket} Basic", "summary with the ticket: " + fake.Seen.Last());
    await CharacterLogin.LogoutAsync((form, t) => client.RequestAsync(CharacterSummary.ServerPath, form, new Dictionary<string, string> { [CharacterLogin.Header] = right.Ticket.Ticket }, t));
    Check(fake.Good.Count == 0 && fake.LastBody == "action=logout", "logged out on the server");
    ServerAnswer after = await client.RequestAsync(CharacterSummary.ServerPath, headers: new Dictionary<string, string> { [CharacterLogin.Header] = right.Ticket.Ticket });
    Check(CharacterLogin.RejectedTicket(after) == "ip", "the old ticket is refused");
    TicketLoginResult down = await CharacterLogin.LoginAsync((_, _) => throw new HttpRequestException("no route"), settings.ServerUrl, "ryan", "x");
    Check(down.Status == TicketLoginStatus.Failed && down.Error == "no route", "no answer: failed, never thrown");
}

static Task TestingFilesInAndOut()
{
    string root = Path.Combine(Path.GetTempPath(), "temucraft-testing-" + Guid.NewGuid().ToString("N"));
    string launcher = Path.Combine(root, "launcher"), wow = Path.Combine(root, "wow");
    Directory.CreateDirectory(launcher); Directory.CreateDirectory(wow);
    try
    {
        string mpq = Path.Combine(root, "patch-enUS-Z.MPQ");
        File.WriteAllText(mpq, "test");
        File.WriteAllLines(Path.Combine(launcher, TestingFiles.FileName), [
            "# comment",
            $"{mpq} = Data\\{{locale}}\\patch-{{locale}}-Z.MPQ",
            "missing.mpq = Data/x.MPQ",
            $"{mpq} = ../outside.MPQ" ]);
        List<string> log = TestingFiles.Apply(launcher, wow, ["enUS", "deDE"]);
        Check(File.Exists(Path.Combine(wow, "Data", "enUS", "patch-enUS-Z.MPQ")), "enUS copy");
        Check(File.Exists(Path.Combine(wow, "Data", "deDE", "patch-deDE-Z.MPQ")), "deDE copy");
        Check(log.Count(l => l.Contains("does not exist")) == 1, "missing source reported");
        Check(log.Count(l => l.Contains("not a path inside")) == 1, "outside path refused");
        Check(!TestingFiles.Apply(launcher, wow, ["enUS", "deDE"]).Any(l => l.Contains("copied")), "unchanged files are not copied again");
        File.Delete(Path.Combine(launcher, TestingFiles.FileName));
        TestingFiles.Apply(launcher, wow, ["enUS", "deDE"]);
        Check(!File.Exists(Path.Combine(wow, "Data", "enUS", "patch-enUS-Z.MPQ")), "removed when testing.env is gone");
        Check(!File.Exists(Path.Combine(wow, "Data", "deDE", "patch-deDE-Z.MPQ")), "removed (deDE)");
    }
    finally { Directory.Delete(root, recursive: true); }
    return Task.CompletedTask;
}
static string HexOf(char c) => new(c, 64);

static async Task RealmStatusBlock()
{
    IReadOnlyList<NavLink> nav = ServerSettings.ParseNav("Register|https://reg.example.com:4000/signup; Database|https://db.example.com/aowow/index.php?home");
    Check(RealmStatus.Website(nav)?.ToString() == "https://db.example.com/aowow/", "website from the Database link: " + RealmStatus.Website(nav));
    Check(RealmStatus.Website(ServerSettings.ParseNav("Register|https://reg.example.com:4000/"))?.ToString() == "https://reg.example.com:4000/", "first link without a site name");
    Check(RealmStatus.Website([]) is null, "no links, no website");

    LauncherPolicy none = LauncherPolicy.From(null);
    Check(RealmStatus.StatusUrl(none, nav)?.ToString() == "https://db.example.com/aowow/?realm-status=data", "default address: " + RealmStatus.StatusUrl(none, nav));
    LauncherPolicy set = LauncherPolicy.From(System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, System.Text.Json.JsonElement>>(
        """{"realmStatusUrl":{"value":"https://site.example.com/?realm-status=data"},"playerMapUrl":"https://site.example.com/map","reportBugUrl":{"value":"https://bugs.example.com/"}}"""));
    Check(set.Unknown.Count == 0 && set.Setting("reportBugUrl") is not null, "link settings are known: " + string.Join(",", set.Unknown));
    Check(RealmStatus.StatusUrl(set, nav)?.ToString() == "https://site.example.com/?realm-status=data", "policy address");
    LauncherPolicy off = LauncherPolicy.From(System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, System.Text.Json.JsonElement>>("""{"realmStatusUrl":{"value":false}}"""));
    Check(RealmStatus.StatusUrl(off, nav) is null, "false turns the block off");

    string json = """
    {"generated":1,"cacheSeconds":30,"realms":[{"id":1,"name":"Temucraft","online":true,"players":12,"alliance":5,"horde":7,"peak":57,"peakTime":1790000000,"startedAt":1,"uptime":93720,"classes":{"1":3},"races":{},"levels":[0,1,2,0,0,0,0,0,9]},
     {"id":2,"name":"PTR","online":false,"players":0,"alliance":0,"horde":0,"peak":3,"peakTime":0,"startedAt":0,"uptime":0,"classes":{},"races":{},"levels":[]}],
     "names":{"classes":{"1":"Warrior"},"races":{}},"mapEnabled":true,"mapUrl":"https://db.example.com/aowow/?player-map"}
    """;
    FakeServer server = new(new Dictionary<string, byte[]> { ["aowow/"] = System.Text.Encoding.UTF8.GetBytes(json) });
    RealmStatus status = await RealmStatus.FetchAsync(new Uri("https://db.example.com/aowow/?realm-status=data"), null, server);
    Check(status.Realms.Count == 2 && status.Realms[0] is { Name: "Temucraft", Online: true, Players: 12, Peak: 57, Alliance: 5, Horde: 7, Uptime: 93720 }
          && !status.Realms[1].Online, string.Join(" | ", status.Realms));
    Check(RealmStatus.Duration(93720) == "1d 2h" && RealmStatus.Duration(3720) == "1h 2m" && RealmStatus.Duration(0) == "-", "durations");
    Uri statusUrl = new("https://db.example.com/aowow/?realm-status=data");
    Check(RealmStatus.PlayerMapUrl(none, nav, status, statusUrl)?.ToString() == "https://db.example.com/aowow/?player-map", "map link from the website");
    Check(RealmStatus.PlayerMapUrl(set, nav, status, statusUrl)?.ToString() == "https://site.example.com/map", "map link from the policy");
    Check(RealmStatus.PlayerMapUrl(none, nav, RealmStatus.Parse("""{"realms":[],"mapEnabled":false}"""), statusUrl) is null, "map turned off on the website");
    Check(RealmStatus.PlayerMapUrl(none, nav, RealmStatus.Parse("""{"realms":[]}"""), statusUrl)?.ToString() == "https://db.example.com/aowow/?player-map", "map link built");
}

static Task OptionGroups()
{
    Manifest m = Manifest.Parse("""
    {"optionGroups":[{"name":"Login screen","options":["Classic","Northrend"]},{"name":"HD","options":["On"],"optional":true}],
     "files":[{"path":"Data/patch-L.MPQ","url":"o/a","size":1,"sha256":"SHA_A","category":"option","group":"Login screen","option":"Classic"},
              {"path":"Data/patch-L.MPQ","url":"o/b","size":1,"sha256":"SHA_B","category":"option","group":"Login screen","option":"Northrend"},
              {"path":"Data/patch-H.MPQ","url":"o/c","size":1,"sha256":"SHA_C","category":"option","group":"HD","option":"On"}]}
    """.Replace("SHA_A", HexOf('a')).Replace("SHA_B", HexOf('b')).Replace("SHA_C", HexOf('c')));
    string wow = TempDir();
    var none = UpdatePlanner.Wanted(m, new InstallChoice(wow, [], false));
    Check(none.Count == 1 && none[0].File.Url == "o/a", "default picks the first option, optional groups none");
    Check(UpdatePlanner.Unchosen(m, new InstallChoice(wow, [], false)).SequenceEqual(["Data/patch-H.MPQ"]), "same path of the picked option is kept");
    var picked = UpdatePlanner.Wanted(m, new InstallChoice(wow, [], false, Options: new Dictionary<string, string> { ["Login screen"] = "Northrend", ["HD"] = "On" }));
    Check(picked.Select(p => p.File.Url).Order().SequenceEqual(["o/b", "o/c"]), "picked options");
    return Task.CompletedTask;
}

static Task ConfigWtfEdits()
{
    string wow = TempDir();
    Directory.CreateDirectory(Path.Combine(wow, "WTF"));
    File.WriteAllText(Path.Combine(wow, "WTF", "Config.wtf"), "SET gxResolution \"1920x1080\"\nSET farclip \"777\"\n");
    ConfigWtf c = ConfigWtf.Load(wow);
    Check(c.Get("FARCLIP") == "777", "reads case-insensitively");
    c.Set("farclip", "1277"); c.Set("maxFPS", "144"); c.Set("gxResolution", null); c.Save();
    string text = File.ReadAllText(Path.Combine(wow, "WTF", "Config.wtf"));
    Check(text.Contains("SET farclip \"1277\"") && text.Contains("SET maxFPS \"144\"") && !text.Contains("gxResolution"), text);
    return Task.CompletedTask;
}

static Task LargeAddressAwareBit()
{
    string dir = TempDir(), exe = Path.Combine(dir, "Wow.exe");
    byte[] image = new byte[512];
    image[0] = (byte)'M'; image[1] = (byte)'Z';
    BitConverter.GetBytes(0x80).CopyTo(image, 0x3C);
    BitConverter.GetBytes(0x00004550u).CopyTo(image, 0x80);
    BitConverter.GetBytes((ushort)0x0102).CopyTo(image, 0x80 + 22);
    File.WriteAllBytes(exe, image);
    Check(!LargeAddressAware.IsEnabled(exe), "starts off");
    LargeAddressAware.Set(exe, true);
    Check(LargeAddressAware.IsEnabled(exe) && File.Exists(exe + ".bak"), "on with backup");
    Check(BitConverter.ToUInt16(File.ReadAllBytes(exe), 0x80 + 22) == 0x0122, "only the one bit changes");
    LargeAddressAware.Set(exe, false);
    Check(!LargeAddressAware.IsEnabled(exe), "off again");
    return Task.CompletedTask;
}

static Task CatalogRules()
{
    var list = AddonFolder.ParseCatalog("""[{"name":"A","repo":"Temucraft/addon-a","branch":"main","folders":["A"],"required":true}]""");
    Check(list[0].ZipUrl == "https://codeload.github.com/Temucraft/addon-a/zip/refs/heads/main", list[0].ZipUrl);
    foreach (string bad in new[] { """[{"name":"B","repo":"https://evil/x"}]""", """[{"name":"C","repo":"a/b","folders":["../x"]}]""" })
    {
        bool threw = false;
        try { AddonFolder.ParseCatalog(bad); } catch (InvalidDataException) { threw = true; }
        Check(threw, "refused " + bad);
    }
    return Task.CompletedTask;
}

static Task UntrackedPatches()
{
    string wow = TempDir();
    Directory.CreateDirectory(Path.Combine(wow, "Data", "enUS"));
    foreach (string f in new[] { "common.MPQ", "patch-3.MPQ", "patch-A.MPQ", "patch-Z.MPQ", "enUS/patch-enUS-3.MPQ", "enUS/patch-enUS-X.MPQ" })
        File.WriteAllText(Path.Combine(wow, "Data", f), "");
    Manifest m = Manifest.Parse("""{"files":[{"path":"Data/patch-A.MPQ","url":"p/a","size":0,"sha256":"SHA"}]}""".Replace("SHA", HexOf('a')));
    var found = Untracked.Find(wow, m);
    Check(found.Order().SequenceEqual(["Data/enUS/patch-enUS-X.MPQ", "Data/patch-Z.MPQ"]), string.Join(",", found));
    return Task.CompletedTask;
}

static Task BackupsAndMacros()
{
    string wow = TempDir(), char1 = Path.Combine(wow, "WTF", "Account", "ME", "Realm", "Hero");
    Directory.CreateDirectory(char1);
    File.WriteAllText(Path.Combine(char1, "macros-cache.txt"), "MACRO 1");
    File.WriteAllText(Path.Combine(wow, "WTF", "Config.wtf"), "SET a \"1\"");
    string zip = Path.Combine(TempDir(), "m.zip");
    Check(Backups.ExportMacros(wow, zip) == 1, "one macro file exported");
    File.WriteAllText(Path.Combine(char1, "macros-cache.txt"), "changed");
    Check(Backups.ImportMacros(wow, zip) == 1 && File.ReadAllText(Path.Combine(char1, "macros-cache.txt")) == "MACRO 1", "imported back");
    string backup = Backups.Create(wow, "test", includeAddons: false, keep: 50);
    File.WriteAllText(Path.Combine(wow, "WTF", "Config.wtf"), "broken");
    Backups.Restore(wow, backup);
    Check(File.ReadAllText(Path.Combine(wow, "WTF", "Config.wtf")) == "SET a \"1\"", "restored");
    return Task.CompletedTask;
}

foreach ((string name, Func<Task> body) in tests)
{
    try
    {
        await body();
        Console.WriteLine($"  pass  {name}");
    }
    catch (Exception e)
    {
        failed++;
        Console.WriteLine($"  FAIL  {name}: {e.Message}");
    }
}
Console.WriteLine(failed == 0 ? $"{tests.Count} passed" : $"{failed} of {tests.Count} FAILED");
return failed == 0 ? 0 : 1;

static void Assert(bool condition, string message)
{
    if (!condition)
        throw new Exception(message);
}

static void Throws<T>(Action action, string message) where T : Exception
{
    try
    {
        action();
    }
    catch (T)
    {
        return;
    }
    throw new Exception(message);
}

static string Sha(byte[] data) => Convert.ToHexStringLower(SHA256.HashData(data));

static string TempDir()
{
    string dir = Path.Combine(Path.GetTempPath(), "launcher-tests-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(dir);
    return dir;
}

static ManifestFile File1(string path, byte[] data, FileCategory category = FileCategory.Patch, string? locale = null) =>
    new() { Path = path, Url = "files/" + path, Size = data.Length, Sha256 = Sha(data), Category = category, Locale = locale };

static Task ManifestRoundTrip()
{
    Manifest manifest = new()
    {
        Realmlist = "logon.example",
        Files =
        [
            File1("Data/patch-A.MPQ", [1, 2, 3]),
            File1("Data/deDE/patch-deDE-4.MPQ", [4], FileCategory.Locale, "deDE"),
            File1("Data/enUS/patch-enUS-4.MPQ", [5], FileCategory.Locale, "enUS"),
        ],
        Obsolete = ["Data/patch-R.MPQ"],
    };
    Manifest back = Manifest.Parse(manifest.ToJson());
    Assert(back.Files.Count == 3 && back.Realmlist == "logon.example", "files or realmlist lost");
    Assert(back.Files[1].Category == FileCategory.Locale, "category lost");
    Assert(back.Locales.SequenceEqual(["deDE", "enUS"]), "locales: " + string.Join(",", back.Locales));
    Assert(back.ToJson().Contains("\"locale\""), "json isn't camelCase");
    return Task.CompletedTask;
}

static Task ManifestRejectsUnsafePaths()
{
    foreach (string bad in new[] { "../Wow.exe", "Data/../../x", "/etc/passwd", "C:/Windows/x", "Data\\..\\..\\x" })
    {
        Manifest manifest = new() { Files = [File1(bad, [1])] };
        Throws<InvalidDataException>(() => Manifest.Parse(manifest.ToJson()), "accepted " + bad);
    }
    Manifest obsolete = new() { Obsolete = ["../../boot.ini"] };
    Throws<InvalidDataException>(() => Manifest.Parse(obsolete.ToJson()), "accepted an unsafe obsolete path");
    Throws<InvalidDataException>(() => PathRules.Resolve("/tmp/wow", "../x"), "Resolve left the folder");
    Assert(PathRules.Resolve("/tmp/wow", "Data/patch-A.MPQ").EndsWith(Path.Combine("Data", "patch-A.MPQ")), "Resolve");
    return Task.CompletedTask;
}

static Task ManifestRejectsBadUrlsAndHashes()
{
    ManifestFile absolute = File1("Data/a.MPQ", [1]);
    absolute.Url = "https://evil.example/a.MPQ";
    Throws<InvalidDataException>(() => Manifest.Parse(new Manifest { Files = [absolute] }.ToJson()), "absolute url");
    ManifestFile up = File1("Data/a.MPQ", [1]);
    up.Url = "../secret";
    Throws<InvalidDataException>(() => Manifest.Parse(new Manifest { Files = [up] }.ToJson()), "url with ..");
    ManifestFile hash = File1("Data/a.MPQ", [1]);
    hash.Sha256 = "abc";
    Throws<InvalidDataException>(() => Manifest.Parse(new Manifest { Files = [hash] }.ToJson()), "short hash");
    ManifestFile noLocale = File1("Data/enUS/x.MPQ", [1], FileCategory.Locale);
    Throws<InvalidDataException>(() => Manifest.Parse(new Manifest { Files = [noLocale] }.ToJson()), "locale file without locale");
    return Task.CompletedTask;
}

static Task EnvParsing()
{
    ServerSettings settings = ServerSettings.Parse(["# comment", "SERVER_URL = \"https://files.example/wow\""]);
    Assert(settings.ServerUrl.ToString() == "https://files.example/wow/", "url: " + settings.ServerUrl);
    Throws<InvalidDataException>(() => ServerSettings.Parse(["# nothing"]), "missing SERVER_URL accepted");
    Throws<InvalidDataException>(() => ServerSettings.Parse(["SERVER_URL=http://files.example/"]), "http accepted");
    Assert(ServerSettings.Parse(["SERVER_URL=http://192.168.1.5/", "ALLOW_HTTP=1"]).AllowHttp, "ALLOW_HTTP ignored");
    Throws<InvalidDataException>(() => ServerSettings.Parse(["SERVER_URL=ftp://x/"]), "ftp accepted");
    return Task.CompletedTask;
}

static Task PlannerChoices()
{
    Manifest manifest = new()
    {
        Files =
        [
            File1("Data/patch-A.MPQ", [1]),
            File1("Data/enUS/patch-enUS-4.MPQ", [2], FileCategory.Locale, "enUS"),
            File1("Data/deDE/patch-deDE-4.MPQ", [3], FileCategory.Locale, "deDE"),
            File1("Interface/AddOns/Hide/Hide.toc", [4], FileCategory.Addon),
            File1("Data/common.MPQ", [5], FileCategory.Base),
        ],
    };
    string wow = TempDir(), other = TempDir();
    var basic = UpdatePlanner.Wanted(manifest, new InstallChoice(wow, ["enUS"], Addons: false));
    Assert(basic.Select(p => p.File.Path).SequenceEqual(["Data/patch-A.MPQ", "Data/enUS/patch-enUS-4.MPQ"]),
        "basic: " + string.Join(",", basic.Select(p => p.File.Path)));
    var all = UpdatePlanner.Wanted(manifest, new InstallChoice(wow, ["ENUS", "deDE"], Addons: true, BaseFolder: other));
    Assert(all.Count == 5, "all: " + all.Count);
    Assert(all.Single(p => p.File.Category == FileCategory.Base).Target.StartsWith(other), "base files go to their own folder");
    return Task.CompletedTask;
}

static async Task OutdatedFiles()
{
    string wow = TempDir();
    byte[] good = [1, 2, 3], other = [9, 9, 9];
    Manifest manifest = new() { Files = [File1("Data/a.MPQ", good), File1("Data/b.MPQ", good), File1("Data/c.MPQ", good)] };
    Directory.CreateDirectory(Path.Combine(wow, "Data"));
    await File.WriteAllBytesAsync(Path.Combine(wow, "Data", "a.MPQ"), good);
    await File.WriteAllBytesAsync(Path.Combine(wow, "Data", "b.MPQ"), other);      // same size, different content
    var planned = UpdatePlanner.Wanted(manifest, new InstallChoice(wow, [], false)); // c.MPQ is missing
    var outdated = await UpdatePlanner.OutdatedAsync(planned, HashCache.Load(Path.Combine(wow, "cache.json")));
    Assert(outdated.Select(p => p.File.Path).SequenceEqual(["Data/b.MPQ", "Data/c.MPQ"]),
        "outdated: " + string.Join(",", outdated.Select(p => p.File.Path)));
}

static async Task HashCacheReuse()
{
    string dir = TempDir(), file = Path.Combine(dir, "x.bin"), cacheFile = Path.Combine(dir, "cache.json");
    await File.WriteAllBytesAsync(file, [1, 2, 3]);
    HashCache cache = HashCache.Load(cacheFile);
    string first = await cache.GetAsync(file);
    Assert(first == Sha([1, 2, 3]), "hash");
    cache.Save();

    // A stale cache entry is used as long as size and time match: proves the cache is read
    string text = (await File.ReadAllTextAsync(cacheFile)).Replace(first, new string('a', 64));
    await File.WriteAllTextAsync(cacheFile, text);
    Assert(await HashCache.Load(cacheFile).GetAsync(file) == new string('a', 64), "cache not used");

    // Changing the file refreshes it
    await File.WriteAllBytesAsync(file, [1, 2, 3, 4]);
    File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddMinutes(1));
    Assert(await HashCache.Load(cacheFile).GetAsync(file) == Sha([1, 2, 3, 4]), "changed file not hashed again");
}

static async Task DownloadVerifies()
{
    byte[] data = RandomNumberGenerator.GetBytes(300_000);
    FakeServer server = new(new() { ["files/Data/a.MPQ"] = data });
    using ServerClient client = new(ServerSettings.Parse(["SERVER_URL=https://f.example/"]), "u", "p", server);
    string dir = TempDir(), target = Path.Combine(dir, "Data", "a.MPQ");

    await client.DownloadAsync(File1("Data/a.MPQ", data), target);
    Assert(File.Exists(target) && (await File.ReadAllBytesAsync(target)).SequenceEqual(data), "not installed");
    Assert(!File.Exists(target + ".part"), "part left behind");
    Assert(server.LastAuth == "Basic " + Convert.ToBase64String("u:p"u8.ToArray()), "no basic auth sent");

    // The server sends something else than the manifest says: nothing gets installed
    ManifestFile lying = File1("Data/b.MPQ", data);
    server.Files["files/Data/b.MPQ"] = RandomNumberGenerator.GetBytes(data.Length);
    string bad = Path.Combine(dir, "Data", "b.MPQ");
    bool threw = false;
    try { await client.DownloadAsync(lying, bad); } catch (InvalidDataException) { threw = true; }
    Assert(threw && !File.Exists(bad) && !File.Exists(bad + ".part"), "corrupt file kept");
}

static async Task DownloadResumes()
{
    byte[] data = RandomNumberGenerator.GetBytes(500_000);
    FakeServer server = new(new() { ["files/Data/a.MPQ"] = data });
    using ServerClient client = new(ServerSettings.Parse(["SERVER_URL=https://f.example/"]), "u", "p", server);
    string dir = TempDir(), target = Path.Combine(dir, "Data", "a.MPQ");
    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
    await File.WriteAllBytesAsync(target + ".part", data[..200_000]);
    await File.WriteAllTextAsync(target + ".part.sha256", Sha(data));

    await client.DownloadAsync(File1("Data/a.MPQ", data), target);
    Assert(server.LastRangeFrom == 200_000, "no range request: " + server.LastRangeFrom);
    Assert((await File.ReadAllBytesAsync(target)).SequenceEqual(data), "resumed file differs");
    Assert(!File.Exists(target + ".part.sha256"), "the part's .sha256 left behind");
}

static async Task DownloadSkipsStalePart()
{
    // a part of the previous version (the file changed on the server since), with and without its .sha256
    byte[] oldData = RandomNumberGenerator.GetBytes(500_000), data = RandomNumberGenerator.GetBytes(500_000);
    FakeServer server = new(new() { ["files/Data/a.MPQ"] = data });
    using ServerClient client = new(ServerSettings.Parse(["SERVER_URL=https://f.example/"]), "u", "p", server);
    string dir = TempDir(), target = Path.Combine(dir, "Data", "a.MPQ");
    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
    foreach (bool withSha in new[] { true, false })
    {
        await File.WriteAllBytesAsync(target + ".part", oldData[..200_000]);
        if (withSha) await File.WriteAllTextAsync(target + ".part.sha256", Sha(oldData));
        await client.DownloadAsync(File1("Data/a.MPQ", data), target);
        Assert((await File.ReadAllBytesAsync(target)).SequenceEqual(data), "stale part resumed (with .sha256: " + withSha + ")");
        File.Delete(target);
    }

    // a part that claims the right version but holds other bytes: one fresh retry, no error
    await File.WriteAllBytesAsync(target + ".part", oldData[..200_000]);
    await File.WriteAllTextAsync(target + ".part.sha256", Sha(data));
    await client.DownloadAsync(File1("Data/a.MPQ", data), target);
    Assert((await File.ReadAllBytesAsync(target)).SequenceEqual(data), "a wrong part wasn't downloaded again");
}

static async Task LoginErrors()
{
    // a wrong password and an address that isn't allowed must look the same
    foreach ((HttpStatusCode code, string expected) in new[] { (HttpStatusCode.Unauthorized, ServerClient.RefusedMessage),
                                                              (HttpStatusCode.Forbidden, ServerClient.RefusedMessage) })
    {
        FakeServer server = new(new()) { ForceStatus = code };
        using ServerClient client = new(ServerSettings.Parse(["SERVER_URL=https://f.example/"]), "u", "p", server);
        try
        {
            await client.GetManifestAsync();
            throw new Exception("no error for " + code);
        }
        catch (LoginFailedException e)
        {
            Assert(e.Message.Contains(expected), "message: " + e.Message);
        }
    }
}

static Task GameFolderChanges()
{
    string wow = TempDir();
    Directory.CreateDirectory(Path.Combine(wow, "Data", "enUS"));
    Directory.CreateDirectory(Path.Combine(wow, "Data", "deDE"));
    Directory.CreateDirectory(Path.Combine(wow, "Data", "Interface")); // not a locale
    File.WriteAllText(Path.Combine(wow, "Data", "patch-R.MPQ"), "old");
    Assert(GameFolder.InstalledLocales(wow).SequenceEqual(["deDE", "enUS"]), "locales");
    GameFolder.WriteRealmlist(wow, "logon.example");
    Assert(File.ReadAllText(Path.Combine(wow, "Data", "deDE", "realmlist.wtf")).StartsWith("set realmlist logon.example"),
        "realmlist");
    var removed = GameFolder.RemoveObsolete(wow, ["Data/patch-R.MPQ", "Data/never-there.MPQ"]);
    Assert(removed.SequenceEqual(["Data/patch-R.MPQ"]) && !File.Exists(Path.Combine(wow, "Data", "patch-R.MPQ")), "obsolete");
    return Task.CompletedTask;
}

static async Task DownloadEscapesNames()
{
    byte[] data = [7, 7, 7];
    ManifestFile file = File1("Data/enUS/My Patch #2.MPQ", data);
    FakeServer server = new(new() { ["files/Data/enUS/My%20Patch%20%232.MPQ"] = data });
    using ServerClient client = new(ServerSettings.Parse(["SERVER_URL=https://f.example/wow files/"]), "u", "p", server);
    Assert(client.FileUri(file).AbsolutePath.EndsWith("/files/Data/enUS/My%20Patch%20%232.MPQ"), client.FileUri(file).ToString());
    string target = Path.Combine(TempDir(), "x.MPQ");
    await client.DownloadAsync(file, target);
    Assert(File.Exists(target), "not downloaded");
}

static async Task SampleManifest()
{
    string? path = Environment.GetEnvironmentVariable("LAUNCHER_SAMPLE_MANIFEST");
    if (path is null)
    {
        Console.WriteLine("        (skipped: set LAUNCHER_SAMPLE_MANIFEST to a manifest.json from server/make-manifest.py)");
        return;
    }
    Manifest manifest = Manifest.Parse(await File.ReadAllTextAsync(path));
    Assert(manifest.Files.Count > 0, "no files");
    Assert(manifest.Launcher is not null, "no launcher entry");
    Assert(manifest.Files.Any(f => f.Category == FileCategory.Locale && f.Locale is not null), "no locale files");
}

static Task SettingsSaveDefaults()
{
    string file = Path.Combine(TempDir(), "settings.json");
    UserSettings settings = new();
    settings.Save(file);   // threw ArgumentException before: the default window position was NaN
    UserSettings back = UserSettings.Load(file);
    Assert(back.WindowX is null && back.WindowY is null && back.WindowWidth == 980, "defaults lost");
    Assert(!File.Exists(file + ".tmp"), "temporary file left behind");
    settings.RememberWindow = true; settings.WindowX = 120; settings.WindowY = 80; settings.Save(file);
    back = UserSettings.Load(file);
    Assert(back.RememberWindow && back.WindowX == 120 && back.WindowY == 80, "position lost");
    File.WriteAllText(file, """{"WindowX":"NaN","Username":"ryan"}""");
    Assert(UserSettings.Load(file).Username == "ryan", "an old file with NaN didn't load");
    File.WriteAllText(file, "{ broken");
    Assert(UserSettings.Load(file).Username == "", "a broken file didn't fall back to the defaults");
    return Task.CompletedTask;
}

static Task ConfigWtfKeepsUtf8()
{
    string wow = TempDir();
    Directory.CreateDirectory(Path.Combine(wow, "WTF"));
    string file = Path.Combine(wow, "WTF", "Config.wtf");
    File.WriteAllText(file, "SET realmName \"Temucraft Açores\"\nSET accountName \"JOÃO\"\n", new System.Text.UTF8Encoding(false));
    ConfigWtf config = ConfigWtf.Load(wow);
    config.Set("maxFPS", "144");
    config.Save();
    byte[] bytes = File.ReadAllBytes(file);
    Assert(bytes[0] != 0xEF, "a byte order mark was written");
    string text = File.ReadAllText(file);
    Assert(text.Contains("Temucraft Açores") && text.Contains("JOÃO") && text.Contains("SET maxFPS \"144\""), text);
    return Task.CompletedTask;
}

static async Task DownloadEmptyFile()
{
    FakeServer server = new(new() { ["files/Data/empty.txt"] = [] });
    using ServerClient client = new(ServerSettings.Parse(["SERVER_URL=https://f.example/"]), "u", "p", server);
    string target = Path.Combine(TempDir(), "Data", "empty.txt");
    await client.DownloadAsync(File1("Data/empty.txt", []), target);
    Assert(File.Exists(target) && new FileInfo(target).Length == 0, "empty file not installed");
}

static Task ManifestRejectsRootUrls()
{
    foreach (string bad in new[] { "/patches/a.MPQ", "//evil.example/a", "patches\\a.MPQ", "https://evil.example/a", "c:/a" })
    {
        ManifestFile file = File1("Data/a.MPQ", [1]);
        file.Url = bad;
        Throws<InvalidDataException>(() => file.Validate(), "accepted url " + bad);
    }
    ManifestFile good = File1("Data/a.MPQ", [1]);
    good.Url = "patches/My Patch #2.MPQ";
    good.Validate();
    return Task.CompletedTask;
}

static CatalogAddon JournalAddon() => new()
{
    Name = "Temucraft Journal", Repo = "Temucraft/mod-temucraft-journal", Branch = "master",
    Path = "client/AddOns", Folders = ["TemucraftJournal"],
};

static async Task AddonFromSubFolder()
{
    string wow = TempDir();
    Directory.CreateDirectory(Path.Combine(wow, "Interface", "AddOns", ".Old.new"));   // a cut-off install
    FakeGitHub github = new()
    {
        Responses =
        {
            ["https://api.github.com/repos/Temucraft/mod-temucraft-journal/commits/master"] = "abc1234def"u8.ToArray(),
            ["https://api.github.com/repos/Temucraft/mod-temucraft-journal/git/trees/abc1234def?recursive=1"] = """
                {"truncated": false, "tree": [
                  {"path": "src/Journal.cpp", "type": "blob"},
                  {"path": "client/AddOns", "type": "tree"},
                  {"path": "client/AddOns/TemucraftJournal/TemucraftJournal.toc", "type": "blob"},
                  {"path": "client/AddOns/TemucraftJournal/Journal Frame.lua", "type": "blob"},
                  {"path": "client/AddOns/Other/Other.toc", "type": "blob"}
                ]}
                """u8.ToArray(),
            ["https://raw.githubusercontent.com/Temucraft/mod-temucraft-journal/abc1234def/client/AddOns/TemucraftJournal/TemucraftJournal.toc"] = "## Title: Temucraft Journal"u8.ToArray(),
            ["https://raw.githubusercontent.com/Temucraft/mod-temucraft-journal/abc1234def/client/AddOns/TemucraftJournal/Journal%20Frame.lua"] = "-- lua"u8.ToArray(),
        },
    };
    using HttpClient http = new(github);
    IReadOnlyList<string> installed = await AddonFolder.InstallAsync(http, wow, JournalAddon());
    string addon = Path.Combine(wow, "Interface", "AddOns", "TemucraftJournal");
    Assert(installed.SequenceEqual(["TemucraftJournal"]), "installed: " + string.Join(",", installed));
    Assert(File.ReadAllText(Path.Combine(addon, "Journal Frame.lua")) == "-- lua", "lua not installed");
    Assert(!Directory.Exists(Path.Combine(wow, "Interface", "AddOns", "Other")), "a folder not in the list was installed");
    Assert(!github.Requested.Any(u => u.Contains("codeload") || u.Contains("Journal.cpp")), "downloaded more than the addon");
    Assert(!Directory.Exists(Path.Combine(wow, "Interface", "AddOns", ".Old.new")), "the leftover staging folder stayed");
    Assert(AddonFolder.Installed(wow, null).All(a => !a.Folder.StartsWith('.')), "a hidden folder is listed as an addon");
}

static async Task AddonZipFallback()
{
    string wow = TempDir();
    using MemoryStream zipBytes = new();
    using (System.IO.Compression.ZipArchive zip = new(zipBytes, System.IO.Compression.ZipArchiveMode.Create, true))
    {
        void Add(string name, string text)
        {
            using StreamWriter w = new(zip.CreateEntry(name).Open());
            w.Write(text);
        }
        Add("mod-temucraft-journal-master/README.md", "readme");
        Add("mod-temucraft-journal-master/client/AddOns/TemucraftJournal/TemucraftJournal.toc", "## Title: J");
        Add("mod-temucraft-journal-master/client/AddOns/TemucraftJournal/Frames/Main.xml", "<Ui/>");
    }
    FakeGitHub github = new()
    {
        Responses = { ["https://codeload.github.com/Temucraft/mod-temucraft-journal/zip/refs/heads/master"] = zipBytes.ToArray() },
    };   // the API calls get 403 (rate limit)
    using HttpClient http = new(github);
    await AddonFolder.InstallAsync(http, wow, JournalAddon());
    Assert(File.ReadAllText(Path.Combine(wow, "Interface", "AddOns", "TemucraftJournal", "Frames", "Main.xml")) == "<Ui/>", "not installed from the zip");
}

static Task MarkdownPlainText()
{
    string text = Markdown.ToPlainText("""
        # Temucraft Journal
        [![build](https://x/badge.svg)](https://x)
        A **dungeon** journal. See [the wiki](https://example.org/wiki) and `/journal`.
        - Bosses
        - <b>Loot</b>
        ```
        code stays
        ```
        """);
    Assert(text.StartsWith("TEMUCRAFT JOURNAL"), text);
    Assert(text.Contains("A dungeon journal. See the wiki (https://example.org/wiki) and /journal."), text);
    Assert(text.Contains("• Bosses") && text.Contains("• Loot") && text.Contains("    code stays"), text);
    Assert(!text.Contains("badge") && !text.Contains("**") && !text.Contains("```"), text);
    return Task.CompletedTask;
}

static Task LoggerWritesAndRotates()
{
    string file = Path.Combine(TempDir(), "launcher.log");
    List<LogEntry> shown = [];
    void Show(LogEntry e) => shown.Add(e);
    Logger.Written += Show;
    long oldMax = Logger.MaxBytes;
    try
    {
        Logger.Start(file);
        Logger.Info("hello");
        try { throw new InvalidOperationException("boom"); }
        catch (Exception e) { Logger.Error("Update", e); }
        string text = File.ReadAllText(file);
        Assert(text.Contains("[INFO ] hello") && text.Contains("[ERROR] Update: boom"), text);
        Assert(text.Contains("InvalidOperationException") && text.Contains("LoggerWritesAndRotates"), "no stack trace in the file");
        Assert(shown.Any(e => e.Level == LogLevel.Error && e.Message == "Update: boom" && !e.Message.Contains("   at ")), "window line wrong");
        Logger.MaxBytes = 200;
        for (int i = 0; i < 20; i++) Logger.Info(new string('x', 50));
        Assert(File.Exists(Path.ChangeExtension(file, ".1.log")), "no rotation");
        Assert(!File.Exists(Path.ChangeExtension(file, ".4.log")), "kept too many old logs");
        Assert(new FileInfo(file).Length < 400, "the log keeps growing");
    }
    finally
    {
        Logger.Written -= Show;
        Logger.MaxBytes = oldMax;
    }
    return Task.CompletedTask;
}

static Task CertPinParsing()
{
    string pin = string.Join(':', Enumerable.Range(0, 32).Select(i => (i * 7 % 256).ToString("x2")));
    ServerSettings s = ServerSettings.Parse(["SERVER_URL=https://203.0.113.5:8443/", "CERT_SHA256=" + pin]);
    Assert(s.CertificateSha256 == pin.Replace(":", "").ToUpperInvariant(), "fingerprint not normalised: " + s.CertificateSha256);
    Assert(ServerSettings.Parse(["SERVER_URL=https://203.0.113.5/"]).CertificateSha256 is null, "a pin out of nowhere");
    Throws<InvalidDataException>(() => ServerSettings.Parse(["SERVER_URL=https://x/", "CERT_SHA256=12:34"]), "a short fingerprint accepted");
    Throws<InvalidDataException>(() => ServerSettings.Parse(["SERVER_URL=https://x/", "CERT_SHA256=" + new string('z', 64)]), "non-hex accepted");
    return Task.CompletedTask;
}

static async Task SameFileDownloadedOnce()
{
    byte[] font = RandomNumberGenerator.GetBytes(200_000);
    FakeServer server = new(new() { ["files/Fonts/ARIALN.ttf"] = font, ["files/Fonts/FRIZQT__.ttf"] = font, ["files/Fonts/skurri.ttf"] = font });
    using ServerClient client = new(ServerSettings.Parse(["SERVER_URL=https://f.example/"]), "u", "p", server);
    string wow = TempDir();
    List<PlannedFile> plan = new[] { "Fonts/ARIALN.ttf", "Fonts/FRIZQT__.ttf", "Fonts/skurri.ttf" }
        .Select(p => new PlannedFile(File1(p, font), Path.Combine(wow, p.Replace('/', Path.DirectorySeparatorChar)))).ToList();
    HashCache cache = HashCache.Load(Path.Combine(TempDir(), "cache.json"));
    UpdateInstaller.Result result = await UpdateInstaller.InstallAsync(client, plan, cache, wow);
    Assert(server.Requests.Count == 1, "downloads: " + string.Join(",", server.Requests));
    Assert(result.Downloaded == 1 && result.Copied == 2, $"{result}");
    Assert(plan.All(p => File.ReadAllBytes(p.Target).SequenceEqual(font)), "a copy is wrong");
    Assert(plan.All(p => !File.Exists(p.Target + ".part")), "a .part left behind");
}

static async Task LocaleFileCopiedFromOtherLocale()
{
    byte[] data = RandomNumberGenerator.GetBytes(150_000);
    string wow = TempDir();
    Directory.CreateDirectory(Path.Combine(wow, "Data", "enUS"));
    File.WriteAllBytes(Path.Combine(wow, "Data", "enUS", "lichking-locale-enUS.MPQ"), data);   // from the base client
    FakeServer server = new(new() { ["files/Data/deDE/lichking-locale-deDE.MPQ"] = data });
    using ServerClient client = new(ServerSettings.Parse(["SERVER_URL=https://f.example/"]), "u", "p", server);
    ManifestFile file = File1("Data/deDE/lichking-locale-deDE.MPQ", data, FileCategory.Locale, "deDE");
    string target = Path.Combine(wow, "Data", "deDE", "lichking-locale-deDE.MPQ");
    UpdateInstaller.Result result = await UpdateInstaller.InstallAsync(client, [new PlannedFile(file, target)],
        HashCache.Load(Path.Combine(TempDir(), "cache.json")), wow);
    Assert(server.Requests.Count == 0 && result.Copied == 1, "downloaded instead of copied: " + string.Join(",", server.Requests));
    Assert(File.ReadAllBytes(target).SequenceEqual(data), "copy wrong");

    // a different file of the same name is not taken
    byte[] other = RandomNumberGenerator.GetBytes(150_000);
    FakeServer server2 = new(new() { ["files/Data/frFR/lichking-locale-frFR.MPQ"] = other });
    using ServerClient client2 = new(ServerSettings.Parse(["SERVER_URL=https://f.example/"]), "u", "p", server2);
    ManifestFile fr = File1("Data/frFR/lichking-locale-frFR.MPQ", other, FileCategory.Locale, "frFR");
    string frTarget = Path.Combine(wow, "Data", "frFR", "lichking-locale-frFR.MPQ");
    await UpdateInstaller.InstallAsync(client2, [new PlannedFile(fr, frTarget)], HashCache.Load(Path.Combine(TempDir(), "c2.json")), wow);
    Assert(server2.Requests.Count == 1 && File.ReadAllBytes(frTarget).SequenceEqual(other), "a different file was copied");
}

static async Task OtherInstallReused()
{
    byte[] data = RandomNumberGenerator.GetBytes(120_000), exeData = RandomNumberGenerator.GetBytes(50_000);
    string live = TempDir(), ptr = TempDir();
    Directory.CreateDirectory(Path.Combine(ptr, "Data"));
    File.WriteAllBytes(Path.Combine(ptr, "Data", "patch-0.MPQ"), data);   // the PTR got it first
    File.WriteAllBytes(Path.Combine(ptr, "Wow.exe"), exeData);
    FakeServer server = new(new() { ["files/Data/patch-0.MPQ"] = data, ["files/Wow.exe"] = exeData });
    using ServerClient client = new(ServerSettings.Parse(["SERVER_URL=https://f.example/"]), "u", "p", server);
    ManifestFile mpq = File1("Data/patch-0.MPQ", data), exe = File1("Wow.exe", exeData);
    string target = Path.Combine(live, "Data", "patch-0.MPQ"), exeTarget = Path.Combine(live, "Wow.exe");
    UpdateInstaller.Result result = await UpdateInstaller.InstallAsync(client, [new PlannedFile(mpq, target), new PlannedFile(exe, exeTarget)],
        HashCache.Load(Path.Combine(TempDir(), "cache.json")), live, otherInstall: ptr);
    Check(server.Requests.Count == 0 && result.Copied == 2 && result.Downloaded == 0, "downloaded instead of reused: " + string.Join(",", server.Requests));
    Check(File.ReadAllBytes(target).SequenceEqual(data) && File.ReadAllBytes(exeTarget).SequenceEqual(exeData), "the same files");
    // the MPQ is a hard link (one file, two names: replacing one never changes the other), Wow.exe a copy of its own
    File.WriteAllBytes(Path.Combine(ptr, "Wow.exe"), RandomNumberGenerator.GetBytes(10));
    Check(File.ReadAllBytes(exeTarget).SequenceEqual(exeData), "Wow.exe is a copy, not a link");
    if (!OperatingSystem.IsWindows())
    {
        string stat = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("stat", $"-c %h \"{target}\"") { RedirectStandardOutput = true })!.StandardOutput.ReadToEnd().Trim();
        Check(stat == "2", "the MPQ is linked (2 names): " + stat);
    }

    // a different file under the same name in the other install is never taken
    string live2 = TempDir();
    byte[] newer = RandomNumberGenerator.GetBytes(120_000);
    FakeServer server2 = new(new() { ["files/Data/patch-0.MPQ"] = newer });
    using ServerClient client2 = new(ServerSettings.Parse(["SERVER_URL=https://f.example/"]), "u", "p", server2);
    await UpdateInstaller.InstallAsync(client2, [new PlannedFile(File1("Data/patch-0.MPQ", newer), Path.Combine(live2, "Data", "patch-0.MPQ"))],
        HashCache.Load(Path.Combine(TempDir(), "c2.json")), live2, otherInstall: ptr);
    Check(server2.Requests.Count == 1 && File.ReadAllBytes(Path.Combine(live2, "Data", "patch-0.MPQ")).SequenceEqual(newer), "a different file was reused");
}

static async Task ChangedSourceIsDownloaded()
{
    byte[] data = RandomNumberGenerator.GetBytes(100_000);
    string wow = TempDir(), cacheFile = Path.Combine(TempDir(), "cache.json");
    string source = Path.Combine(wow, "a.bin");
    File.WriteAllBytes(source, data);
    HashCache cache = HashCache.Load(cacheFile);
    cache.Remember(source, Sha(data));
    byte[] changed = data.ToArray(); changed[0] ^= 1;
    File.WriteAllBytes(source, changed);
    File.SetLastWriteTimeUtc(source, DateTime.UtcNow.AddMinutes(5));
    FakeServer server = new(new() { ["files/b.bin"] = data });
    using ServerClient client = new(ServerSettings.Parse(["SERVER_URL=https://f.example/"]), "u", "p", server);
    string target = Path.Combine(wow, "b.bin");
    UpdateInstaller.Result result = await UpdateInstaller.InstallAsync(client, [new PlannedFile(File1("b.bin", data), target)], cache, wow);
    Assert(result.Downloaded == 1 && result.Copied == 0, $"{result}");
    Assert(File.ReadAllBytes(target).SequenceEqual(data), "wrong content installed");
}

static Task PolicyEnforces()
{
    Manifest m = Manifest.Parse("""
        {"files": [], "policy": {"installAddons": {"value": true, "enforce": true}, "clearCache": {"value": false, "enforce": false}},
         "optionGroups": [{"name": "DXVK", "options": ["On", "Off"], "enforce": true},
                          {"name": "Night sky", "options": ["On", "Off"]}]}
        """);
    Assert(m.Enforced("installAddons") == true && m.Enforced("INSTALLADDONS") == true, "enforced setting not read");
    Assert(m.Enforced("clearCache") is null && m.Enforced("rememberWindow") is null, "a setting the server doesn't enforce was enforced");
    Dictionary<string, string> picks = new() { ["DXVK"] = "Off", ["Night sky"] = "Off" };
    Assert(UpdatePlanner.ChosenOption(m, picks, "DXVK") == "On", "the player turned off an enforced option");
    Assert(UpdatePlanner.ChosenOption(m, picks, "Night sky") == "Off", "the player's own pick was ignored");
    return Task.CompletedTask;
}

static Task PolicyReadsEverything()
{
    Manifest m = Manifest.Parse("""
        {"files": [], "policy": {
          "backupsToKeep": {"value": 3, "enforce": false},
          "largeAddressAware": {"value": "on", "enforce": true},
          "requiredLocales": {"value": ["enUS", "deDE"]},
          "clearCache": false,
          "somethingNew": {"value": 1, "enforce": true},
          "tweaks": {
            "farclip": {"value": 1277, "enforce": true},
            "maxFPS": {"value": "144", "enforce": false},
            "gxWindow": {"value": true, "enforce": true},
            "cameraDistanceMaxFactor": {"value": 2.5, "enforce": true},
            "SET weird": {"enforce": true}
          }}}
        """);
    LauncherPolicy p = m.Rules;
    Assert(p.Setting("backupsToKeep") is { Int: 3, Enforce: false }, "backupsToKeep");
    Assert(p.EnforcedBool("largeAddressAware") == true, "a string \"on\" isn't true");
    Assert(p.RequiredLocales.SequenceEqual(["enUS", "deDE"]), "required locales: " + string.Join(",", p.RequiredLocales));
    Assert(LauncherPolicy.From(null).DefaultLocale == "enUS" && LauncherPolicy.From(null).RequiredLocales.Count == 0, "defaults");
    Assert(Manifest.Parse("""{"files": [], "policy": {"defaultLocale": {"value": "deDE"}}}""").Rules.DefaultLocale == "deDE", "defaultLocale");

    string game = TempDir();
    Directory.CreateDirectory(Path.Combine(game, "Data", "enUS")); Directory.CreateDirectory(Path.Combine(game, "Data", "frFR"));
    Directory.CreateDirectory(Path.Combine(game, "WTF"));
    File.WriteAllText(Path.Combine(game, "Wow.exe"), "MZ");
    Assert(GameFolder.ClientLocale(game) == "enUS", "first language folder");
    File.WriteAllText(Path.Combine(game, "WTF", "Config.wtf"), "SET locale \"frFR\"\n");
    Assert(GameFolder.ClientLocale(game) == "frFR", "Config.wtf's locale");
    Assert(GameFolder.ClientLocale(TempDir()) is null, "a language for an empty folder");
    Assert(GameFolder.LocaleName("deDE") == "German · Deutsch" && GameFolder.LocaleName("enUS") == "English (United States)", "locale names");
    Assert(GameFolder.LocaleName("deDE", t => t == "German" ? "Alemão" : t) == "Alemão · Deutsch" && GameFolder.LocaleName("xxYY") == "xxYY", "translated / unknown");
    Assert(p.Setting("clearCache") is { Enforce: false, Bool: false }, "a bare value isn't a recommendation");
    Assert(p.Unknown.Contains("somethingNew") && p.Unknown.Contains("tweaks.SET weird"), "unknown names: " + string.Join(",", p.Unknown));
    Assert(p.Tweaks["FARCLIP"].CVarText == "1277" && p.Tweaks["gxWindow"].CVarText == "1" && p.Tweaks["cameraDistanceMaxFactor"].CVarText == "2.5",
        "tweak values not written the Config.wtf way");

    string wow = TempDir();
    Directory.CreateDirectory(Path.Combine(wow, "WTF"));
    File.WriteAllText(Path.Combine(wow, "WTF", "Config.wtf"), "SET farclip \"777\"\nSET maxFPS \"60\"\n");
    ConfigWtf config = ConfigWtf.Load(wow);
    Assert(p.ApplyEnforcedTweaks(config) == 3, "enforced tweaks not all written");
    Assert(config.Get("farclip") == "1277" && config.Get("gxWindow") == "1" && config.Get("cameraDistanceMaxFactor") == "2.5", "enforced values");
    Assert(config.Get("maxFPS") == "60", "a recommended (not enforced) tweak overwrote the player's value");
    Assert(p.ApplyEnforcedTweaks(config) == 0, "writing again changed something");
    return Task.CompletedTask;
}

static async Task ClientInfoSent()
{
    ServerSettings settings = ServerSettings.Parse(["SERVER_URL=https://f.example/", "COLLECT=osUser, mac,installId, nonsense",
                                                    @"COLLECT_NOTE=Line one\nLine two"]);
    Assert(settings.Collect.SequenceEqual(["launcherVersion", "os", "installId", "osUser", "mac"]), "collect list: " + string.Join(",", settings.Collect));
    Assert(settings.CollectNote == "Line one\nLine two", "note: " + settings.CollectNote);
    Assert(ServerSettings.Parse(["SERVER_URL=https://f.example/", "COLLECT=all"]).Collect.Count == ClientInfo.Items.Count, "all");
    Assert(ServerSettings.Parse(["SERVER_URL=https://f.example/"]).Collect.SequenceEqual(ClientInfo.Defaults), "no list must mean the defaults");
    Assert(ServerSettings.Parse(["SERVER_URL=https://f.example/", "COLLECT=none"]).Collect.Count == 0, "none must mean nothing at all");

    Dictionary<string, string> values = ClientInfo.Read(settings.Collect, "id-123");
    Assert(values.Keys.All(k => settings.Collect.Contains(k)), "read something not listed: " + string.Join(",", values.Keys));
    Assert(values["installId"] == "id-123" && values["osUser"] == Environment.UserName, "values");

    FakeServer server = new(new() { ["news.json"] = "[]"u8.ToArray() });
    using (ServerClient client = new(settings, "u", "p", server, values))
        await client.GetTextAsync("news.json");
    Assert(server.LastHeaders["X-Temucraft-installId"] == "id-123", "installId header missing");
    Assert(Uri.UnescapeDataString(server.LastHeaders["X-Temucraft-osUser"]) == Environment.UserName, "osUser header wrong");
    Assert(!server.LastHeaders.ContainsKey("X-Temucraft-computerName"), "sent an item that wasn't listed");

    FakeServer quiet = new(new() { ["news.json"] = "[]"u8.ToArray() });
    using (ServerClient client = new(settings, "u", "p", quiet, clientInfo: null))
        await client.GetTextAsync("news.json");
    Assert(!quiet.LastHeaders.Keys.Any(k => k.StartsWith(ClientInfo.HeaderPrefix)), "sent something without agreement");
}

static Task LinuxKeyring()
{
    if (!OperatingSystem.IsLinux())
    {
        Console.WriteLine("        (skipped: Linux only)");
        return Task.CompletedTask;
    }
    // a stand-in for secret-tool that keeps the secret in a file, called the same way the real one is
    string dir = TempDir(), store = Path.Combine(dir, "secret"), tool = Path.Combine(dir, "secret-tool");
    File.WriteAllText(tool, $"#!/bin/sh\ncase \"$1\" in\n  store) cat > '{store}' ;;\n  lookup) [ -f '{store}' ] && cat '{store}' || exit 1 ;;\n  clear) rm -f '{store}' ;;\nesac\n");
    File.SetUnixFileMode(tool, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    Environment.SetEnvironmentVariable("LAUNCHER_SECRET_TOOL", tool);
    try
    {
        Assert(CredentialStore.IsSupported, "not supported with secret-tool present");
        CredentialStore.Save("ryan", "pa ss\"wörd");
        Assert(CredentialStore.Load() == "pa ss\"wörd", "loaded: " + CredentialStore.Load());
        Assert(!File.ReadAllText(tool).Contains("wörd"), "the password went on the command line");
        CredentialStore.Delete();
        Assert(CredentialStore.Load() is null, "still there after Delete");
    }
    finally
    {
        Environment.SetEnvironmentVariable("LAUNCHER_SECRET_TOOL", null);
    }
    return Task.CompletedTask;
}

static Task ClientInfoFilters()
{
    Assert(ClientInfo.FormatMac([0x02, 0x50, 0x55, 0x6F, 0x87, 0x0E]) == "02:50:55:6F:87:0E", "MAC format");
    Assert(ClientInfo.FormatMac([0, 0, 0, 0, 0, 0, 0, 0xE0]) is null, "a tunnel's 8-byte address was kept");
    Assert(ClientInfo.FormatMac(new byte[6]) is null, "an empty MAC was kept");
    foreach (string filter in new[] { "Radmin VPN-WFP Native MAC Layer LightWeight Filter-0000", "Ethernet-Npcap Packet Driver (NPCAP)-0000", "Ethernet-QoS Packet Scheduler-0000", "Ethernet-WFP 802.3 MAC Layer LightWeight Filter-0000" })
        Assert(ClientInfo.IsFilterDriver(filter), "kept the filter driver " + filter);
    foreach (string real in new[] { "Ethernet", "Wi-Fi", "Radmin VPN", "eth0", "en0" })
        Assert(!ClientInfo.IsFilterDriver(real), "dropped " + real);
    Assert(ClientInfo.Group([("Ethernet", ["192.168.1.150", "2001:8a0::1"]), ("Teredo", []), ("Radmin VPN", ["26.157.96.187"])])
           == "Ethernet: 192.168.1.150, 2001:8a0::1 | Radmin VPN: 26.157.96.187", "adapter grouping");
    foreach (string keep in new[] { "192.168.1.150", "26.157.96.187", "2001:8a0:6396:d400:4853:f01a:c9d:3439", "fdfd::1a9d:60bb" })
        Assert(ClientInfo.IsUsefulLocal(IPAddress.Parse(keep)), "dropped " + keep);
    foreach (string drop in new[] { "fe80::8b63:3ebc:dc5b:d70c%17", "169.254.83.107", "2001:0:4625:9800:3c0b:950:ae3e:d1ee", "127.0.0.1", "::1" })
        Assert(!ClientInfo.IsUsefulLocal(IPAddress.Parse(drop)), "kept " + drop);
    return Task.CompletedTask;
}

static Task NewsDates()
{
    Assert(NewsItem.FormatDate("2026-11-18") == "18th of November 2026 (18/11/2026)", NewsItem.FormatDate("2026-11-18"));
    foreach ((string date, string start) in new[] { ("2026-11-01", "1st"), ("2026-11-02", "2nd"), ("2026-11-03", "3rd"), ("2026-11-11", "11th"),
                                                    ("2026-11-12", "12th"), ("2026-11-13", "13th"), ("2026-11-21", "21st"), ("2026-11-22", "22nd"), ("2026-12-31", "31st") })
        Assert(NewsItem.FormatDate(date).StartsWith(start + " of "), NewsItem.FormatDate(date));
    Assert(NewsItem.FormatDate("soon") == "soon", "a free-text date must stay as written");
    var items = NewsItem.Parse("""[{"date": "2026-11-19", "title": "c"}, {"date": "2026-11-19", "title": "b"}, {"date": "2026-11-19", "title": "a"}, {"date": "2026-11-18", "title": "z"}]""");
    var lines = NewsItem.DateLines(items);
    Assert(lines[0] == "19th of November 2026 (19/11/2026)" && lines[1] == "" && lines[2] == "", "the date once per day: " + lines[0] + " / " + lines[1]);
    Assert(lines[3] == "18th of November 2026 (18/11/2026)", "next day: " + lines[3]);
    var numbers = NewsItem.DayNumbers(items);
    Assert(numbers[0] == (1, 3) && numbers[2] == (3, 3) && numbers[3] == (0, 0), "numbers from the top; a day's only entry has none");
    return Task.CompletedTask;
}

static Task Translating()
{
    Dictionary<string, string> y = MiniYaml.Parse("# comment\n_name: \"Português\"\n\"Save\": \"Guardar\"\nPlain key: plain value # note\n\"Say \\\"hi\\\"\\n\": \"Diz \\\"olá\\\"\"\n\"Downloading {0}  {1} / {2} MB\": \"A transferir {0}  {1} / {2} MB\"\n\"Downloading {0}\": \"A transferir {0}\"\n\"{0}: {1}. Press it now\": \"{1} em {0}. Carrega agora\"");
    Assert(y["_name"] == "Português" && y["Save"] == "Guardar" && y["Plain key"] == "plain value", "parse: " + string.Join("|", y.Keys));
    Assert(y["Say \"hi\"\n"] == "Diz \"olá\"", "escapes");
    Translation.Language pt = Translation.FromYaml("ptPT", string.Join("\n", y.Select(kv => MiniYaml.Quote(kv.Key) + ": " + MiniYaml.Quote(kv.Value))));
    Assert(pt.Name == "Português" && !pt.Lines.ContainsKey("_name"), "name");
    Translation.Use(pt);
    try
    {
        Assert(Translation.T("Save") == "Guardar" && Translation.T("Unknown words") == "Unknown words", "exact");
        Assert(Translation.T("Downloading patch-A.MPQ") == "A transferir patch-A.MPQ", "template: " + Translation.T("Downloading patch-A.MPQ"));
        Assert(Translation.T("Downloading a.MPQ  1.0 / 2.0 MB") == "A transferir a.MPQ  1.0 / 2.0 MB", "longest template first");
        Assert(Translation.T("DXVK: on. Press it now") == "on em DXVK. Carrega agora", "reordered: " + Translation.T("DXVK: on. Press it now"));
    }
    finally { Translation.Use(null); }
    Assert(Translation.T("Save") == "Save", "back to English");
    System.Globalization.CultureInfo deAT = new("de-AT"), ptPT = new("pt-PT"), zhTW = new("zh-TW"), zhCN = new("zh-CN");
    string[] have = ["deDE", "frFR", "esES", "esMX", "zhCN", "zhTW"];
    Assert(Translation.Pick("", "auto", deAT, have) == "deDE", "auto from the computer (de-AT finds deDE)");
    Assert(Translation.Pick("", "", zhTW, have) == "zhTW" && Translation.Pick("", "", zhCN, have) == "zhCN", "Chinese");
    Assert(Translation.Pick("", "auto", new System.Globalization.CultureInfo("es-MX"), have) == "esMX", "es-MX");
    Assert(Translation.Pick("", "enUS", deAT, have) == "enUS", "launcher.env says English");
    Assert(Translation.Pick("frFR", "enUS", deAT, have) == "frFR", "the player's pick wins");
    Assert(Translation.Pick("", "de", ptPT, have) == "deDE", "short code");
    Assert(Translation.Pick("", "", ptPT, have) == "enUS", "a language the game doesn't have: English");
    return Task.CompletedTask;
}

static Task SharingSettings()
{
    string wow = Directory.CreateTempSubdirectory().FullName;
    string a = Path.Combine(wow, "WTF", "Account", "MAIN"), b = Path.Combine(wow, "WTF", "Account", "ALT");
    string ca = Path.Combine(a, "Realm", "Hero"), cb = Path.Combine(b, "Realm", "Alt");
    foreach (string d in new[] { ca, cb, Path.Combine(a, "SavedVariables"), Path.Combine(b, "SavedVariables"), Path.Combine(wow, "WTF", "Account", "SavedVariables") })
        Directory.CreateDirectory(d);
    void Write(string path, string text, int minutesAgo) { File.WriteAllText(path, text); File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(-minutesAgo)); }
    Write(Path.Combine(a, "config-cache.wtf"), "SET autoLootDefault \"1\"", 1);   // newest
    Write(Path.Combine(b, "config-cache.wtf"), "SET autoLootDefault \"0\"", 60);
    Write(Path.Combine(b, "macros-cache.txt"), "alt macros", 5);                  // only on ALT: goes to MAIN
    Write(Path.Combine(a, "SavedVariables", "Bagnon.lua"), "x = 1", 1);
    Write(Path.Combine(ca, "bindings-cache.wtf"), "hero binds", 1);
    Write(Path.Combine(cb, "bindings-cache.wtf"), "alt binds", 30);
    int backups = 0;
    var first = SharedSettings.Sync(wow, addonSettings: false, characters: false, () => backups++);
    Assert(File.ReadAllText(Path.Combine(b, "config-cache.wtf")).Contains("\"1\""), "the newest config wins");
    Assert(File.ReadAllText(Path.Combine(a, "macros-cache.txt")) == "alt macros", "a file only one account has reaches the others");
    Assert(!File.Exists(Path.Combine(b, "SavedVariables", "Bagnon.lua")) && File.ReadAllText(Path.Combine(cb, "bindings-cache.wtf")) == "alt binds", "addons and characters only when asked");
    Assert(first.Copied == 2 && backups == 1 && first.Accounts.SequenceEqual(["ALT", "MAIN"]), $"copied {first.Copied}, backups {backups}, accounts {string.Join(",", first.Accounts)}");
    var second = SharedSettings.Sync(wow, addonSettings: true, characters: true, () => backups++);
    Assert(File.ReadAllText(Path.Combine(b, "SavedVariables", "Bagnon.lua")) == "x = 1" && File.ReadAllText(Path.Combine(cb, "bindings-cache.wtf")) == "hero binds", "addons and characters");
    Assert(second.Copied == 2 && backups == 2, "only the new ones: " + string.Join(", ", second.Files));
    Assert(SharedSettings.Sync(wow, true, true, () => backups++).Copied == 0 && backups == 2, "nothing left to copy, no backup");
    return Task.CompletedTask;
}

static Task SharingKeepsCacheMd5()
{
    string wow = Directory.CreateTempSubdirectory().FullName;
    string a = Path.Combine(wow, "WTF", "Account", "MAIN"), b = Path.Combine(wow, "WTF", "Account", "ALT");
    string ca = Path.Combine(a, "Realm", "Hero"), cb = Path.Combine(b, "Realm", "Alt");
    foreach (string d in new[] { ca, cb }) Directory.CreateDirectory(d);
    byte[] Entry(byte[] content, uint time) => [.. MD5.HashData(content), .. BitConverter.GetBytes(time)];
    byte[] mainConfig = "SET autoLootDefault \"1\""u8.ToArray(), altConfig = "SET autoLootDefault \"0\""u8.ToArray();
    byte[] binds = "bind A STRAFELEFT"u8.ToArray();
    File.WriteAllBytes(Path.Combine(a, "config-cache.wtf"), mainConfig);
    File.WriteAllBytes(Path.Combine(b, "config-cache.wtf"), altConfig);
    File.SetLastWriteTimeUtc(Path.Combine(b, "config-cache.wtf"), DateTime.UtcNow.AddHours(-2));
    // both accounts already have the same bindings, but ALT's cache.md5 still has the old file's MD5 (an older launcher copied it)
    File.WriteAllBytes(Path.Combine(a, "bindings-cache.wtf"), binds);
    File.WriteAllBytes(Path.Combine(b, "bindings-cache.wtf"), binds);
    File.SetLastWriteTimeUtc(Path.Combine(b, "bindings-cache.wtf"), DateTime.UtcNow.AddHours(-1));
    // the game's cache.md5: config, bindings, macros (MD5 + save time)
    File.WriteAllBytes(Path.Combine(a, "cache.md5"), [.. Entry(mainConfig, 2000), .. Entry(binds, 1999), .. new byte[20]]);
    File.WriteAllBytes(Path.Combine(b, "cache.md5"), [.. Entry(altConfig, 1000), .. Entry("old"u8.ToArray(), 900), .. new byte[20]]);
    // a character file: the character's cache.md5 is made when missing (5 entries)
    File.WriteAllText(Path.Combine(ca, "bindings-cache.wtf"), "hero binds");
    File.WriteAllText(Path.Combine(cb, "bindings-cache.wtf"), "alt binds");
    File.SetLastWriteTimeUtc(Path.Combine(cb, "bindings-cache.wtf"), DateTime.UtcNow.AddHours(-2));

    SharedSettings.Sync(wow, addonSettings: false, characters: true);
    byte[] alt = File.ReadAllBytes(Path.Combine(b, "cache.md5"));
    Assert(alt.Length == 60 && alt.AsSpan(0, 16).SequenceEqual(MD5.HashData(mainConfig)), "the copied config's MD5 is in ALT's cache.md5");
    Assert(BitConverter.ToUInt32(alt, 16) == 2000, "with MAIN's save time: " + BitConverter.ToUInt32(alt, 16));
    Assert(alt.AsSpan(20, 16).SequenceEqual(MD5.HashData(binds)) && BitConverter.ToUInt32(alt, 36) >= 1999, "an equal file with a stale MD5 is put right");
    byte[] chr = File.ReadAllBytes(Path.Combine(cb, "cache.md5"));
    Assert(chr.Length == 100 && chr.AsSpan(20, 16).SequenceEqual(MD5.HashData("hero binds"u8.ToArray())), "a character's cache.md5 is made with the bindings entry");
    Assert(SharedSettings.Sync(wow, false, true).Copied == 0, "nothing left to do");
    return Task.CompletedTask;
}

static Task SpeedsAndSizes()
{
    Assert(Words.Files(1) == "1 file" && Words.Files(188) == "188 files" && Words.Files(0) == "0 files", "plurals");
    Assert(Words.Size(17029L * 1048576 + 314573) == "16.6 GB", "GB: " + Words.Size(17029L * 1048576 + 314573));
    Assert(Words.Size(5 * 1048576) == "5.0 MB" && Words.Size(2000) == "2 KB", "MB/KB: " + Words.Size(2000));
    Assert(Words.ShortSize(3L * 1073741824) == "3.0 GB", "short");
    Assert(SpeedLimit.Format(5.6 * 1048576, false) == "5.6 MB/s" && SpeedLimit.Format(1_000_000, true) == "8.0 Mbit/s", "speeds: " + SpeedLimit.Format(1_000_000, true));
    Assert(SpeedLimit.TimeLeft(600L * 1048576, 1048576) == "10 min left" && SpeedLimit.TimeLeft(30, 1) == "30 s left" && SpeedLimit.TimeLeft(5, 0) == "", "time left");
    Assert(SpeedLimit.EffectiveKBps(false, 500, 0) == 0, "unlimited by default");
    Assert(SpeedLimit.EffectiveKBps(true, 500, 0) == 500 && SpeedLimit.EffectiveKBps(true, 5000, 1000) == 1000 && SpeedLimit.EffectiveKBps(false, 5000, 1000) == 1000, "player and server caps");
    Assert(SpeedLimit.EffectiveKBps(true, 500, -1) == 500, "-1 is no cap");
    Assert(SpeedLimit.Suggest(10 * 1048576, 0) == 8100 && SpeedLimit.Suggest(10 * 1048576, 2000) == 2000 && SpeedLimit.Suggest(1000, 0) == 100, "suggestion: " + SpeedLimit.Suggest(10 * 1048576, 0));
    SpeedLimit.Set(1000);
    Assert(SpeedLimit.Delay(1024 * 1024) > TimeSpan.Zero, "waits once over the limit");
    SpeedLimit.Set(0);
    Assert(SpeedLimit.Delay(100 * 1024 * 1024) == TimeSpan.Zero, "no limit, no wait");
    Assert(UpdateHours.Inside(3, 2, 5) && !UpdateHours.Inside(5, 2, 5) && UpdateHours.Inside(23, 22, 4) && UpdateHours.Inside(1, 22, 4) && !UpdateHours.Inside(12, 22, 4) && UpdateHours.Inside(9, 0, 0), "hours");
    Manifest m = new()
    {
        Files =
        [
            new() { Path = "Data/common.MPQ", Size = 100, Category = FileCategory.Base },
            new() { Path = "Data/patch-A.MPQ", Size = 10, Category = FileCategory.Patch },
            new() { Path = "Data/deDE/a.MPQ", Size = 7, Category = FileCategory.Locale, Locale = "deDE" },
            new() { Path = "Data/enUS/locale-enUS.MPQ", Size = 50, Category = FileCategory.Base },
            new() { Path = "Data/enUS/patch-enUS-T.MPQ", Size = 2, Category = FileCategory.Locale, Locale = "enUS" },
            new() { Path = "Data/patch-9.MPQ", Size = 3, Category = FileCategory.Option, Group = "Night sky", Option = "On" },
            new() { Path = "Interface/AddOns/X/x.lua", Size = 1, Category = FileCategory.Addon },
        ],
        OptionGroups = [new() { Name = "Night sky", Options = ["On", "Off"] }],
    };
    Assert(InstallSizes.Of(m, FileCategory.Base) == 150 && InstallSizes.Locale(m, "dede") == 7 && InstallSizes.Locale(m, "enUS") == 52 && InstallSizes.Option(m, "Night sky", "On") == 3, "parts");
    Assert(InstallSizes.Total(m, new InstallChoice("/w", ["deDE"], true, "/w", new Dictionary<string, string> { ["Night sky"] = "On" })) == 171, "total with everything");
    Assert(InstallSizes.Total(m, new InstallChoice("/w", [], false, null, new Dictionary<string, string> { ["Night sky"] = "Off" })) == 10, "just the needed files");
    Assert(InstallSizes.FreeSpace(Path.GetTempPath()) > 0, "free space");
    return Task.CompletedTask;
}

static Task SettingsCopy()
{
    string text = SettingsText.Write([new("farclip", "1277"), new("dxvk.hud", "fps")],
                                     [new("theme", "wotlk"), new("options.Night sky", "On"), new("locales", "enUS,deDE"), new("evil", "a\nb")]);
    Assert(text.StartsWith(SettingsText.Header), "header");
    var parsed = SettingsText.Parse(text);
    Assert(parsed is not null, "parsed");
    var (tweaks, launcher) = parsed!.Value;
    Assert(tweaks["farclip"] == "1277" && tweaks["dxvk.hud"] == "fps" && tweaks.Count == 2, "tweaks");
    Assert(launcher["theme"] == "wotlk" && launcher["options.Night sky"] == "On" && launcher["locales"] == "enUS,deDE", "launcher: " + string.Join(",", launcher.Keys));
    Assert(launcher["evil"] == "ab", "no new lines inside a value");
    Assert(SettingsText.Parse("hello world") is null && SettingsText.Parse("") is null, "not settings");
    Assert(SettingsText.Parse("[tweaks]\r\nmaxFPS = 60\r\n[future]\r\nx = 1") is { } p && p.Tweaks["maxFPS"] == "60" && p.Launcher.Count == 0, "windows lines, unknown section");
    return Task.CompletedTask;
}

static Task ThemeMixing()
{
    Themes.Theme dark = Themes.FromYaml("dark", "accent: \"#F2C14E\"\nbackground: \"#0E0B14\"\ntext: \"#E8E2D0\"");
    Themes.Theme light = Themes.FromYaml("light", "background: \"#ECEEF1\"\ntext: \"#23262B\"");
    Themes.Theme wotlk = Themes.FromYaml("wotlk", "name: Wrath of the Lich King\norder: 3\naccent: \"#3BA7E3\"\nlight.accent: \"#24678C\"\ndark.background: \"#0E0F11\"\nbogus: \"#123456\"\ntext.x: red");
    Assert(wotlk.Name == "Wrath of the Lich King" && wotlk.Order == 3, "name and order");
    Dictionary<string, string> d = Themes.Resolve(dark, wotlk, "dark", dark);
    Assert(d["accent"] == "#3BA7E3" && d["background"] == "#0E0F11" && d["text"] == "#E8E2D0" && !d.ContainsKey("bogus"), "dark: " + string.Join(",", d));
    Dictionary<string, string> l = Themes.Resolve(light, wotlk, "light", dark);
    Assert(l["accent"] == "#24678C" && l["background"] == "#ECEEF1" && l["text"] == "#23262B", "light: " + string.Join(",", l));
    string[] have = ["temucraft", "wotlk"];
    Assert(Themes.Pick("", "", new(), have) == ("dark", "temucraft"), "nothing chosen");
    Assert(Themes.Pick("", "", new("wotlk", false, "light", false), have) == ("light", "wotlk"), "the server's default");
    Assert(Themes.Pick("dark", "temucraft", new("wotlk", false, "light", false), have) == ("dark", "temucraft"), "the player's pick");
    Assert(Themes.Pick("dark", "temucraft", new("wotlk", true, "light", false), have) == ("dark", "wotlk"), "the server enforces its theme");
    Assert(Themes.Pick("", "nope", new("missing", false), have) == ("dark", "temucraft"), "unknown themes are skipped");

    // gradients and style lines (the classic, pandaria and draenor themes use them)
    Themes.Theme classic = Themes.FromYaml("classic", "name: Classic\nsectionBar: \"#4A6E94 > #1A2C46\"\ndark.play: \"#C8321A > #8A1608 > #5A0A02\"\n"
        + "panel: \"#111 > #222\"\ntexture: stone\nlight.texture: parchment\ntitleFont: \"Cinzel, Georgia, serif\"\nradius: \"2\"\nborderWidth: \"9\"\n"
        + "panelTexture: ../../evil.png\ntextureStrength: \"0.4\"");
    Assert(Themes.Stops("#4A6E94 > #1A2C46").Length == 2 && Themes.Stops("#4A6E94").Length == 1, "stops");
    Assert(Themes.Stops("#4A6E94 >").Length == 0 && Themes.Stops("red > #000000").Length == 0 && !Themes.IsBrush("> #000000"), "bad gradients");
    Assert(Themes.FirstColour("#C8321A > #8A1608") == "#C8321A", "first colour");
    Dictionary<string, string> c = Themes.Resolve(dark, classic, "dark", dark);
    Assert(c["sectionBar"] == "#4A6E94 > #1A2C46" && c["play"] == "#C8321A > #8A1608 > #5A0A02" && !c.ContainsKey("panel"), "gradients: " + string.Join(",", c));
    Dictionary<string, string> sd = Themes.ResolveStyle(dark, classic, "dark"), sl = Themes.ResolveStyle(light, classic, "light");
    Assert(sd["texture"] == "stone" && sl["texture"] == "parchment" && sd["titleFont"] == "Cinzel, Georgia, serif" && sd["radius"] == "2", "style: " + string.Join(",", sd));
    Assert(sd["borderWidth"] == "1" && sd["panelTexture"] == "none" && sd["textureStrength"] == "0.4", "style limits: " + string.Join(",", sd));
    Assert(Themes.ResolveStyle(dark, wotlk, "dark")["texture"] == "none" && Themes.ResolveStyle(null, null, "dark").Count == Themes.StyleKeys.Count, "style defaults");
    Assert(Themes.IsImageFile("marble.png") && !Themes.IsImageFile("../marble.png") && !Themes.IsImageFile("C:marble.png") && !Themes.IsImageFile("marble.exe"), "theme pictures");

    // the built-in themes: every line is a known colour or style line with a value that fits
    string? themesDir = null;
    for (DirectoryInfo? up = new(AppContext.BaseDirectory); up is not null && themesDir is null; up = up.Parent)
        if (Directory.Exists(Path.Combine(up.FullName, "src", "Launcher.App", "Themes"))) themesDir = Path.Combine(up.FullName, "src", "Launcher.App", "Themes");
    Assert(themesDir is not null, "found the themes folder");
    foreach (string file in Directory.GetFiles(themesDir!, "*.yml"))
    {
        Themes.Theme t = Themes.FromYaml(Path.GetFileNameWithoutExtension(file), File.ReadAllText(file));
        foreach ((string key, string value) in t.Lines)
        {
            string bare = key.StartsWith("dark.") ? key[5..] : key.StartsWith("light.") ? key[6..] : key;
            bool ok = Themes.Keys.Contains(bare) ? Themes.IsBrush(value)
                : Themes.StyleKeys.ContainsKey(bare) && Themes.ResolveStyle(null, Themes.FromYaml("x", $"{bare}: \"{value}\""), "dark")[bare] == value;
            Assert(ok, $"{Path.GetFileName(file)}: {key}: {value}");
        }
    }
    foreach (string mode in Themes.Modes)
    {
        Themes.Theme m = Themes.FromYaml(mode, File.ReadAllText(Path.Combine(themesDir!, mode + ".yml")));
        Assert(Themes.Keys.All(m.Lines.ContainsKey), $"{mode}.yml sets every colour");
    }
    return Task.CompletedTask;
}

static Task DxvkTweaks()
{
    string dir = Directory.CreateTempSubdirectory().FullName;
    File.WriteAllLines(Path.Combine(dir, "dxvk.conf"), ["# mine", "d3d9.maxFrameRate = 60", "dxvk.hud = fps"]);
    DxvkConf conf = DxvkConf.Load(dir);
    Assert(conf.Get("d3d9.maxFrameRate") == "60" && conf.Get("dxvk.hud") == "fps", "read");
    conf.Set("d3d9.samplerAnisotropy", "16");
    conf.Set("dxvk.hud", "");
    conf.Save();
    string[] lines = File.ReadAllLines(Path.Combine(dir, "dxvk.conf"));
    Assert(lines.SequenceEqual(["# mine", "d3d9.maxFrameRate = 60", "d3d9.samplerAnisotropy = 16"]), string.Join("|", lines));
    Assert(Tweaks.FileOf("d3d9.samplerAnisotropy") == "dxvk" && Tweaks.FileOf("farclip") == "config" && Tweaks.FileOf("whatever") == "config", "files");
    LauncherPolicy policy = LauncherPolicy.From(System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, System.Text.Json.JsonElement>>(
        """{"tweaks": {"d3d9.samplerAnisotropy": {"value": 8, "enforce": true}, "farclip": {"value": 1277, "enforce": true}}}""")!);
    ConfigWtf config = ConfigWtf.Load(dir);
    Assert(policy.ApplyEnforcedTweaks(config) == 1 && config.Get("d3d9.samplerAnisotropy") is null, "config gets only its own");
    Assert(policy.ApplyEnforcedTweaks(conf, "dxvk") == 1 && conf.Get("d3d9.samplerAnisotropy") == "8", "dxvk gets its own");
    // no dxvk.conf and nothing to write: no empty file appears
    string empty = Directory.CreateTempSubdirectory().FullName;
    DxvkConf.Load(empty).Save();
    Assert(!File.Exists(Path.Combine(empty, "dxvk.conf")), "no empty file");
    return Task.CompletedTask;
}

static Task NavAndHeader()
{
    ServerSettings s = ServerSettings.Parse(["SERVER_URL=https://f.example/",
        "NAV=Register|https://f.example:4000/; AoWoW|https://db.example/ ; Bad|javascript:alert(1); NoName|; |https://x/",
        "SHOW_IP=0"]);
    Assert(s.Nav.Select(n => n.Name).SequenceEqual(["Register", "AoWoW"]), "links: " + string.Join(",", s.Nav.Select(n => n.Name)));
    Assert(s.Nav[0].Url.Port == 4000, "port");
    Assert(s.Nav[0].Tip == "" && s.Nav[0].Tooltip(true) == "https://f.example:4000/" && s.Nav[0].Tooltip(false) is null, "plain tip");
    ServerSettings t = ServerSettings.Parse(["SERVER_URL=https://f.example/", "NAV_SHOW_URL=0",
        "NAV=Register|https://f.example:4000/|Use the login you were given.\\nAsk Ryan if it fails"]);
    Assert(!t.NavShowUrl && t.Nav[0].Tip == "Use the login you were given.\nAsk Ryan if it fails", "tip: " + t.Nav[0].Tip);
    Assert(t.Nav[0].Tooltip(true) == t.Nav[0].Tip + "\nhttps://f.example:4000/", "tip with url");
    Assert(!s.ShowIp && s.ShowUsername, "switches");
    ServerSettings d = ServerSettings.Parse(["SERVER_URL=https://f.example/"]);
    Assert(d.Nav.Count == 0 && d.ShowIp && d.ShowUsername && d.NavShowUrl, "defaults");
    return Task.CompletedTask;
}

static async Task SelfUpdateLeftovers()
{
    string dir = TempDir(), exe = Path.Combine(dir, "TemucraftLauncher.exe");
    File.WriteAllText(exe, "running");
    foreach (string f in SelfCheck.Leftovers(exe)) File.WriteAllText(f, "left");
    Check(SelfCheck.CleanUp(exe) == 0, "every leftover removed");
    Check(SelfCheck.Leftovers(exe).All(f => !File.Exists(f)), "no leftover is still there");
    Check(File.ReadAllText(exe) == "running", "the running launcher is kept");
    Check(SelfCheck.CleanUp(exe) == 0 && SelfCheck.CleanUp(Path.Combine(dir, "missing", "x.exe")) == 0, "nothing to remove is fine");
    File.WriteAllText(exe + ".old", "left");
    await SelfCheck.CleanUpAtStartAsync(exe, tries: 2, delayMs: 10);
    Check(!File.Exists(exe + ".old"), "removed at start");
}

static Task LauncherUpdateAsks()
{
    static LauncherPolicy Rule(string json) => LauncherPolicy.From(new Dictionary<string, System.Text.Json.JsonElement>
        { ["launcherUpdate"] = System.Text.Json.JsonDocument.Parse(json).RootElement });
    LauncherPolicy required = LauncherPolicy.From(null), recommended = Rule("{\"value\": \"recommended\"}"),
                   perRealm = Rule("{\"value\": {\"required\": [1], \"recommended\": [3]}}");
    Check(LauncherUpdatePrompt.KindOf(false, required, 1) == LauncherUpdateKind.None, "the same launcher: nothing to ask");
    Check(LauncherUpdatePrompt.KindOf(true, required, 1) == LauncherUpdateKind.Required, "required by default");
    Check(LauncherUpdatePrompt.KindOf(true, recommended, 1) == LauncherUpdateKind.Optional, "recommended: optional");
    Check(LauncherUpdatePrompt.KindOf(true, perRealm, 1) == LauncherUpdateKind.Required
          && LauncherUpdatePrompt.KindOf(true, perRealm, 3) == LauncherUpdateKind.Optional, "per realm: Live required, PTR optional");
    Check(LauncherUpdatePrompt.Message(LauncherUpdateKind.Optional).StartsWith("A new launcher is available.")
          && LauncherUpdatePrompt.Message(LauncherUpdateKind.Required).Contains("needed to keep playing")
          && LauncherUpdatePrompt.LaterNote(LauncherUpdateKind.Optional) is null
          && LauncherUpdatePrompt.LaterNote(LauncherUpdateKind.Required)!.Contains("can't play"), "the words follow the kind");

    // required: it asks (never installs by itself); Later closes it, PLAY waits, the button at the top stays
    LauncherUpdatePrompt prompt = new();
    Check(!prompt.Offer(LauncherUpdateKind.None, "") && !prompt.BlocksPlay && !prompt.ShowsBadge, "nothing on offer");
    Check(prompt.Offer(LauncherUpdateKind.Required, "aaa"), "a required launcher asks");
    Check(prompt.BlocksPlay && prompt.ShowsBadge && !prompt.PutOff, "PLAY waits while a required launcher is on offer");
    prompt.Later();
    Check(prompt.PutOff && prompt.BlocksPlay && prompt.ShowsBadge, "Later: still can't play, the button reopens it");
    Check(!prompt.Offer(LauncherUpdateKind.Required, "AAA"), "the 5-minute checks don't ask again for the same launcher");
    Check(prompt.Offer(LauncherUpdateKind.Required, "bbb"), "a newer launcher asks again");
    // switching to a realm where it is only recommended: PLAY works, still put off
    prompt.Later();
    Check(!prompt.Offer(LauncherUpdateKind.Optional, "bbb") && !prompt.BlocksPlay && prompt.ShowsBadge, "optional: PLAY works");
    Check(!prompt.Offer(LauncherUpdateKind.None, "") && !prompt.ShowsBadge && !prompt.BlocksPlay, "updated: nothing left");
    // the next start is a new prompt: it asks again
    Check(new LauncherUpdatePrompt().Offer(LauncherUpdateKind.Optional, "bbb"), "asks again at the next start");
    return Task.CompletedTask;
}

static async Task SelfUpdateProgressAndCancel()
{
    // the progress line
    SelfUpdateProgress line = new();
    line.Report(0, 10 * 1048576, TimeSpan.Zero);
    Check(line.Percent == 0 && line.Speed == 0 && line.Text() == "0%  ·  0 KB / 10.0 MB", line.Text());
    line.Report(5 * 1048576, 10 * 1048576, TimeSpan.FromSeconds(2));
    Check(line.Percent == 50 && Math.Abs(line.Fraction - 0.5) < 1e-9, "half way");
    Check(line.Text() == "50%  ·  5.0 MB / 10.0 MB  ·  2.5 MB/s", line.Text());
    SelfUpdateProgress resumed = new();
    resumed.Report(8 * 1048576, 10 * 1048576, TimeSpan.Zero);
    resumed.Report(9 * 1048576, 10 * 1048576, TimeSpan.FromSeconds(1));
    Check(resumed.Speed == 1048576 && resumed.Percent == 90, "a resumed download counts its speed from where it carried on");
    Check(new SelfUpdateProgress().Fraction == 0, "nothing known yet");

    byte[] oldExe = "the running launcher"u8.ToArray(), newExe = RandomNumberGenerator.GetBytes(3_000_000);
    string dir = TempDir(), exe = Path.Combine(dir, "TemucraftLauncher.exe");
    await File.WriteAllBytesAsync(exe, oldExe);
    ManifestFile launcher = File1("TemucraftLauncher.exe", newExe);
    Manifest manifest = new() { Launchers = { [Manifest.ThisPlatform] = launcher } };
    FakeServer server = new(new() { ["files/TemucraftLauncher.exe"] = newExe });
    using ServerClient client = new(ServerSettings.Parse(["SERVER_URL=https://f.example/"]), "u", "p", server);

    // Cancel after the first piece: nothing swapped, the part and its .sha256 kept for the next try
    using (CancellationTokenSource cancel = new())
    {
        bool stopped = false;
        try
        {
            await SelfCheck.UpdateAsync(client, manifest, new SyncProgress<(long Done, long Total)>(_ => cancel.Cancel()), cancel.Token, exe);
        }
        catch (OperationCanceledException) { stopped = true; }
        Check(stopped, "Cancel stops the download");
    }
    Check((await File.ReadAllBytesAsync(exe)).SequenceEqual(oldExe) && !File.Exists(exe + ".old") && !File.Exists(exe + ".new"), "nothing swapped");
    long kept = File.Exists(exe + ".new.part") ? new FileInfo(exe + ".new.part").Length : -1;
    Check(kept > 0 && kept < newExe.Length, "the part is kept: " + kept);
    Check(File.ReadAllText(exe + ".new.part.sha256").Trim() == launcher.Sha256, "with the version it belongs to");

    // Update now again: carries on from the part, reports up to the whole size, then swaps
    List<(long Done, long Total)> reports = [];
    string swapped = await SelfCheck.UpdateAsync(client, manifest, new SyncProgress<(long Done, long Total)>(reports.Add), CancellationToken.None, exe);
    Check(swapped == exe && server.LastRangeFrom == kept, "resumed from the kept part (range from " + server.LastRangeFrom + ")");
    Check(reports.Count > 0 && reports[0].Done > kept && reports[^1] == (newExe.Length, newExe.Length)
          && reports.Zip(reports.Skip(1)).All(p => p.First.Done <= p.Second.Done) && reports.All(r => r.Total == newExe.Length), "progress counts up to the size");
    Check((await File.ReadAllBytesAsync(exe)).SequenceEqual(newExe) && (await File.ReadAllBytesAsync(exe + ".old")).SequenceEqual(oldExe), "swapped, the old one kept as .old");
    Check(!File.Exists(exe + ".new.part") && !File.Exists(exe + ".new.part.sha256") && !File.Exists(exe + ".new"), "no part left");
}

static async Task SelfUpdateFreshManifest()
{
    string dir = TempDir(), exe = Path.Combine(dir, "TemucraftLauncher.exe");
    try
    {
        byte[] oldExe = "the running launcher"u8.ToArray(), v152 = RandomNumberGenerator.GetBytes(200_000), v153 = RandomNumberGenerator.GetBytes(300_000);
        await File.WriteAllBytesAsync(exe, oldExe);
        // the check saw 1.5.2; then the release replaced the exe and manifest.json on the server
        Manifest seen = new() { Launchers = { [Manifest.ThisPlatform] = File1("TemucraftLauncher.exe", v152) } };
        Manifest released = new() { Launchers = { [Manifest.ThisPlatform] = File1("TemucraftLauncher.exe", v153) } };
        FakeServer server = new(new() { ["files/TemucraftLauncher.exe"] = v153, ["manifest.json"] = System.Text.Encoding.UTF8.GetBytes(released.ToJson()) });
        using ServerClient client = new(ServerSettings.Parse(["SERVER_URL=https://f.example/"]), "u", "p", server);
        // a half download of 1.5.2 left from before: never resumed into 1.5.3
        await File.WriteAllBytesAsync(exe + ".new.part", v152[..50_000]);
        await File.WriteAllTextAsync(exe + ".new.part.sha256", seen.Launcher!.Sha256);
        string swapped = await SelfCheck.UpdateAsync(client, seen, null, CancellationToken.None, exe, t => client.GetManifestAsync(t));
        Check(swapped == exe && (await File.ReadAllBytesAsync(exe)).SequenceEqual(v153), "the released launcher, with the manifest read again");
        Check(server.Requests.Contains("manifest.json") && server.LastRangeFrom is null, "manifest re-read, no resume of the old part");

        // without reading the manifest again (the old way) the stale manifest gives the mismatch, after one more try
        await File.WriteAllBytesAsync(exe, oldExe);
        File.Delete(exe + ".old");
        int before = server.Requests.Count(r => r == "files/TemucraftLauncher.exe");
        bool threw = false;
        try { await SelfCheck.UpdateAsync(client, seen, null, CancellationToken.None, exe); }
        catch (InvalidDataException e) { threw = ChecksumMismatch.Is(e) && ChecksumMismatch.Expected(e) == seen.Launcher.Sha256 && ChecksumMismatch.Got(e) == Sha(v153) && e.Message.Contains("checksum mismatch"); }
        Check(threw && server.Requests.Count(r => r == "files/TemucraftLauncher.exe") - before == 2, "stale manifest: tried twice, then the error");
        Check((await File.ReadAllBytesAsync(exe)).SequenceEqual(oldExe) && !File.Exists(exe + ".new.part") && !File.Exists(exe + ".new"), "nothing swapped");

        // the file changes while it downloads (the upload replaces it between the first and the second read)
        await File.WriteAllBytesAsync(exe, oldExe);
        server.Files["files/TemucraftLauncher.exe"] = v152;   // still the old exe while the manifest already says 1.5.3
        int reads = 0;
        async Task<Manifest> Fresh(CancellationToken t)
        {
            Manifest m = await client.GetManifestAsync(t);
            if (++reads == 2) server.Files["files/TemucraftLauncher.exe"] = v153;   // the upload finished
            return m;
        }
        swapped = await SelfCheck.UpdateAsync(client, seen, null, CancellationToken.None, exe, Fresh);
        Check(reads == 2 && (await File.ReadAllBytesAsync(exe)).SequenceEqual(v153), "the automatic second try got it: " + reads);

        // manifest.json can't be read: the check's manifest is used
        File.Delete(exe + ".old");
        await File.WriteAllBytesAsync(exe, oldExe);
        server.Files["files/TemucraftLauncher.exe"] = v152;
        swapped = await SelfCheck.UpdateAsync(client, seen, null, CancellationToken.None, exe, _ => throw new HttpRequestException("down"));
        Check((await File.ReadAllBytesAsync(exe)).SequenceEqual(v152), "fell back to the last check's manifest");
    }
    finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
}

static async Task LauncherVersionRules()
{
    Check(LauncherVersion.Parse("1.5.3") == new Version(1, 5, 3) && LauncherVersion.Parse("v1.5.3.0") == new Version(1, 5, 3)
          && LauncherVersion.Parse("1.5.2+c3601acf") == new Version(1, 5, 2) && LauncherVersion.Parse("2") == new Version(2, 0, 0)
          && LauncherVersion.Parse("") is null && LauncherVersion.Parse("abc") is null, "parsing");
    Check(LauncherVersion.IsNewer("1.5.3", "1.5.2") && !LauncherVersion.IsNewer("1.5.2", "1.5.2") && !LauncherVersion.IsNewer("1.5.1", "1.5.2")
          && LauncherVersion.IsNewer("1.10.0", "1.9.9") && !LauncherVersion.IsNewer(null, "1.5.2"), "higher only");

    string dir = TempDir(), exe = Path.Combine(dir, "TemucraftLauncher.exe");
    try
    {
        byte[] mine = "the running launcher"u8.ToArray(), rebuilt = RandomNumberGenerator.GetBytes(10_000);
        await File.WriteAllBytesAsync(exe, mine);
        ManifestFile same = File1("TemucraftLauncher.exe", rebuilt);
        same.Version = "1.5.2";
        Manifest m = new() { Launchers = { [Manifest.ThisPlatform] = same } };
        Check(!await SelfCheck.NewerOnServerAsync(m, "1.5.2", exe), "a rebuild with the same version (other SHA) is not an update");
        same.Version = "1.5.3";
        Check(await SelfCheck.NewerOnServerAsync(m, "1.5.2", exe) && !await SelfCheck.NewerOnServerAsync(m, "1.5.3", exe), "a higher version is");
        same.Version = null;
        Check(await SelfCheck.NewerOnServerAsync(m, "1.5.2", exe), "an older server without versions: the SHA decides");
        Check(Manifest.Parse(m.ToJson()).Launcher!.Version is null && !m.ToJson().Contains("\"version\": null"), "no version written when unknown");
        same.Version = "1.5.3";
        Check(Manifest.Parse(m.ToJson()).Launcher!.Version == "1.5.3", "the version round-trips");

        // read again right before the download: the server went back to the same version, nothing is downloaded
        same.Version = "1.5.2";
        FakeServer server = new(new() { ["files/TemucraftLauncher.exe"] = rebuilt, ["manifest.json"] = System.Text.Encoding.UTF8.GetBytes(m.ToJson()) });
        using ServerClient client = new(ServerSettings.Parse(["SERVER_URL=https://f.example/"]), "u", "p", server);
        bool upToDate = false;
        try { await SelfCheck.UpdateAsync(client, m, null, CancellationToken.None, exe, t => client.GetManifestAsync(t), runningVersion: "1.5.2"); }
        catch (LauncherUpToDateException) { upToDate = true; }
        Check(upToDate && !server.Requests.Contains("files/TemucraftLauncher.exe") && (await File.ReadAllBytesAsync(exe)).SequenceEqual(mine), "same version: not downloaded");
    }
    finally { try { Directory.Delete(dir, true); } catch (IOException) { } }

    // the words: at most every 250 ms (and always the first and the last), the speed over the last 3 seconds
    SelfUpdateProgress line = new();
    line.Report(0, 100 * 1048576, TimeSpan.Zero);
    Check(line.TextDue(), "the first report is shown");
    line.Report(1048576, 100 * 1048576, TimeSpan.FromMilliseconds(100));
    Check(!line.TextDue(), "100 ms later: not yet");
    line.Report(2 * 1048576, 100 * 1048576, TimeSpan.FromMilliseconds(260));
    Check(line.TextDue() && !line.TextDue(), "after 250 ms: once");
    int shown = 0;
    for (int ms = 300; ms <= 10_000; ms += 20)   // 50 reports a second for ~10 s
    {
        line.Report(2 * 1048576 + (ms - 260) * 8000L, 100 * 1048576, TimeSpan.FromMilliseconds(ms));
        if (line.TextDue()) shown++;
    }
    Check(shown is >= 36 and <= 40, "about 4 a second: " + shown);
    Check(Math.Abs(line.Speed - 8_000_000) < 50_000, "steady speed: " + line.Speed);
    line.Report(100 * 1048576, 100 * 1048576, TimeSpan.FromMilliseconds(10_010));
    Check(line.TextDue(), "the end is always shown");
}

static Task NewsTags()
{
    var parts = NewsItem.Segments("• [new] Login window\n• [Not live yet] Wardrobe [not a tag] [Fixed]");
    Assert(parts.Count(p => p.Color is not null) == 3, string.Join("|", parts.Select(p => p.Text)));
    Assert(parts[1] == ("[New]", "#8FC24A"), "tag written in its own spelling and colour");
    Assert(string.Concat(parts.Select(p => p.Text)).Contains("[not a tag]"), "an unknown bracket was changed");
    var values = NewsItem.Segments("Costs {-350 mana} instead of 335, heals {+661} more");
    Assert(values.Any(p => p.Text == "350 mana" && p.Color == NewsItem.Worse) && values.Any(p => p.Text == "661" && p.Color == NewsItem.Better), "better/worse");
    var lines = NewsItem.Lines("• [New] Racial heals\n  - Human: Light's Mending\n  • Dwarf: Stoneform Mend\n• [New] Other");
    Assert(lines.Count == 2 && lines[0].Details.SequenceEqual(["Human: Light's Mending", "Dwarf: Stoneform Mend"]) && lines[1].Details.Count == 0, "details");
    return Task.CompletedTask;
}

static Task RequiredAddonsEnabled()
{
    string wow = TempDir();
    string account = Path.Combine(wow, "WTF", "Account", "RYAN"), character = Path.Combine(account, "Realm 1", "Arthas");
    Directory.CreateDirectory(character);
    File.WriteAllText(Path.Combine(account, "AddOns.txt"), "Questie: disabled\nDetails: disabled\nTemucraft: enabled\n");
    File.WriteAllText(Path.Combine(character, "AddOns.txt"), "Temucraft: disabled\n");
    int changed = AddonsTxt.EnableRequired(wow, ["Temucraft", "Questie"]);
    Check(changed == 2, $"changed {changed}");
    string top = File.ReadAllText(Path.Combine(account, "AddOns.txt"));
    Check(top.Contains("Questie: enabled") && top.Contains("Details: disabled"), top);
    Check(File.ReadAllText(Path.Combine(character, "AddOns.txt")).Contains("Temucraft: enabled"), "character file");
    Check(AddonsTxt.EnableRequired(wow, ["Temucraft"]) == 0, "second run changes nothing");
    return Task.CompletedTask;
}

static async Task DiagnosticsMarks()
{
    string wow = TempDir();
    Directory.CreateDirectory(Path.Combine(wow, "Data"));
    File.WriteAllBytes(Path.Combine(wow, "Data", "patch-T.MPQ"), [1, 2, 3]);
    File.WriteAllBytes(Path.Combine(wow, "Data", "patch-X.MPQ"), [9]);
    File.WriteAllBytes(Path.Combine(wow, "extra.dll"), [4]);
    string sha = Convert.ToHexStringLower(SHA256.HashData(new byte[] { 1, 2, 3 }));
    Manifest manifest = new() { Files = [
        new ManifestFile { Path = "Data/patch-T.MPQ", Size = 3, Sha256 = sha, Category = FileCategory.Patch },
        new ManifestFile { Path = "Data/patch-X.MPQ", Size = 1, Sha256 = new string('0', 64), Category = FileCategory.Patch },
        new ManifestFile { Path = "Data/patch-Y.MPQ", Size = 1, Sha256 = new string('0', 64), Category = FileCategory.Patch } ] };
    string text = await Diagnostics.BuildAsync(wow, manifest, ["Mods: (none)"]);
    Check(text.Contains("Data/patch-T.MPQ") && text.Contains("same as the server"), text);
    Check(text.Contains("DIFFERENT from the server"), text);
    Check(text.Contains("extra.dll") && text.Contains("not from the server"), text);
    Check(text.Contains("Data/patch-Y.MPQ: missing") && text.Contains("Wow.exe: not found"), text);
}

static async Task DiagnosticsCrashHelper()
{
    string wow = TempDir();
    string errors = Path.Combine(wow, "Errors");
    Directory.CreateDirectory(errors);
    File.WriteAllText(Path.Combine(errors, "2026-11-24 21.05.13 Crash.txt"),
        "ERROR #132 (0x85100084) Fatal Exception\r\nException:\t0xC0000005 (ACCESS_VIOLATION) at 0023:0058A57A\r\n\r\nWoWBuild: 12340\r\n");
    string report = Path.Combine(errors, "Temucraft-2026-11-24-210513.txt");
    File.WriteAllText(report, string.Join("\r\n",
        "Temucraft crash report", "", "Hooks: server packets on, client packets on", "",
        "What happened: exception 0xC0000005 (ACCESS_VIOLATION)",
        "Crashed at: 0x0058A57A Wow.exe+0x18A57A CGGossipInfo::SetGossip+0x2A",
        "It tried to read from 0x00000010 (a null pointer)", "",
        "Stack of the crashing thread (StackWalk64):",
        "  #0   0x0058A57A Wow.exe+0x18A57A CGGossipInfo::SetGossip+0x2A",
        "  #1   0x00632018 Wow.exe+0x232018 NetClient::ProcessMessage+0x38", "",
        "Last server packets received (newest first, 1 shown, 9 since the game started):",
        "  -0.012 s  SMSG_GOSSIP_MESSAGE (0x17D)                   312 bytes", "",
        "Last client packets sent (newest first, 0 shown, 0 since the game started):", "  (none)", "",
        "Last Lua errors (newest first, 0 since the game started):", "  (none)", ""));
    File.WriteAllBytes(Path.ChangeExtension(report, ".dmp"), new byte[2048]);
    string text = await Diagnostics.BuildAsync(wow, null, []);
    Check(text.Contains("Newest Temucraft crash report: Temucraft-2026-11-24-210513.txt"), text);
    Check(text.Contains("Crashed at: 0x0058A57A Wow.exe+0x18A57A CGGossipInfo::SetGossip+0x2A"), text);
    Check(text.Contains("SMSG_GOSSIP_MESSAGE (0x17D)") && text.Contains("NetClient::ProcessMessage+0x38"), text);
    Check(!text.Contains("Last client packets:") && text.Contains("Minidump: ") && text.Contains(".dmp"), text);
    // the game's own report is still read, and ours is not listed as one of the game's
    Check(text.Contains("Last crashes (1, newest first):") && text.Contains("ERROR #132"), text);
    Check(text.IndexOf("Newest Temucraft crash report", StringComparison.Ordinal) < text.IndexOf("Last crashes", StringComparison.Ordinal), text);
    Check(Diagnostics.NewestCrashDump(wow, TimeSpan.FromDays(7)) == Path.ChangeExtension(report, ".dmp"), "dump");
    File.SetLastWriteTime(report, DateTime.Now.AddDays(-30));
    Check(Diagnostics.NewestCrashDump(wow, TimeSpan.FromDays(7)) is null, "old dump");
}

static Task LoginScenes()
{
    string wow = TempDir();
    Directory.CreateDirectory(Path.Combine(wow, "Interface"));
    string file = Path.Combine(wow, "Interface", "loginui.lua");
    File.WriteAllText(file, "vx = {\r\n\t[\"SceneList\"] = {\r\n\t\t\t\"cl\", -- classic\r\n\t\t\t--\"ns\", -- chinese lich king (no Sindragosa)\r\n\t\t\t\"lk\", -- lich king\r\n\t\t\t--\"Interface\\\\GLUES\\\\loading\",\r\n\t\t\t},\r\n\t[\"LoginMusic\"] ={ --\"cl\", -- classic\r\n}\r\n");
    var scenes = LoginScreens.Read(wow);
    Check(scenes.Count == 3 && scenes[0].On && !scenes[1].On && scenes[2].Name == "lich king", string.Join(",", scenes));
    Check(LoginScreens.Write(wow, ["ns"]), "changed");
    scenes = LoginScreens.Read(wow);
    Check(!scenes[0].On && scenes[1].On && !scenes[2].On, string.Join(",", scenes));
    string text = File.ReadAllText(file);
    Check(text.Contains("\r\n\t\t\t\"ns\", -- chinese lich king (no Sindragosa)\r\n") && text.Contains("LoginMusic"), text);
    Check(!LoginScreens.Write(wow, ["ns"]) && !LoginScreens.Write(wow, []), "no change");
    Check(LoginScreens.Title("lich king") == "Lich King", "title");
    return Task.CompletedTask;
}

static Task LauncherUpdateRule()
{
    Check(LauncherPolicy.From(null).LauncherUpdateFirst, "default");
    LauncherPolicy recommended = LauncherPolicy.From(new Dictionary<string, System.Text.Json.JsonElement>
        { ["launcherUpdate"] = System.Text.Json.JsonDocument.Parse("{\"value\": \"recommended\"}").RootElement });
    Check(!recommended.LauncherUpdateFirst, "recommended");
    LauncherPolicy off = LauncherPolicy.From(new Dictionary<string, System.Text.Json.JsonElement>
        { ["launcherUpdate"] = System.Text.Json.JsonDocument.Parse("false").RootElement });
    Check(!off.LauncherUpdateFirst && off.Unknown.Count == 0, "false");
    LauncherPolicy notes = LauncherPolicy.From(System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, System.Text.Json.JsonElement>>(
        "{\"_comment\": [\"a\"], \"clearCache\": {\"_comment\": \"b\", \"value\": true}, \"tweaks\": {\"_comment\": \"c\", \"farclip\": {\"_comment\": \"d\", \"value\": 1277}}}"));
    Check(notes.Unknown.Count == 0 && notes.Tweaks.Count == 1 && notes.Tweaks["farclip"].CVarText == "1277" && notes.Setting("clearCache")?.Bool == true, "_comment notes");
    return Task.CompletedTask;
}

static Task FeedRules()
{
    LauncherPolicy p = Manifest.Parse("""{"files": [], "policy": {"news": {"show": false}, "changelog": {"entries": 5, "more": -1}}}""").Rules;
    Assert(!p.News.Show && p.Changelog is { Show: true, Entries: 5, More: -1 }, $"{p.News} {p.Changelog}");
    Assert(LauncherPolicy.From(null).News == FeedRule.Default, "default");
    Assert(new FeedRule(true, 20, 20).MoreLabel(45) == "Load 20 more (45 left)", new FeedRule(true, 20, 20).MoreLabel(45)!);
    Assert(new FeedRule(true, 20, 20).MoreLabel(7) == "Load all (7)", "fewer left than a page");
    Assert(new FeedRule(true, 20, -1).MoreLabel(45) == "Load all (45)" && new FeedRule(true, 20, -1).NextCount(20, 65) == 65, "-1 loads all");
    Assert(new FeedRule(true, 20, 20).MoreLabel(0) is null && new FeedRule(true, 20, 20).NextCount(20, 65) == 40, "paging");

    string file = Path.Combine(TempDir(), "news-cache.json");
    new FeedCache { News = "[]", Changelog = """[{"date":"2026-11-19","title":"x"}]""", ChangelogRule = new FeedRule(true, 5, -1) }.Save(file);
    FeedCache back = FeedCache.Load(file);
    Assert(back.ChangelogRule == new FeedRule(true, 5, -1) && NewsItem.Parse(back.Changelog).Count == 1, "cache round trip");
    File.WriteAllText(file, "{ broken");
    Assert(FeedCache.Load(file).News == "", "a broken cache must just be empty");
    return Task.CompletedTask;
}

/// <summary>A tiny https server on 127.0.0.1 with a made-up self-signed certificate, answering every request with "ok".</summary>
static async Task CertPinOverTls()
{
    using System.Security.Cryptography.ECDsa key = System.Security.Cryptography.ECDsa.Create();
    System.Security.Cryptography.X509Certificates.CertificateRequest req = new("CN=launcher-test", key, HashAlgorithmName.SHA256);
    using System.Security.Cryptography.X509Certificates.X509Certificate2 made = req.CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddDays(1));
    using System.Security.Cryptography.X509Certificates.X509Certificate2 cert =
        System.Security.Cryptography.X509Certificates.X509CertificateLoader.LoadPkcs12(made.Export(System.Security.Cryptography.X509Certificates.X509ContentType.Pfx), null);
    System.Net.Sockets.TcpListener listener = new(IPAddress.Loopback, 0);
    listener.Start();
    int port = ((IPEndPoint)listener.LocalEndpoint).Port;
    using CancellationTokenSource stop = new();
    Task server = Task.Run(async () =>
    {
        while (!stop.IsCancellationRequested)
        {
            System.Net.Sockets.TcpClient tcp;
            try { tcp = await listener.AcceptTcpClientAsync(stop.Token); } catch (OperationCanceledException) { return; }
            _ = Task.Run(async () =>
            {
                using (tcp)
                using (System.Net.Security.SslStream ssl = new(tcp.GetStream()))
                {
                    try
                    {
                        await ssl.AuthenticateAsServerAsync(cert);
                        byte[] buffer = new byte[4096];
                        await ssl.ReadAsync(buffer);
                        await ssl.WriteAsync("HTTP/1.1 200 OK\r\nContent-Length: 2\r\nConnection: close\r\n\r\nok"u8.ToArray());
                    }
                    catch (Exception) { }   // the refused handshakes end here
                }
            });
        }
    });
    try
    {
        string url = $"SERVER_URL=https://127.0.0.1:{port}/";
        string right = CertificatePin.Fingerprint(cert);
        using (ServerClient pinned = new(ServerSettings.Parse([url, "CERT_SHA256=" + right]), "u", "p"))
            Assert(await pinned.GetTextAsync("news.json") == "ok", "the pinned certificate wasn't trusted");

        string wrong = new string('A', 64);
        using (ServerClient other = new(ServerSettings.Parse([url, "CERT_SHA256=" + wrong]), "u", "p"))
        {
            string? message = null;
            try { await other.GetTextAsync("news.json"); } catch (HttpRequestException e) { message = e.Message; }
            Assert(message?.Contains("doesn't match CERT_SHA256") == true, "a different certificate wasn't refused: " + message);
        }
        using (ServerClient unpinned = new(ServerSettings.Parse([url]), "u", "p"))
        {
            string? message = null;
            try { await unpinned.GetTextAsync("news.json"); } catch (HttpRequestException e) { message = e.Message; }
            Assert(message?.Contains("isn't trusted") == true, "a self-signed certificate was trusted without a pin: " + message);
        }
    }
    finally
    {
        stop.Cancel();
        listener.Stop();
        await server;
    }
}

static Task DefaultKeyBindings()
{
    string file = Path.Combine(Path.GetTempPath(), "kb" + Guid.NewGuid().ToString("N") + ".wtf");
    File.WriteAllText(file, "BINDINGMODE 0\nbind A STRAFELEFT\nbind Q NONE\n");
    BindingsFile b = BindingsFile.Load(file, "test");
    Dictionary<string, List<string>> keys = b.Keys();
    Check(keys["MOVEFORWARD"].SequenceEqual(["W", "UP"]), "defaults show without file lines");
    Check(keys["STRAFELEFT"].SequenceEqual(["A"]) && keys["TURNLEFT"].SequenceEqual(["LEFT"]), "a file line moves a key");
    Check(!keys.ContainsKey("NONE") && !keys.Values.Any(k => k.Contains("Q")), "NONE takes a key off");
    // taking a default key off a command writes a NONE line, or the game gives it back
    b.Set(new Dictionary<string, List<string>> { ["MOVEFORWARD"] = ["W"] });
    b.Save();
    string text = File.ReadAllText(file);
    Check(text.Contains("bind W MOVEFORWARD") && text.Contains("bind UP NONE"), text);
    Check(BindingsFile.Load(file, "test").Keys()["MOVEFORWARD"].SequenceEqual(["W"]), "read back");
    File.Delete(file);
    return Task.CompletedTask;
}

static Task ModifiedClicks()
{
    string wow = Path.Combine(Path.GetTempPath(), "mc" + Guid.NewGuid().ToString("N"));
    string account = Path.Combine(wow, "WTF", "Account", "MAIN");
    string character = Path.Combine(account, "Realm", "Hero");
    Directory.CreateDirectory(character);
    File.WriteAllText(Path.Combine(wow, "Wow.exe"), "");
    File.WriteAllText(Path.Combine(account, "bindings-cache.wtf"), "BINDINGMODE 0\nbind A STRAFELEFT\nmodifiedclick SELFCAST ALT\n");
    File.WriteAllText(Path.Combine(character, "bindings-cache.wtf"), "bind B STRAFERIGHT\nmodifiedclick SELFCAST ALT\n");
    File.WriteAllText(Path.Combine(account, "config-cache.wtf"), "SET autoLootDefault \"1\"\n");
    GameOptionStore store = GameOptionStore.Load(wow);
    Check(store.Get("modifiedclick SELFCAST") == "ALT", "reads the account's key");
    Check(store.Get("modifiedclick FOCUSCAST") is null, "not set: the game's default");
    Check(store.Set("modifiedclick SELFCAST", "CTRL") && store.Set("modifiedclick FOCUSCAST", "SHIFT"), "set");
    store.Set("targetOfTargetMode", "3");
    store.Save();
    string acc = File.ReadAllText(Path.Combine(account, "bindings-cache.wtf"));
    string chr = File.ReadAllText(Path.Combine(character, "bindings-cache.wtf"));
    Check(acc.Contains("modifiedclick SELFCAST CTRL") && acc.Contains("modifiedclick FOCUSCAST SHIFT") && acc.Contains("bind A STRAFELEFT"), acc);
    Check(chr.Contains("modifiedclick SELFCAST CTRL") && !chr.Contains("FOCUSCAST") && chr.Contains("bind B STRAFERIGHT"), chr);
    Check(GameOptionStore.Load(wow).Get("targetOfTargetMode") == "3", "CVars still go to Config.wtf");
    GameOption self = GameOptions.All.Single(o => o.ModifiedClick == "SELFCAST");
    Check(self.Key == "modifiedclick SELFCAST" && self.ChoiceLabel(1) == "ALT key", self.Key);
    Check(GameOptions.All.Where(o => o.Choices is not null).All(o => o.ChoiceLabels is null || o.ChoiceLabels.Count == o.Choices!.Count), "a label per choice");
    Check(!GameOptions.All.Any(o => o.CVar == "autoLootKey"), "auto loot key is a modified click, not a CVar");
    Directory.Delete(wow, true);
    return Task.CompletedTask;
}

static Task MacroFileRoundTrip()
{
    string wow = Path.Combine(Path.GetTempPath(), "mf" + Guid.NewGuid().ToString("N"));
    string account = Path.Combine(wow, "WTF", "Account", "MAIN");
    string character = Path.Combine(account, "Realm", "Hero");
    Directory.CreateDirectory(character);
    Directory.CreateDirectory(Path.Combine(account, "SavedVariables"));
    // as the game writes it: CRLF, a name cut to 16 letters, an empty macro
    string text = "MACRO 4 \"Focus\" INV_Misc_QuestionMark\r\n#showtooltip\r\n/cast [@target] Mangle (Bear)\r\nEND\r\n"
                + "MACRO 1 \"#showtooltip/cas\" Ability_Hunter_BeastCall\r\n.learn 2575\r\n.additem 7005\r\nEND\r\n"
                + "MACRO 2 \"Empty\" INV_Misc_QuestionMark\r\nEND\r\n";
    File.WriteAllText(Path.Combine(account, "macros-cache.txt"), text);
    File.WriteAllText(Path.Combine(character, "macros-cache.txt"), "MACRO 16777217 \"test\" INV_Misc_QuestionMark\n/petautocaston Growl\nEND\n");

    MacroFile file = MacroFile.ForAccount(account);
    Check(file.Macros.Count == 3 && !file.IsCharacter && file.Limit == 36, "three account macros: " + file.Macros.Count);
    Check(file.Macros[0] is { Id: 4, Name: "Focus", Icon: "INV_Misc_QuestionMark", Body: "#showtooltip\n/cast [@target] Mangle (Bear)" }, "first macro");
    Check(file.Macros[1].Name == "#showtooltip/cas" && file.Macros[2].Body == "", "name and empty body");
    Check(file.Text == text, "writes back exactly what it read:\n" + file.Text);

    Macro added = file.Add("A name that is much too long \"quoted\"", " Spell_Holy_Heal ", "/cast Heal\r\nEND\n" + new string('x', 300));
    Check(added.Id == 3, "first free account id: " + added.Id);
    file.Macros.RemoveAll(m => m.Id == 4);
    file.Save();
    MacroFile again = MacroFile.ForAccount(account);
    Macro back = again.Macros.Single(m => m.Id == 3);
    Check(back.Name == "A name that is m" && back.Icon == "Spell_Holy_Heal", $"cleaned name and icon: {back.Name}|{back.Icon}");
    Check(back.Body.Length <= Macro.BodyLimit && back.Body.StartsWith("/cast Heal\nEND \n"), "body cut to 255 and END kept inside: " + back.Body[..20]);
    Check(again.Macros.Count == 3 && !again.Macros.Any(m => m.Id == 4), "deleted one, added one");
    Check(File.ReadAllText(again.File).Contains("\r\nEND\r\n") && !File.ReadAllBytes(again.File).Take(3).SequenceEqual(new byte[] { 0xEF, 0xBB, 0xBF }), "CRLF, no BOM");

    MacroFile own = MacroFile.ForCharacter(character);
    Check(own.IsCharacter && own.Limit == 18 && own.Macros.Single().Name == "test", "character macros");
    Check(own.Add("Two").Id == 16777218, "character ids start at 16777217");
    Check(MacroFile.ForCharacter(Path.Combine(account, "Realm", "Nobody")).Macros.Count == 0, "no file, no macros");

    List<WowCharacter> characters = WowCharacter.List(wow);
    Check(characters.Count == 1 && characters[0] is { Account: "MAIN", Realm: "Realm", Name: "Hero" } && characters[0].AccountFolder == account,
        "characters found (SavedVariables is not a realm): " + string.Join(",", characters));
    Directory.Delete(wow, true);
    return Task.CompletedTask;
}

static Task PerCharacterOptions()
{
    string wow = Path.Combine(Path.GetTempPath(), "pc" + Guid.NewGuid().ToString("N"));
    string account = Path.Combine(wow, "WTF", "Account", "MAIN");
    string hero = Path.Combine(account, "Realm", "Hero"), alt = Path.Combine(account, "Realm", "Alt");
    Directory.CreateDirectory(hero);
    Directory.CreateDirectory(alt);
    File.WriteAllText(Path.Combine(wow, "WTF", "Config.wtf"), "SET farclip \"777\"\n");
    File.WriteAllText(Path.Combine(account, "config-cache.wtf"), "SET autoLootDefault \"1\"\nSET nameplateShowEnemies \"0\"\n");
    File.WriteAllText(Path.Combine(hero, "config-cache.wtf"), "SET nameplateShowEnemies \"1\"\nSET trackedQuests \"v\"\n");
    File.WriteAllText(Path.Combine(alt, "config-cache.wtf"), "SET cameraSavedPitch \"20\"\n");
    WowCharacter heroChar = WowCharacter.List(wow).Single(c => c.Name == "Hero");
    WowCharacter altChar = WowCharacter.List(wow).Single(c => c.Name == "Alt");

    GameOptionStore accountStore = GameOptionStore.Load(wow, null);
    Check(accountStore.Character is null && accountStore.Get("nameplateShowEnemies") == "0", "the account by default");
    GameOptionStore store = GameOptionStore.Load(wow, heroChar);
    Check(store.Get("nameplateShowEnemies") == "1", "the character's own value wins");
    Check(store.Get("autoLootDefault") == "1" && store.Get("farclip") == "777", "the rest from the account and Config.wtf");
    Check(store.IsPerCharacter("blockTrades") && store.IsPerCharacter("trackedQuests") && !store.IsPerCharacter("autoLootDefault")
          && !store.IsPerCharacter("modifiedclick SELFCAST"), "which settings are per character");
    store.Set("nameplateShowEnemies", "0");
    store.Set("blockTrades", "1");
    store.Set("autoLootDefault", "0");
    store.Save();
    string heroText = File.ReadAllText(Path.Combine(hero, "config-cache.wtf"));
    Check(heroText.Contains("SET nameplateShowEnemies \"0\"") && heroText.Contains("SET blockTrades \"1\"") && heroText.Contains("trackedQuests")
          && !heroText.Contains("autoLootDefault"), heroText);
    string accText = File.ReadAllText(Path.Combine(account, "config-cache.wtf"));
    Check(accText.Contains("SET autoLootDefault \"0\"") && !accText.Contains("blockTrades"), "account settings stay in the account's file: " + accText);
    Check(GameOptionStore.Load(wow, altChar).Get("blockTrades") is null && GameOptionStore.Load(wow, altChar).Get("nameplateShowEnemies") == "0",
        "the other character keeps its own (none: the account's)");
    string altBefore = File.ReadAllText(Path.Combine(alt, "config-cache.wtf"));
    GameOptionStore altStore = GameOptionStore.Load(wow, altChar);
    altStore.Set("farclip", "900");
    altStore.Save();
    Check(File.ReadAllText(Path.Combine(alt, "config-cache.wtf")) == altBefore && GameOptionStore.Load(wow).Get("farclip") == "900",
        "an account setting from a character goes to Config.wtf, the character file is left alone");
    Directory.Delete(wow, true);
    return Task.CompletedTask;
}
static Task DebugModeSettings()
{
    string dir = Path.Combine(Path.GetTempPath(), "tl-debug-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(Path.Combine(dir, "WTF"));
    try
    {
        File.WriteAllLines(Path.Combine(dir, "WTF", "Config.wtf"), ["SET gxResolution \"1920x1080\""]);
        bool applied = false;
        Assert(!DebugMode.IsOn(dir), "off without the file");
        Assert(!DebugMode.Apply(dir, false, ref applied) && !applied, "off and never applied changes nothing");
        Assert(DebugMode.Apply(dir, true, ref applied) && applied, "on writes the settings");
        ConfigWtf c = ConfigWtf.Load(dir);
        Assert(c.Get("scriptErrors") == "1" && c.Get("taintLog") == "2" && c.Get("gxResolution") == "1920x1080", "values on, others kept");
        Assert(!DebugMode.Apply(dir, true, ref applied), "on again changes nothing");
        Assert(DebugMode.Apply(dir, false, ref applied) && !applied, "off undoes it");
        c = ConfigWtf.Load(dir);
        Assert(c.Get("scriptErrors") is null && c.Get("taintLog") is null && c.Get("gxResolution") == "1920x1080", "values removed, others kept");
        Assert(DebugMode.Arguments(true).Contains("-console") && DebugMode.Arguments(false).Count == 0, "console argument");
        Directory.CreateDirectory(Path.Combine(dir, "Logs"));
        File.WriteAllLines(Path.Combine(dir, "Logs", "TemucraftDebug.log"), Enumerable.Range(1, 100).Select(i => $"line {i}"));
        List<string> tail = DebugMode.LogTails(dir, 10);
        Assert(tail.Any(l => l.Contains("last 10 of 100")) && tail.Last() == "  line 100", "log tail");
        // the performance log: its own number of lines, after the debug log, readable while the game has it open
        string perfPath = Path.Combine(dir, "Logs", "TemucraftPerf.log");
        File.WriteAllLines(perfPath, Enumerable.Range(1, 200).Select(i => $"perf {i}"));
        using (new FileStream(perfPath, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
            tail = DebugMode.LogTails(dir, 10);
        int perfAt = tail.FindIndex(l => l.StartsWith("Performance log (Logs\\TemucraftPerf.log, last 60 of 200 lines)"));
        Assert(perfAt > tail.FindIndex(l => l.StartsWith("Debug log")) && tail[perfAt + 1] == "  perf 141" && tail[perfAt + 60] == "  perf 200",
               "performance log tail: " + string.Join(" | ", tail.Take(4)));
        Assert(DebugMode.LogTails(dir, 10, 5).Count(l => l.StartsWith("  perf ")) == 5, "performance log line count");
        File.WriteAllText(Path.Combine(dir, DebugMode.Marker), "");
        Assert(DebugMode.IsOn(dir), "on with the file");
    }
    finally { Directory.Delete(dir, true); }
    return Task.CompletedTask;
}


/// <summary>Answers like Apache: files under the folder, Range requests with 206.</summary>
/// <summary>Reports straight away, on the reporting thread (Progress&lt;T&gt; posts later).</summary>
sealed class SyncProgress<T>(Action<T> report) : IProgress<T>
{
    public void Report(T value) => report(value);
}

sealed class FakeServer(Dictionary<string, byte[]> files) : HttpMessageHandler
{
    public Dictionary<string, byte[]> Files { get; } = files;
    public HttpStatusCode? ForceStatus { get; init; }
    public string? LastAuth { get; private set; }
    public long? LastRangeFrom { get; private set; }
    public List<string> Requests { get; } = [];
    public Dictionary<string, string> LastHeaders { get; } = new(StringComparer.OrdinalIgnoreCase);

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        LastAuth = request.Headers.Authorization?.ToString();
        lock (LastHeaders)
        {
            LastHeaders.Clear();
            foreach (var h in request.Headers) LastHeaders[h.Key] = string.Join(",", h.Value);
        }
        if (ForceStatus is { } status)
            return Task.FromResult(new HttpResponseMessage(status));
        string path = request.RequestUri!.AbsolutePath.TrimStart('/');
        lock (Requests) Requests.Add(path);
        if (path.StartsWith("wow%20files/"))
            path = path["wow%20files/".Length..];
        if (!Files.TryGetValue(path, out byte[]? data))
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));

        long from = request.Headers.Range?.Ranges.First().From ?? 0;
        LastRangeFrom = request.Headers.Range is null ? null : from;
        HttpResponseMessage response = new(from > 0 ? HttpStatusCode.PartialContent : HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(data[(int)from..]),
        };
        if (from > 0)
            response.Content.Headers.ContentRange = new ContentRangeHeaderValue(from, data.Length - 1, data.Length);
        return Task.FromResult(response);
    }
}

/// <summary>A stand-in for DPAPI: reversible, and the plain text never shows in the file.</summary>
sealed class XorProtector : ITicketProtector
{
    public int Calls;
    public byte[] Protect(byte[] data) { Calls++; return data.Select(b => (byte)(b ^ 0x5A)).Reverse().ToArray(); }
    public byte[] Unprotect(byte[] data) => data.Reverse().Select(b => (byte)(b ^ 0x5A)).ToArray();
}

/// <summary>Answers char-summary like server/char-summary.py: tickets it knows, login and logout by POST.</summary>
sealed class FakeCharSummary : HttpMessageHandler
{
    public HashSet<string> Good { get; } = [];
    public List<string> Seen { get; } = [];
    public string? LastBody;
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        string? ticket = request.Headers.TryGetValues(CharacterLogin.Header, out var v) ? v.First() : null;
        Seen.Add($"{request.Method} {request.RequestUri!.AbsolutePath} {ticket ?? "-"} {request.Headers.Authorization?.Scheme}");
        if (request.Method == HttpMethod.Post)
        {
            LastBody = await request.Content!.ReadAsStringAsync(token);
            string type = request.Content.Headers.ContentType?.MediaType ?? "";
            if (type != "application/x-www-form-urlencoded") return new HttpResponseMessage(HttpStatusCode.BadRequest);
            if (LastBody.Contains("action=logout")) { if (ticket is not null) Good.Remove(ticket); return Json(200, """{"ok": true}"""); }
            return LastBody.Contains("password=right%21")
                ? Json(200, """{"ticket": "T-new-0123456789abcdefghij", "account": "RYAN", "expires": 0}""")
                : Json(403, """{"error": "login"}""");
        }
        if (ticket is not null && !Good.Contains(ticket)) return Json(403, """{"error": "ticket", "reason": "ip"}""");
        return Json(200, ticket is null ? """{"realms": []}""" : """{"realms": [{"id": 1, "name": "Temucraft", "characters": {"Thrall": {"money": 5}}}]}""");
    }
    static HttpResponseMessage Json(int status, string body) => new((HttpStatusCode)status) { Content = new StringContent(body) };
}

/// <summary>Answers like GitHub for the URLs it knows; anything else gets 403 (like the API's hourly limit).</summary>
sealed class FakeGitHub : HttpMessageHandler
{
    public Dictionary<string, byte[]> Responses { get; } = [];
    public List<string> Requested { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        string url = request.RequestUri!.AbsoluteUri;
        Requested.Add(url);
        return Task.FromResult(Responses.TryGetValue(url, out byte[]? body)
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) }
            : new HttpResponseMessage(HttpStatusCode.Forbidden));
    }
}

/// <summary>Reports at once, on the same thread (Progress&lt;T&gt; posts later).</summary>
sealed class SyncProgress(Action<string> report) : IProgress<string>
{
    public void Report(string value) => report(value);
}
