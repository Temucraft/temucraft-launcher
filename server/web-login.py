#!/usr/bin/env python3
"""
Web login: the launcher opens the server's websites (AoWoW, the register page...) already logged in, without the
browser asking for the username and password.

How it works (three parts, one script, one small SQLite file):

  1. Link (CGI, next to char-summary in the folder Apache serves for the launcher, so the same IP list and launcher
     login apply first): the launcher POSTs action=link&url=<the page it wants to open>. When the address belongs to a
     site in SITES, this makes a random single-use token that lives TOKEN_SECONDS (60) and answers
         200 {"url": "https://db.example.com:4002/temucraft-login#t=<token>", "expires": 60}
     The token is in the part after "#", which the browser never sends to a server: it is in no access log and in no
     Referer header. Any other address: 404 {"error": "site"}, and the launcher opens the plain address.
  2. Token check (CGI at /temucraft-login on each site, open to everyone, it is how one logs in): GET gives a tiny page
     whose script POSTs the token from the address (t=<token>). A token that is known, unused, not expired and made for
     this site (TEMUCRAFT_WEB_SITE, set per site in Apache) is used up, a session is made (SESSION_HOURS) and the
     answer sets the cookie <COOKIE_NAME>_<site> (HttpOnly, SameSite=Lax, Secure with COOKIE_SECURE=1) and says
     which page to open (the page the launcher asked for, always on this site). Anything else: 403, nothing set.
  3. Session map (RewriteMap prg, one per site): Apache gives it the cookie's value, one per line; it answers "ok"
     for a live session of that site, else "NULL". Apache then lets the request in without basic auth
     (server/apache-web-login.conf.example). When the helper is not running every answer is NULL: basic auth as today.

Only SHA-256 hashes of tokens and session ids are stored. Nothing here writes a token, a session id or a password to
any log; the launcher login (REMOTE_USER) and the site are written to Apache's error log when a link is made.

    python3 web-login.py --self-test            checks issue, use, single use, expiry, site and page rules (no Apache)
    python3 web-login.py --sessions             live sessions per site and login (run as www-data)
    python3 web-login.py --revoke [login]       ends every session (of that launcher login) (run as www-data)
    python3 web-login.py --session-map SITE     the RewriteMap helper (Apache starts it)

Settings: web-login.env (see web-login.env.example) in /etc/temucraft/, or where WEB_LOGIN_ENV points (SetEnv in
Apache, or the environment). Needs only Python 3 (sqlite3 is part of it) and a folder www-data may write
(/var/lib/temucraft/, the same as char-summary's tickets).
"""
import hashlib
import json
import os
import re
import secrets
import sqlite3
import sys
import time
import urllib.parse

DEFAULT_ENV = "/etc/temucraft/web-login.env"
SITE_NAME = re.compile(r"^[a-z0-9_]{1,32}$")
SECRET = re.compile(r"^[A-Za-z0-9_-]{40,64}$")      # token_urlsafe(32) is 43 characters
MAP_CACHE_SECONDS = 10                                # the session map answers from memory this long


def settings():
    values = {
        # name=https://address/ pairs, comma separated: the sites a link may be made for (the address is where the
        # site starts; a link is made for any page under it)
        "SITES": "",
        "WEB_LOGIN_DB": "/var/lib/temucraft/web-login.sqlite",
        "TOKEN_SECONDS": "60",
        "SESSION_HOURS": "12",
        "COOKIE_NAME": "TemucraftWeb",
        "COOKIE_SECURE": "1",
        # 1: the token works only from the IP the launcher asked from (off by default: the launcher may reach the
        # files over IPv4 and the browser the site over IPv6)
        "TOKEN_SAME_IP": "0",
    }
    path = os.environ.get("WEB_LOGIN_ENV", DEFAULT_ENV)
    if os.path.isfile(path):
        for raw in open(path, encoding="utf-8"):
            line = raw.strip()
            if line and not line.startswith("#") and "=" in line:
                key, value = line.split("=", 1)
                values[key.strip()] = value.strip().strip('"')
    return values


