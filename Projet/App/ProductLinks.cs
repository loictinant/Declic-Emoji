using System;
using System.ComponentModel;
using System.Diagnostics;

namespace DeclicEmoji
{
    internal static class ProductLinks
    {
        internal const string Website = "https://loic-apps.duckdns.org/index.html";
        internal const string GitHub = "https://github.com/loictinant/Declic-Emoji";
        internal const string Donation = "https://www.paypal.me/loic008";
        internal const string Store = "https://apps.microsoft.com/detail/9NRZPMLN57T9";
        internal const string StorePackage = "TINANTLOIC.DclicEmoji";

        internal static bool ShowStore(bool officialPackage)
        {
#if STORE_LISTING_LIVE
            return true;
#else
            return officialPackage;
#endif
        }
        internal static bool Open(string address)
        {
            try
            {
                Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });
                return true;
            }
            catch (Win32Exception) { return false; }
            catch (InvalidOperationException) { return false; }
        }
    }
}
