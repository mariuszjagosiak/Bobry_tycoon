using System;
using System.Security.Cryptography;
using System.Text;

namespace BeaverTown
{
    /// <summary>
    /// A check sum (HMAC-SHA256) as the last field of the save file (no Unity code). The key is inside the game,
    /// so this finds damage and simple editing by hand, it does not stop a determined cheater.
    /// </summary>
    public static class SaveSeal
    {
        /// <summary>The first save version that must have the check sum.</summary>
        public const int FirstSealedVersion = 10;

        static readonly byte[] Key = Encoding.UTF8.GetBytes("BeaverTown/save-seal/1:q7Zr2m-lodge-twig-9KpW");
        const string Start = ",\n  \"seal\": \"";
        const string End = "\"\n}\n";

        static string Sum(string text)
        {
            using (var hmac = new HMACSHA256(Key))
            {
                byte[] hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(text));
                return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
            }
        }

        /// <summary>Adds the check sum to a JSON object that ends with "\n}\n".</summary>
        public static string Seal(string json)
        {
            if (!json.EndsWith("\n}\n", StringComparison.Ordinal)) throw new ArgumentException("not a save text");
            string body = json.Substring(0, json.Length - 3);
            return body + Start + Sum(body) + End;
        }

        /// <summary>The text has a check sum and it fits.</summary>
        public static bool Verify(string sealedText)
        {
            if (sealedText == null || !sealedText.EndsWith(End, StringComparison.Ordinal)) return false;
            int at = sealedText.LastIndexOf(Start, StringComparison.Ordinal);
            if (at < 0) return false;
            int from = at + Start.Length, length = sealedText.Length - End.Length - from;
            return length == 64 && string.CompareOrdinal(sealedText.Substring(from, length), Sum(sealedText.Substring(0, at))) == 0;
        }
    }
}