def on(value):
    return str(value).strip().lower() not in ("", "0", "false", "no", "off")


def number(cfg, key, default):
    try:
        return max(1, int(cfg.get(key, default)))
    except ValueError:
        return default


def sites_of(cfg):
    """{name: (scheme, host, port, base path)} from SITES; bad entries are skipped."""
    out = {}
    for part in cfg.get("SITES", "").split(","):
        if "=" not in part:
            continue
        name, address = (p.strip() for p in part.split("=", 1))
        if not SITE_NAME.match(name):
            continue
        origin = origin_of(address)
        if origin:
            scheme, host, port, path = origin
            out[name] = (scheme, host, port, path if path.endswith("/") else path + "/")
    return out


def origin_of(address):
    """(scheme, host, port, path) of an http(s) address, or None."""
    try:
        u = urllib.parse.urlsplit(address)
        port = u.port or (443 if u.scheme == "https" else 80)
    except ValueError:
        return None
    if u.scheme not in ("http", "https") or not u.hostname or u.username or u.password:
        return None
    return u.scheme, u.hostname.lower(), port, u.path or "/"


def site_for(cfg, address):
    """(site name, the page to open: path and query on that site) for an address under a site in SITES, or None."""
    origin = origin_of(address)
    if not origin:
        return None
    scheme, host, port, path = origin
    query = urllib.parse.urlsplit(address).query
    for name, (s_scheme, s_host, s_port, s_path) in sites_of(cfg).items():
        if (scheme, host, port) == (s_scheme, s_host, s_port) and (path + "/").startswith(s_path):
            page = path + ("?" + query if query else "")
            return (name, page) if safe_page(page) else None
    return None


def safe_page(page):
    """A page on this site only: starts with one "/", no scheme, no backslash, no control characters."""
    return (isinstance(page, str) and page.startswith("/") and not page.startswith("//") and "\\" not in page
            and len(page) <= 2000 and all(" " < ch < "\x7f" for ch in page))


def base_url(cfg, site):
    scheme, host, port, path = sites_of(cfg)[site]
    default = 443 if scheme == "https" else 80
    netloc = host if port == default else f"{host}:{port}"
    if ":" in host:
        netloc = f"[{host}]" if port == default else f"[{host}]:{port}"
    return f"{scheme}://{netloc}{path}"


def digest(secret):
    return hashlib.sha256((secret or "").encode("utf-8")).hexdigest()


def plain_ip(ip):
    ip = (ip or "").strip()
    return ip[7:] if ip.startswith("::ffff:") else ip


