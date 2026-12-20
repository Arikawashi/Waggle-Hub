// Discord page. The webhook link and bot token are secrets:
// they are never shown unless the eye is pressed, never logged, and sent only to Discord. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using WaggleHub.Infrastructure;
using WaggleHub.Services;

namespace WaggleHub.ViewModels {
    public sealed class PhoneCommand { public string Code { get; set; } public string Text { get; set; } }

    public sealed class DiscordViewModel : ObservableObject {
        readonly SettingsStore _store;
        readonly Action<string, string> _toast;
        readonly Func<bool> _locked;
        DispatcherTimer _watch;
        DateTime _watchEnd;

        static readonly string[][] Commands = {
            new[] { "start", "Start the macro (same as F1)" }, new[] { "pause", "Pause or resume (F2)" }, new[] { "stop", "Stop the macro (F3)" },
            new[] { "screenshot", "Sends a picture of all your screens, not only the game" }, new[] { "rejoin", "Close Roblox and join again" },
            new[] { "planters", "Planters and when they are ready" }, new[] { "timers", "When each task is next due" }, new[] { "log", "Sends the engine log" },
            new[] { "help", "Every command" } };

        public DiscordViewModel(SettingsStore store, Action<string, string> toast, Func<bool> locked) {
            _store = store; _toast = toast; _locked = locked;
            ConnectCommand = new RelayCommand(StartWatch, () => _watch == null);
            OpenDiscordCommand = new RelayCommand(() => {
                try { Process.Start(new ProcessStartInfo("discord://-/channels/@me") { UseShellExecute = true })?.Dispose(); }
                catch { Process.Start(new ProcessStartInfo("https://discord.com/app") { UseShellExecute = true })?.Dispose(); }
            });
            DisconnectCommand = new RelayCommand(Disconnect);
            TestMessageCommand = new RelayCommand(async () => await SendTest());
            TestReportCommand = new RelayCommand(SendTestReport);
            // these change what the connect card and the command list show
            foreach (var k in new[] { "DiscordCheck", "DiscordMode", "Webhook", "commandPrefix" })
                _store.For("Status", k).PropertyChanged += (s, e) => Refresh();
            Refresh();
        }

        // ---------------------------------------------------------------- connect card
        public Badge Status { get; } = new Badge();
        string _detail = "", _connectText = "Connect", _msg = "", _msgKind = "muted";
        bool _connected, _brand = true;
        public string Detail { get => _detail; private set => Set(ref _detail, value); }
        public string ConnectText { get => _connectText; private set => Set(ref _connectText, value); }
        public bool Connected { get => _connected; private set { if (Set(ref _connected, value)) OnPropertyChanged(nameof(ShowSteps)); } }
        public bool ShowSteps => !_connected;
        /// <summary>Name it "Waggle Hub" with the Waggle Hub picture.</summary>
        public bool Brand { get => _brand; set => Set(ref _brand, value); }
        public string Message { get => _msg; private set { if (Set(ref _msg, value)) OnPropertyChanged(nameof(HasMessage)); } }
        public string MessageKind { get => _msgKind; private set => Set(ref _msgKind, value); }
        public bool HasMessage => !string.IsNullOrEmpty(_msg);

        public List<PhoneCommand> PhoneCommands { get; private set; }
        public bool WebhookMode { get; private set; }

        public ICommand ConnectCommand { get; }
        public ICommand OpenDiscordCommand { get; }
        public ICommand DisconnectCommand { get; }
        public ICommand TestMessageCommand { get; }
        public ICommand TestReportCommand { get; }

        void Say(string text, string kind = "muted") { Message = text; MessageKind = kind; }

