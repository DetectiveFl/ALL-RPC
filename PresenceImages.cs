using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;

using System.Windows.Automation;

using System.Text.RegularExpressions;



namespace RpcAll;



public static class PresenceImages

{

    private static readonly Dictionary<string,string> Domains = new(StringComparer.OrdinalIgnoreCase)

    {

        ["devenv"]="visualstudio.microsoft.com", ["code"]="code.visualstudio.com",

        ["chrome"]="google.com", ["msedge"]="microsoft.com", ["firefox"]="mozilla.org",

        ["winword"]="microsoft.com", ["excel"]="microsoft.com", ["powerpnt"]="microsoft.com",

        ["discord"]="discord.com", ["obs64"]="obsproject.com", ["steam"]="store.steampowered.com",

        ["spotify"]="spotify.com", ["notepad"]="microsoft.com", ["explorer"]="microsoft.com",

        ["brave"]="brave.com", ["opera"]="opera.com", ["blender"]="blender.org",

        ["photoshop"]="adobe.com", ["figma"]="figma.com", ["telegram"]="telegram.org"

    };

    public static bool IsBrowser(string process) => process.ToLowerInvariant() is "chrome" or "msedge" or "firefox" or "brave" or "opera" or "vivaldi" or "chromium";

    public static string? BrowserUrl(IntPtr hwnd)

    {

        try

        {

            var root = AutomationElement.FromHandle(hwnd);

            var edits = root.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit));

            foreach (AutomationElement edit in edits)

            {

                string label = edit.Current.Name.ToLowerInvariant();

                if (!label.Contains("address") && !label.Contains("url") && !label.Contains("адрес") && !label.Contains("search or enter")) continue;

                if (!edit.TryGetCurrentPattern(ValuePattern.Pattern, out object pattern)) continue;

                string value = ((ValuePattern)pattern).Current.Value.Trim();

                if (value.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || value.StartsWith("http://", StringComparison.OrdinalIgnoreCase))

                    if (Uri.TryCreate(value, UriKind.Absolute, out var u) && !string.IsNullOrEmpty(u.Host)) return value;

                if (Regex.IsMatch(value, @"^[a-zA-Z0-9-]+(?:\.[a-zA-Z0-9-]+)+(?:/|$)") &&

                    Uri.TryCreate("https://" + value, UriKind.Absolute, out var bare)) return bare.AbsoluteUri;

            }

        }

        catch { }

        return null;

    }

    public static string? ImageFor(string process, string? url, string fallback)

    {

        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == "https" || uri.Scheme == "http"))

        {

            string host = uri.IdnHost.ToLowerInvariant();

            if (host == "youtube.com" || host.EndsWith(".youtube.com") || host == "youtu.be")

            {

                string? video = null;

                if (host == "youtu.be") video = uri.AbsolutePath.Trim('/').Split('/')[0];

                else if (uri.AbsolutePath == "/watch")

                    video = uri.Query.TrimStart('?').Split('&').Select(x => x.Split('=', 2)).FirstOrDefault(x => x.Length == 2 && x[0] == "v")?.ElementAtOrDefault(1);

                else

                {

                    var parts = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);

                    if (parts.Length >= 2 && parts[0] is "shorts" or "live" or "embed") video = parts[1];

                }

                if (video != null && Regex.IsMatch(video, @"^[A-Za-z0-9_-]{11}$"))

                    return "https://i.ytimg.com/vi/" + video + "/hqdefault.jpg";

            }

            if (host.Length <= 253 && host.Contains('.') && Uri.CheckHostName(host) == UriHostNameType.Dns)

                return Favicon(host);

        }

        if (Domains.TryGetValue(process, out var domain)) return Favicon(domain);

        return string.IsNullOrWhiteSpace(fallback) ? null : fallback.Trim();

    }

    private static string Favicon(string domain) => "https://www.google.com/s2/favicons?domain=" + Uri.EscapeDataString(domain) + "&sz=128";

}