class Store:
    """tokens(hash, site, login, page, ip, expires, used) and sessions(hash, site, login, created, expires)."""

    def __init__(self, path):
        self.db = sqlite3.connect(path, timeout=10, isolation_level=None)
        self.db.execute("PRAGMA journal_mode=WAL")
        self.db.execute("CREATE TABLE IF NOT EXISTS tokens (hash TEXT PRIMARY KEY, site TEXT NOT NULL, login TEXT NOT NULL, "
                        "page TEXT NOT NULL, ip TEXT NOT NULL, expires INTEGER NOT NULL, used INTEGER NOT NULL DEFAULT 0)")
        self.db.execute("CREATE TABLE IF NOT EXISTS sessions (hash TEXT PRIMARY KEY, site TEXT NOT NULL, login TEXT NOT NULL, "
                        "created INTEGER NOT NULL, expires INTEGER NOT NULL)")
        self.db.execute("CREATE INDEX IF NOT EXISTS sessions_expires ON sessions (expires)")

    def close(self):
        self.db.close()

    def issue(self, site, login, page, ip, now, seconds):
        token = secrets.token_urlsafe(32)              # 256 random bits
        self.db.execute("DELETE FROM tokens WHERE expires <= ? OR used = 1", (now,))
        self.db.execute("INSERT INTO tokens (hash, site, login, page, ip, expires) VALUES (?, ?, ?, ?, ?, ?)",
                        (digest(token), site, login, page, plain_ip(ip), now + seconds))
        return token

    def redeem(self, token, site, ip, now, hours, same_ip):
        """(session id, page, login) for a good token, which is used up; else None. A token works once."""
        if not SECRET.match(token or ""):
            return None
        key = digest(token)
        row = self.db.execute("SELECT site, login, page, ip FROM tokens WHERE hash = ? AND used = 0 AND expires > ?",
                              (key, now)).fetchone()
        if row is None:
            return None
        t_site, login, page, t_ip = row
        if t_site != site or (same_ip and t_ip != plain_ip(ip)) or not safe_page(page):
            return None
        # used up even when two requests race: only the one that flips used gets a session
        if self.db.execute("UPDATE tokens SET used = 1 WHERE hash = ? AND used = 0", (key,)).rowcount != 1:
            return None
        session = secrets.token_urlsafe(32)
        self.db.execute("DELETE FROM sessions WHERE expires <= ?", (now,))
        self.db.execute("INSERT INTO sessions (hash, site, login, created, expires) VALUES (?, ?, ?, ?, ?)",
                        (digest(session), site, login, now, now + hours * 3600))
        return session, page, login

    def alive(self, session, site, now):
        if not SECRET.match(session or ""):
            return False
        return self.db.execute("SELECT 1 FROM sessions WHERE hash = ? AND site = ? AND expires > ?",
                               (digest(session), site, now)).fetchone() is not None

    def revoke(self, login=None):
        if login:
            return self.db.execute("DELETE FROM sessions WHERE login = ?", (login,)).rowcount
        return self.db.execute("DELETE FROM sessions").rowcount

    def counts(self, now):
        return self.db.execute("SELECT site, login, COUNT(*), MAX(expires) FROM sessions WHERE expires > ? "
                               "GROUP BY site, login ORDER BY site, login", (now,)).fetchall()


# ------------------------------------------------------------------------------------------------ the three parts
def link(cfg, store, login, address, ip, now):
    """(status, body) for the launcher's POST action=link."""
    found = site_for(cfg, address)
    if not found:
        return "404 Not Found", {"error": "site"}
    site, page = found
    seconds = number(cfg, "TOKEN_SECONDS", 60)
    token = store.issue(site, login, page, ip, now, seconds)
    return "200 OK", {"url": f"{base_url(cfg, site)}temucraft-login#t={token}", "expires": seconds}


def cookie_name(cfg, site):
    name = re.sub(r"[^A-Za-z0-9_]", "", cfg.get("COOKIE_NAME", "TemucraftWeb")) or "TemucraftWeb"
    return f"{name}_{site}"


def cookie_header(cfg, site, session, hours):
    _, _, _, path = sites_of(cfg)[site]
    parts = [f"{cookie_name(cfg, site)}={session}", f"Path={path}", f"Max-Age={hours * 3600}", "HttpOnly", "SameSite=Lax"]
    if on(cfg.get("COOKIE_SECURE", "1")):
        parts.append("Secure")
    return "; ".join(parts)


def redeem(cfg, store, site, token, ip, now):
    """(status, body, extra headers) for the token page's POST."""
    if site not in sites_of(cfg):
        return "500 Internal Server Error", {"error": "this site is not in SITES"}, []
    hours = number(cfg, "SESSION_HOURS", 12)
    got = store.redeem(token, site, ip, now, hours, on(cfg.get("TOKEN_SAME_IP", "0")))
    if not got:
        return "403 Forbidden", {"error": "token"}, []
    session, page, login = got
    return "200 OK", {"next": page}, [("Set-Cookie", cookie_header(cfg, site, session, hours))]