        /// <summary>Port of Update-DiscordConnectCard and Update-PhoneCommands.</summary>
        public void Refresh() {
            bool on = _store.Get("Status", "DiscordCheck") == "1";
            string mode = _store.Get("Status", "DiscordMode");
            bool hasHook = DiscordClient.WebhookFrom(_store.Get("Status", "Webhook")) != null;
            if (on && mode == "1") { Status.Show("Bot mode", "info"); Detail = "Using a bot (set up below). Connect switches to the simpler webhook."; }
            else if (on && hasHook) {
                Status.Show("Connected", "ok");
                var parts = new List<string>();
                var name = _store.Get("Discord", "WebhookName", "Launcher"); var ch = _store.Get("Discord", "ChannelID", "Launcher"); var at = _store.Get("Discord", "ConnectedAt", "Launcher");
                if (!string.IsNullOrEmpty(name)) parts.Add($"Posting as '{name}'");
                if (!string.IsNullOrEmpty(ch)) parts.Add("channel " + ch);
                if (!string.IsNullOrEmpty(at)) parts.Add("since " + at);
                Detail = parts.Count > 0 ? string.Join("  ·  ", parts) : "A webhook is saved.";
            }
            else if (hasHook) { Status.Show("Turned off", "warn"); Detail = "A webhook is saved but \"Use Discord\" is off."; }
            else { Status.Show("Not connected", "muted"); Detail = "Three steps, about a minute."; }
            Connected = on && hasHook && mode != "1";
            ConnectText = Connected ? "Connect another channel" : "Connect";

            var pre = _store.Get("Status", "commandPrefix"); if (string.IsNullOrEmpty(pre)) pre = "?";
            var list = new List<PhoneCommand>();
            foreach (var c in Commands) list.Add(new PhoneCommand { Code = pre + c[0], Text = c[1] });
            PhoneCommands = list; OnPropertyChanged(nameof(PhoneCommands));
            WebhookMode = mode != "1"; OnPropertyChanged(nameof(WebhookMode));
        }

        static string Clipboard() { try { return System.Windows.Clipboard.ContainsText() ? System.Windows.Clipboard.GetText() : ""; } catch { return ""; } }

        /// <summary>Connect: use a webhook link already on the clipboard, or wait (3 minutes at most) for one to be copied.</summary>
        void StartWatch() {
            if (_locked()) { _toast("Stop the macro first: settings are never changed while it runs.", "warn"); return; }
            var u = DiscordClient.WebhookFrom(Clipboard());
            if (u != null) { _ = Connect(u); return; }
            StopWatch();
            _watchEnd = DateTime.Now.AddMinutes(3);
            _watch = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
            _watch.Tick += (s, e) => {
                if (DateTime.Now > _watchEnd) { StopWatch(); Say("Stopped waiting. Press Connect again once you have copied the webhook link.", "warn"); return; }
                var link = DiscordClient.WebhookFrom(Clipboard());
                if (link != null) _ = Connect(link);
            };
            _watch.Start();
            CommandManager.InvalidateRequerySuggested();
            Say("Waiting for the link... In Discord press \"Copy Webhook URL\" (up to 3 minutes).", "info");
        }

        void StopWatch() { if (_watch != null) { _watch.Stop(); _watch = null; CommandManager.InvalidateRequerySuggested(); } }

        async System.Threading.Tasks.Task Connect(string url) {
            StopWatch();
            if (_locked()) { _toast("Stop the macro first: settings are never changed while it runs.", "warn"); return; }
            Say("Checking the link with Discord...", "info");
            Dictionary<string, object> wh;
            try { wh = await DiscordClient.Send("GET", url); }
            catch { Say("Discord did not accept that link (it may have been deleted). Copy the webhook URL again.", "err"); return; }
            if (Brand) {
                var body = new Dictionary<string, object> { ["name"] = "Waggle Hub" };
                var png = Path.Combine(Paths.Root, @"assets\icon.png");
                if (File.Exists(png)) body["avatar"] = "data:image/png;base64," + Convert.ToBase64String(File.ReadAllBytes(png));
                try { wh = await DiscordClient.Send("PATCH", url, body) ?? wh; } catch { App.Log("Discord: could not rename the webhook (kept its name)"); }
            }
            // save only these keys now (other unsaved changes on the page stay unsaved)
            string m;
            if (!_store.WriteNow("Status", "DiscordCheck", "1", "Main", out m)) { _toast(m, "warn"); Say("", "muted"); return; }
            _store.WriteNow("Status", "DiscordMode", "0", "Main", out m);
            _store.WriteNow("Status", "Webhook", url, "Main", out m);
            _store.WriteNow("Discord", "WebhookName", Str(wh, "name"), "Launcher", out m);
            _store.WriteNow("Discord", "ChannelID", Str(wh, "channel_id"), "Launcher", out m);
            _store.WriteNow("Discord", "ConnectedAt", DateTime.Now.ToString("yyyy-MM-dd HH:mm"), "Launcher", out m);
            App.Log("Discord webhook connected");
            if (_store.EngineOpen()) _store.RestartEngine();
            Say("", "muted");
            var hello = new Dictionary<string, object> { ["embeds"] = new object[] { new Dictionary<string, object> {
                ["title"] = "Waggle Hub is connected",
                ["description"] = $"Status messages and the hourly honey report will be posted in this channel.\nConnected from the launcher at {DateTime.Now:HH:mm}.",
                ["color"] = 16103739 } } };
            bool posted = true;
            try { await DiscordClient.Send("POST", url + "?wait=true", hello); } catch { posted = false; }
            Refresh();
            if (posted) _toast("Discord connected. A message was posted in your channel.", "ok");
            else _toast("Saved, but the hello message could not be posted. Try \"Send test message\".", "warn");
        }

