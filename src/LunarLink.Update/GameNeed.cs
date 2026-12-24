// The game version an update needs. A build compiled against a newer Moon Sweepers can fail on an older one (the game's
// types it uses may not be there yet), so an update can say the oldest game it runs on, and the updater won't install
// it on an older game: its state is "needs game" and the reason names both versions.
//   a GitHub release (LunarLink's own, or a plugin's "github:" feed)  a line in its notes:
//                                                                       Needs Moon Sweepers 1.1.2 or later.
//   an update file (a plugin's https:// feed)                         "game": "1.1.2" (else the same line in its notes)
//   the module channel (modules.json)                                 "game": "1.1.2"
// Nothing said, or a version that can't be read (the game's or the update's): nothing is held back.
using System;
using System.Text.RegularExpressions;

namespace LunarLink
{
    static class GameNeed
    {
        // the running game's version (Application.version), read on the main thread when a check starts
        internal static string Game = "?";

        internal static void Read()
        {
            try { Game = UnityEngine.Application.version; } catch (Exception caught) { Quiet.Note(caught); }
        }

        static readonly Regex Line = new Regex(@"Needs Moon Sweepers (\d+(?:\.\d+){1,3}) or later", RegexOptions.IgnoreCase);

        // the version a release's notes ask for, or null
        internal static string FromNotes(string notes)
        {
            var m = notes == null ? null : Line.Match(notes);
            return m != null && m.Success ? m.Groups[1].Value : null;
        }

        // why this game can't take the update ("Crew Tools 1.3.0 needs ..."), or null when it can
        internal static string Refuses(string needs, string what)
        {
            if (needs == null || !Version.TryParse(needs, out var need) || !Version.TryParse(Game, out var game) || game >= need) return null;
            return what + " needs Moon Sweepers " + needs + " or later, and this game is " + Game + ": update the game in Steam first";
        }
    }
}
