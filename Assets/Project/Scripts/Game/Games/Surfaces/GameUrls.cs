using System;

namespace Chang.Games.Surfaces
{
    public static class GameUrls
    {
        public const string HostMarker = "host=chang&v=1";

        public static string GetOrigin(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
                return null;

            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                return null;

            return uri.GetLeftPart(UriPartial.Authority);
        }

        public static string WithHostMarker(string url) => $"{StripFragment(url)}#{HostMarker}";

        public static string BuildNavigateUrl(string url, string token, string env, string returnUrl)
        {
            var fragment = $"{HostMarker}&token={Uri.EscapeDataString(token ?? "")}&env={Uri.EscapeDataString(env ?? "")}&return={Uri.EscapeDataString(returnUrl ?? "")}";
            return $"{StripFragment(url)}#{fragment}";
        }

        public static string BuildReturnUrl(string pageUrl, string gameId = null)
        {
            var page = StripFragment(pageUrl);
            return string.IsNullOrEmpty(gameId) ? $"{page}#games" : $"{page}#game={Uri.EscapeDataString(gameId)}";
        }

        private static string StripFragment(string url)
        {
            var index = url.IndexOf('#');
            return index < 0 ? url : url.Substring(0, index);
        }
    }
}
