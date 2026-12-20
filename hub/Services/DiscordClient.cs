// Talks to Discord for the hub. Webhook links and bot tokens are never logged. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;

namespace WaggleHub.Services {
    public static class DiscordClient {
        static readonly Regex Hook = new Regex(@"https://(?:(?:canary|ptb)\.)?discord(?:app)?\.com/api(?:/v\d+)?/webhooks/(\d+)/([\w-]+)");
        static readonly Regex Valid = new Regex(@"^https://(\w+\.)?discord(app)?\.com/api/webhooks/");
        static HttpClient _http;

        /// <summary>A webhook link found in text, rewritten to the plain discord.com form; null when there is none.</summary>
        public static string WebhookFrom(string text) {
            if (string.IsNullOrEmpty(text)) return null;
            var m = Hook.Match(text);
            return m.Success ? $"https://discord.com/api/webhooks/{m.Groups[1].Value}/{m.Groups[2].Value}" : null;
        }
        public static bool LooksLikeWebhook(string url) => !string.IsNullOrEmpty(url) && Valid.IsMatch(url);

        static HttpClient Http {
            get {
                if (_http != null) return _http;
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                _http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
                _http.DefaultRequestHeaders.UserAgent.ParseAdd("WaggleHub");
                return _http;
            }
        }

        /// <summary>Sends one request; returns the parsed JSON object (or null for an empty answer). Throws on a refusal.</summary>
        public static async Task<Dictionary<string, object>> Send(string method, string url, object body = null, string botToken = null) {
            using (var req = new HttpRequestMessage(new HttpMethod(method), url)) {
                if (body != null) req.Content = new StringContent(ToJson(body), Encoding.UTF8, "application/json");
                if (botToken != null) req.Headers.TryAddWithoutValidation("Authorization", "Bot " + botToken);
                using (var res = await Http.SendAsync(req).ConfigureAwait(false)) {
                    if (!res.IsSuccessStatusCode) throw new HttpRequestException($"Discord answered {(int)res.StatusCode} {res.ReasonPhrase}");
                    var text = await res.Content.ReadAsStringAsync().ConfigureAwait(false);
                    return string.IsNullOrWhiteSpace(text) ? null : TopStrings(text);
                }
            }
        }

        /// <summary>Writes dictionaries, lists, strings, numbers and booleans as JSON (all the hub sends).</summary>
        public static string ToJson(object o) {
            var sb = new StringBuilder(); Write(sb, o); return sb.ToString();
        }
        static void Write(StringBuilder sb, object o) {
            switch (o) {
                case null: sb.Append("null"); break;
                case string str: Str(sb, str); break;
                case bool b: sb.Append(b ? "true" : "false"); break;
                case IDictionary<string, object> d:
                    sb.Append('{'); bool first = true;
                    foreach (var kv in d) { if (!first) sb.Append(','); first = false; Str(sb, kv.Key); sb.Append(':'); Write(sb, kv.Value); }
                    sb.Append('}'); break;
                case IEnumerable list:
                    sb.Append('['); bool f = true;
                    foreach (var x in list) { if (!f) sb.Append(','); f = false; Write(sb, x); }
                    sb.Append(']'); break;
                default: sb.Append(Convert.ToString(o, CultureInfo.InvariantCulture)); break;
            }
        }
        static void Str(StringBuilder sb, string s) {
            sb.Append('"');
            foreach (var ch in s) {
                switch (ch) {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default: if (ch < ' ') sb.Append("\\u").Append(((int)ch).ToString("x4")); else sb.Append(ch); break;
                }
            }
            sb.Append('"');
        }

        static readonly Regex TopString = new Regex("\"(name|channel_id|id)\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
        /// <summary>The few string fields the hub reads from Discord's answer (name, channel_id, id), first match each.</summary>
        public static Dictionary<string, object> TopStrings(string json) {
            var d = new Dictionary<string, object>();
            foreach (Match m in TopString.Matches(json))
                if (!d.ContainsKey(m.Groups[1].Value)) d[m.Groups[1].Value] = Regex.Unescape(m.Groups[2].Value);
            return d;
        }
    }
}