def session_map(cfg, site, stdin=sys.stdin, stdout=sys.stdout, clock=time.time):
    """The RewriteMap prg loop: one cookie value per line in, "ok" or "NULL" per line out. Never stops on an error."""
    store = None
    cache = {}
    for line in stdin:
        value = line.strip()
        answer = "NULL"
        try:
            now = int(clock())
            hit = cache.get(value)
            if hit and hit[1] > now:
                answer = hit[0]
            elif SECRET.match(value):
                store = store or Store(cfg["WEB_LOGIN_DB"])
                answer = "ok" if store.alive(value, site, now) else "NULL"
                if len(cache) > 1000:
                    cache.clear()
                cache[value] = (answer, now + MAP_CACHE_SECONDS)
        except Exception as error:      # a locked or missing file: no session now; try again on the next line
            print(f"web-login map: {type(error).__name__}", file=sys.stderr)
            try:
                if store:
                    store.close()
            except Exception:
                pass
            store = None
        stdout.write(answer + "\n")
        stdout.flush()


PAGE = """<!DOCTYPE html>
<html lang="en"><head><meta charset="utf-8"><meta name="referrer" content="no-referrer">
<meta name="viewport" content="width=device-width, initial-scale=1"><title>Temucraft</title>
<style>body{background:#111;color:#ddd;font:15px sans-serif;display:flex;align-items:center;justify-content:center;height:90vh}</style>
</head><body><p id="m">Logging you in...</p>
<noscript><p>This page needs JavaScript. You can also log in with the site's username and password.</p></noscript>
<script>
(function () {
  var m = document.getElementById("m");
  var t = (location.hash.match(/[#&]t=([A-Za-z0-9_-]+)/) || [])[1];
  history.replaceState(null, "", location.pathname);   // the token leaves the address bar and the history
  if (!t) { m.textContent = "This link has no login in it. Open the site from the launcher again."; return; }
  fetch(location.pathname, { method: "POST", credentials: "same-origin", cache: "no-store",
    headers: { "Content-Type": "application/x-www-form-urlencoded" }, body: "t=" + encodeURIComponent(t) })
    .then(function (r) { return r.json().then(function (j) { return { ok: r.ok, j: j }; }); })
    .then(function (a) {
      if (a.ok && a.j.next && a.j.next.charAt(0) === "/" && a.j.next.charAt(1) !== "/") location.replace(a.j.next);
      else m.textContent = "This link was used already or is too old (it works once, for a minute). Open the site from the launcher again.";
    })
    .catch(function () { m.textContent = "The login didn't work. Open the site from the launcher again."; });
})();
</script></body></html>
"""


def read_form():
    try:
        length = int(os.environ.get("CONTENT_LENGTH") or 0)
    except ValueError:
        length = 0
    if length <= 0 or length > 4096:
        return {}
    body = sys.stdin.buffer.read(length).decode("utf-8", "replace")
    return {k: v[0] for k, v in urllib.parse.parse_qs(body, keep_blank_values=True).items()}


def answer(status, body, headers=(), content_type="application/json; charset=utf-8"):
    data = body.encode("utf-8") if isinstance(body, str) else json.dumps(body, separators=(",", ":")).encode("utf-8")
    out = f"Status: {status}\r\nContent-Type: {content_type}\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\n"
    for name, value in headers:
        out += f"{name}: {value}\r\n"
    sys.stdout.write(out + f"Content-Length: {len(data)}\r\n\r\n")
    sys.stdout.flush()
    sys.stdout.buffer.write(data)
    sys.stdout.flush()