        static string Str(Dictionary<string, object> d, string k) => d != null && d.TryGetValue(k, out var v) && v != null ? v.ToString() : "";

        void Disconnect() {
            if (_locked()) { _toast("Stop the macro first: settings are never changed while it runs.", "warn"); return; }
            StopWatch();
            _store.WriteNow("Status", "DiscordCheck", "0", "Main", out _);
            _store.WriteNow("Status", "Webhook", "", "Main", out _);
            foreach (var k in new[] { "WebhookName", "ChannelID", "ConnectedAt" }) _store.WriteNow("Discord", k, "", "Launcher", out _);
            App.Log("Discord webhook disconnected");
            if (_store.EngineOpen()) _store.RestartEngine();
            Refresh();
            _toast("Discord disconnected. The webhook itself still exists in your Discord channel settings.", "ok");
        }

        /// <summary>Posts one message with the saved settings.</summary>
        async System.Threading.Tasks.Task SendTest() {
            var msg = new Dictionary<string, object> { ["content"] = $"Waggle Hub test message from the launcher ({DateTime.Now:HH:mm:ss})." };
            try {
                if (_store.Saved("Status", "DiscordMode") == "1") {
                    var token = _store.Saved("Status", "BotToken"); var ch = _store.Saved("Status", "MainChannelID");
                    if (string.IsNullOrEmpty(token) || string.IsNullOrEmpty(ch)) { _toast("Enter the bot token and main channel ID first.", "warn"); return; }
                    await DiscordClient.Send("POST", $"https://discord.com/api/v10/channels/{ch}/messages", msg, token);
                } else {
                    var url = _store.Saved("Status", "Webhook");
                    if (!DiscordClient.LooksLikeWebhook(url)) { _toast("Enter a Discord webhook URL first (https://discord.com/api/webhooks/...).", "warn"); return; }
                    await DiscordClient.Send("POST", url, msg);
                }
                _toast("Test message sent. Check your Discord channel.", "ok");
            } catch (Exception ex) { _toast("Discord did not accept it: " + ex.Message, "error"); }
        }

        /// <summary>One hourly report built from about a minute of live game data, marked as a test.</summary>
        void SendTestReport() {
            if (_store.Get("Status", "DiscordCheck") != "1") { _toast("Turn on \"Use Discord\" and save first.", "warn"); return; }
            if (_store.Get("Status", "DiscordMode") == "1") {
                if (string.IsNullOrEmpty(_store.Get("Status", "BotToken")) || (string.IsNullOrEmpty(_store.Get("Status", "ReportChannelID")) && string.IsNullOrEmpty(_store.Get("Status", "MainChannelID")))) { _toast("Enter the bot token and a channel ID first.", "warn"); return; }
            } else if (!DiscordClient.LooksLikeWebhook(_store.Get("Status", "Webhook"))) { _toast("Enter a Discord webhook URL first.", "warn"); return; }
            if (Process.GetProcessesByName("RobloxPlayerBeta").Length == 0) { _toast("Open Roblox first: the report reads the game.", "warn"); return; }
            var exe = Path.Combine(Paths.Engine, @"runtime\AutoHotkey64.exe"); var sm = Path.Combine(Paths.Engine, @"services\StatMonitor.ahk");
            Process.Start(new ProcessStartInfo(exe, $"/script \"{sm}\" \"1.1.2\" test-report") { WorkingDirectory = Paths.Engine, UseShellExecute = false })?.Dispose();
            _toast("Reading the game for about a minute, then posting a test report.", "info");
        }
    }
}
