// Phone / second PC: a small web page on the home network to watch and control the macro.
// Off by default (Tools). Needs the 6-digit PIN shown on the Tools page; after 10 wrong PINs in 10 minutes every
// request is refused until those 10 minutes are over. Plain TCP (no admin rights or URL reservation), handled on the
// hub's UI thread a request at a time every 150 ms, so nothing here runs in the background. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Threading;

namespace WaggleHub.Services {
    public sealed class RemoteReply { public string Status, Type; public byte[] Body; }

    public sealed class RemoteServer {
        readonly SettingsStore _store;
        readonly Func<MacroState> _state;
        readonly Action<int> _command;   // 1 start, 2 pause, 3 stop (the same path as the hub's buttons)
        TcpListener _listener;
        DispatcherTimer _timer;
        readonly List<DateTime> _bad = new List<DateTime>();
        static readonly Random Rng = new Random();

        public RemoteServer(SettingsStore store, Func<MacroState> state, Action<int> command) { _store = store; _state = state; _command = command; }

        public string LastError { get; private set; } = "";
        public bool Listening => _listener != null;
        public int Port { get; private set; }

        /// <summary>On, a 6-digit PIN (made the first time) and the port (8765 unless set).</summary>
        public (bool On, string Pin, int Port) Settings() {
            var pin = _store.Get("Launcher", "RemotePin", "Launcher");
            if (!Regex.IsMatch(pin ?? "", @"^\d{6}$")) {
                lock (Rng) pin = Rng.Next(0, 1000000).ToString("000000");
                _store.WriteNow("Launcher", "RemotePin", pin, "Launcher", out _);
            }
            if (!int.TryParse(_store.Get("Launcher", "RemotePort", "Launcher"), out var port) || port < 1024 || port > 65535) port = 8765;
            return (_store.Get("Launcher", "RemoteOn", "Launcher") == "1", pin, port);
        }