def cgi(cfg):
    method = os.environ.get("REQUEST_METHOD", "GET")
    site = os.environ.get("TEMUCRAFT_WEB_SITE", "").strip()
    ip = os.environ.get("REMOTE_ADDR", "")
    now = int(time.time())
    if site:
        # 2. the token page on a site
        if method in ("GET", "HEAD"):
            answer("200 OK", PAGE, [("X-Frame-Options", "DENY")], "text/html; charset=utf-8")
            return
        if method != "POST":
            answer("405 Method Not Allowed", {"error": "GET or POST only"})
            return
        store = Store(cfg["WEB_LOGIN_DB"])
        try:
            status, body, headers = redeem(cfg, store, site, read_form().get("t", ""), ip, now)
        finally:
            store.close()
        if status.startswith("200"):
            print(f"web-login: session started on {site}", file=sys.stderr)
        answer(status, body, headers)
        return
    # 1. the launcher asks for a link (Apache checked the IP and the launcher login first)
    login = os.environ.get("REMOTE_USER", "")
    if not login:
        answer("403 Forbidden", {"error": "not logged in"})   # never make a link without Apache's login check
        return
    if method != "POST":
        answer("405 Method Not Allowed", {"error": "POST action=link&url=..."})
        return
    form = read_form()
    if form.get("action") != "link":
        answer("400 Bad Request", {"error": "action=link"})
        return
    store = Store(cfg["WEB_LOGIN_DB"])
    try:
        status, body = link(cfg, store, login, form.get("url", ""), ip, now)
    finally:
        store.close()
    if status.startswith("200"):
        print(f"web-login: link for {site_for(cfg, form.get('url', ''))[0]} made for launcher login {login}", file=sys.stderr)
    answer(status, body)


# ------------------------------------------------------------------------------------------------ checks
def self_test():
    import io
    import tempfile

    def check(ok, what):
        if not ok:
            raise SystemExit(f"FAILED: {what}")

    folder = tempfile.mkdtemp()
    cfg = {"SITES": "aowow=https://DB.example.com:4002/, register=https://files.example.com:4000/signup, bad name=x, "
                    "web=http://example.org/",
           "WEB_LOGIN_DB": os.path.join(folder, "w.sqlite"), "TOKEN_SECONDS": "60", "SESSION_HOURS": "12",
           "COOKIE_NAME": "TemucraftWeb", "COOKIE_SECURE": "1", "TOKEN_SAME_IP": "0"}
    check(set(sites_of(cfg)) == {"aowow", "register", "web"}, "sites parsed, bad ones skipped")
    check(site_for(cfg, "https://db.example.com:4002/?item=19019") == ("aowow", "/?item=19019"), "page under a site")
    check(site_for(cfg, "https://db.example.com:4002") == ("aowow", "/"), "site root")
    check(site_for(cfg, "https://db.example.com:4003/") is None, "other port")
    check(site_for(cfg, "http://db.example.com:4002/") is None, "other scheme")
    check(site_for(cfg, "https://evil.example.com:4002/") is None, "other host")
    check(site_for(cfg, "https://files.example.com:4000/other") is None, "outside the site's path")
    check(site_for(cfg, "https://files.example.com:4000/signup/step2") == ("register", "/signup/step2"), "under the path")
    check(site_for(cfg, "https://user:pw@db.example.com:4002/") is None, "no credentials in the address")
    check(site_for(cfg, "javascript:alert(1)") is None, "not http")
    check(site_for(cfg, "http://example.org/") == ("web", "/"), "default port")
    check(not safe_page("//evil.example.com/") and not safe_page("/a\\b") and not safe_page("/a b") and safe_page("/a?b=c"), "page rules")

    store = Store(cfg["WEB_LOGIN_DB"])
    status, body = link(cfg, store, "friend", "https://db.example.com:4002/?npc=448", "203.0.113.5", 1000)
    check(status.startswith("200") and body["url"].startswith("https://db.example.com:4002/temucraft-login#t="), "link made")
    token = body["url"].split("#t=", 1)[1]
    check(SECRET.match(token) is not None and body["expires"] == 60, "token shape")
    check(token not in json.dumps(store.db.execute("SELECT * FROM tokens").fetchall()), "only the hash is stored")
    check(link(cfg, store, "friend", "https://example.net/", "203.0.113.5", 1000)[0].startswith("404"), "unknown site refused")
    check(redeem(cfg, store, "register", token, "203.0.113.5", 1010)[0].startswith("403"), "token of another site")
    check(redeem(cfg, store, "aowow", token, "203.0.113.5", 1061)[0].startswith("403"), "expired after 60 s")
    status, body = link(cfg, store, "friend", "https://db.example.com:4002/?npc=448", "203.0.113.5", 2000)
    token = body["url"].split("#t=", 1)[1]
    status, body, headers = redeem(cfg, store, "aowow", token, "198.51.100.7", 2030)
    check(status.startswith("200") and body == {"next": "/?npc=448"}, "token used, page to open")
    cookie = headers[0][1]
    check(headers[0][0] == "Set-Cookie" and cookie.startswith("TemucraftWeb_aowow=") and "HttpOnly" in cookie
          and "Secure" in cookie and "SameSite=Lax" in cookie and "Max-Age=43200" in cookie and "Path=/" in cookie, "cookie")
    session = cookie.split(";", 1)[0].split("=", 1)[1]
    check(redeem(cfg, store, "aowow", token, "198.51.100.7", 2031)[0].startswith("403"), "single use")
    check(store.alive(session, "aowow", 2040) and not store.alive(session, "register", 2040), "session per site")
    check(not store.alive(session, "aowow", 2030 + 12 * 3600), "session ends")
    check(not store.alive("x" * 10, "aowow", 2040) and not store.alive("", "aowow", 2040), "bad session values")
    cfg["TOKEN_SAME_IP"] = "1"
    token = link(cfg, store, "friend", "https://db.example.com:4002/", "203.0.113.5", 3000)[1]["url"].split("#t=", 1)[1]
    check(redeem(cfg, store, "aowow", token, "198.51.100.7", 3001)[0].startswith("403"), "same IP: other IP refused")
    token = link(cfg, store, "friend", "https://db.example.com:4002/", "203.0.113.5", 3000)[1]["url"].split("#t=", 1)[1]
    check(redeem(cfg, store, "aowow", token, "::ffff:203.0.113.5", 3001)[0].startswith("200"), "same IP (IPv4-mapped)")
    cfg["COOKIE_SECURE"] = "0"
    token = link(cfg, store, "friend", "https://files.example.com:4000/signup", "203.0.113.5", 4000)[1]["url"].split("#t=", 1)[1]
    status, body, headers = redeem(cfg, store, "register", token, "203.0.113.5", 4001)
    check("Secure" not in headers[0][1] and "Path=/signup/" in headers[0][1] and body["next"] == "/signup", "site path cookie")

    out = io.StringIO()
    session_map(cfg, "aowow", io.StringIO(f"{session}\nnope\n\n{session}\n"), out, clock=lambda: 2050)
    check(out.getvalue() == "ok\nNULL\nNULL\nok\n", "session map answers one line per line")
    out = io.StringIO()
    session_map(cfg, "register", io.StringIO(f"{session}\n"), out, clock=lambda: 2050)
    check(out.getvalue() == "NULL\n", "session map: other site")
    check(store.revoke("friend") >= 1 and not store.alive(session, "aowow", 2050), "revoke")
    store.close()
    print("web-login self-test: all checks passed")