        /// <summary>Addresses other devices on the home network can use (IPv4, not loopback).</summary>
        public static List<string> Addresses() {
            try { return Dns.GetHostAddresses(Dns.GetHostName()).Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a)).Select(a => a.ToString()).ToList(); }
            catch { return new List<string>(); }
        }

        /// <summary>localOnly: this PC only (tests; no firewall question from Windows). port overrides the setting (tests).</summary>
        public bool Start(bool localOnly = false, int? port = null) {
            Stop();
            var cfg = Settings();
            Port = port ?? cfg.Port;
            try { _listener = new TcpListener(localOnly ? IPAddress.Loopback : IPAddress.Any, Port); _listener.Start(); }
            catch (Exception ex) { _listener = null; LastError = $"Could not open port {Port}: {ex.Message}"; App.Log("Remote: " + LastError); return false; }
            LastError = "";
            if (_timer == null) { _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) }; _timer.Tick += (s, e) => { try { Pending(); } catch (Exception ex) { App.Log("Remote: " + ex.Message); } }; }
            _timer.Start();
            App.Log($"Remote: listening on port {Port}{(localOnly ? " (this PC only)" : "")}");
            return true;
        }

        public void Stop() {
            _timer?.Stop();
            if (_listener != null) { try { _listener.Stop(); } catch { } _listener = null; App.Log("Remote: stopped"); }
        }

        void Pending() {
            int n = 0;
            while (_listener != null && _listener.Pending() && n < 4) {
                n++;
                using (var c = _listener.AcceptTcpClient()) Serve(c);
            }
        }

        void Serve(TcpClient client) {
            client.ReceiveTimeout = 1500; client.SendTimeout = 3000;
            var st = client.GetStream();
            var buf = new byte[8192]; var req = new StringBuilder();
            while (!req.ToString().Contains("\r\n\r\n") && req.Length < 16384) {
                int r; try { r = st.Read(buf, 0, buf.Length); } catch { break; }
                if (r <= 0) break;
                req.Append(Encoding.ASCII.GetString(buf, 0, r));
            }
            var resp = Respond(req.ToString());
            var head = Encoding.ASCII.GetBytes($"HTTP/1.1 {resp.Status}\r\nContent-Type: {resp.Type}\r\nContent-Length: {resp.Body.Length}\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n");
            try { st.Write(head, 0, head.Length); st.Write(resp.Body, 0, resp.Body.Length); } catch { }
        }

        static RemoteReply Reply(string status, string type, object body) =>
            new RemoteReply { Status = status, Type = type, Body = body as byte[] ?? Encoding.UTF8.GetBytes(body as string ?? "") };

        static readonly Regex First = new Regex(@"^(GET|POST) (/[^ ?]*)(\?\S*)? HTTP/1\.[01]$");

        /// <summary>Request text in, reply out (no network: the self-test calls this directly).</summary>
        public RemoteReply Respond(string req, DateTime? nowArg = null) {
            var first = (req ?? "").Split(new[] { "\r\n" }, StringSplitOptions.None)[0];
            var m = First.Match(first);
            if (!m.Success) return Reply("400 Bad Request", "text/plain", "Bad request");
            string method = m.Groups[1].Value, path = m.Groups[2].Value, query = m.Groups[3].Value;
            if (path == "/" && method == "GET") return Reply("200 OK", "text/html; charset=utf-8", RemotePage.Html);
            if (!path.StartsWith("/api/")) return Reply("404 Not Found", "text/plain", "Not found");

            // PIN check (header X-Pin), with a lock after 10 wrong tries in 10 minutes
            var now = nowArg ?? DateTime.Now;
            _bad.RemoveAll(t => t <= now.AddMinutes(-10));
            if (_bad.Count >= 10) return Reply("429 Too Many Requests", "application/json", "{\"error\":\"Too many wrong PINs. Try again in 10 minutes.\"}");
            var pm = Regex.Match(req, @"(?im)^X-Pin:\s*(\S+)\s*$");
            if ((pm.Success ? pm.Groups[1].Value : "") != Settings().Pin) { _bad.Add(now); return Reply("401 Unauthorized", "application/json", "{\"error\":\"Wrong PIN\"}"); }

            switch (path) {
                case "/api/status": return Reply("200 OK", "application/json", StatusJson());
                case "/api/shot": {
                    var rb = RobloxWindow.Find();
                    if (rb == null || Native.IsHungAppWindow(rb.Hwnd)) return Reply("404 Not Found", "text/plain", "No game picture");
                    using (var bmp = Native.CaptureWindow(rb.Hwnd)) {
                        if (bmp == null) return Reply("404 Not Found", "text/plain", "No game picture");
                        int w = Math.Min(960, bmp.Width), h = (int)(bmp.Height * (double)w / bmp.Width);
                        using (var small = new Bitmap(bmp, w, h)) using (var ms = new MemoryStream()) { small.Save(ms, ImageFormat.Jpeg); return Reply("200 OK", "image/jpeg", ms.ToArray()); }
                    }
                }
                case "/api/cmd": {
                    if (method != "POST") return Reply("405 Method Not Allowed", "text/plain", "Use POST");
                    var cm = Regex.Match(query, @"[?&]c=(start|pause|stop)\b");
                    if (!cm.Success) return Reply("400 Bad Request", "application/json", "{\"error\":\"Unknown command\"}");
                    var c = cm.Groups[1].Value;
                    var ua = Regex.Match(req, @"(?im)^User-Agent:\s*(.{0,60})");
                    App.Log($"Remote: {c} (from {(ua.Success ? ua.Groups[1].Value.Trim() : "a device")})");
                    _command(c == "start" ? 1 : c == "pause" ? 2 : 3);
                    return Reply("200 OK", "application/json", "{\"ok\":true,\"sent\":\"" + c + "\"}");
                }
            }
            return Reply("404 Not Found", "text/plain", "Not found");
        }

        static string Esc(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "");

        string StatusJson() {
            var st = _state();
            double G(string k) => _store.GetNumber("Status", k, 0);
            var inv = CultureInfo.InvariantCulture;
            var task = !string.IsNullOrEmpty(st?.Task) ? st.Task : st?.Error ?? "";
            int running = st?.BeganAt != null ? (int)(DateTime.Now - st.BeganAt.Value).TotalMinutes : 0;
            return "{\"state\":\"" + Esc(st?.State ?? "Unknown") + "\",\"task\":\"" + Esc(task) + "\",\"field\":\"" + Esc(st?.Field ?? "") + "\",\"running\":" + running
                + ",\"honeyHour\":" + G("WaggleHoneyPerHour").ToString(inv) + ",\"honeyRun\":" + G("WaggleSessionHoney").ToString(inv) + ",\"honey\":" + G("WaggleCurrentHoney").ToString(inv)
                + ",\"time\":\"" + DateTime.Now.ToString("HH:mm:ss") + "\"}";
        }
    }
}