def main():
    if "--self-test" in sys.argv:
        self_test()
        return
    cfg = settings()
    if "--session-map" in sys.argv:
        at = sys.argv.index("--session-map")
        site = sys.argv[at + 1] if len(sys.argv) > at + 1 else ""
        if not SITE_NAME.match(site):
            raise SystemExit("--session-map SITE (a name from SITES)")
        session_map(cfg, site)
        return
    if "--sessions" in sys.argv or "--revoke" in sys.argv:
        store = Store(cfg["WEB_LOGIN_DB"])
        try:
            if "--revoke" in sys.argv:
                at = sys.argv.index("--revoke")
                who = sys.argv[at + 1] if len(sys.argv) > at + 1 else None
                print(f"{store.revoke(who)} session(s) ended")
            else:
                for site, login, count, until in store.counts(int(time.time())):
                    print(f"{site}: {login}: {count} session(s), the last until {time.strftime('%Y-%m-%d %H:%M', time.localtime(until))}")
        finally:
            store.close()
        return
    try:
        cgi(cfg)
    except Exception as error:
        # never the request body (the token): only what went wrong
        print(f"web-login: {type(error).__name__}: {error}", file=sys.stderr)
        answer("500 Internal Server Error", {"error": "web login failed"})


if __name__ == "__main__":
    main()
