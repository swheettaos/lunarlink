# Changelog

Each release's section is its notes on the GitHub releases page (`tools/release.sh` copies it there). Only a release that
changes the core needs a game restart; modules and hot plugins always update in place.

## Unreleased

- **Checked against the game's patch notes for 1.0.7 to 1.1.2:**
  - `GET /game/mode`: play mode (Normal, Grind, Creative), difficulty and its price multiplier, moon size.
  - `GET /belts/marks`: the eight belt Marks (speed, capsules a minute, price per metre, unlocked or not); `/belts`
    gives each belt's Mark.
  - `/machines/recipes` and `/specs` cover every machine kind from the game's catalogue, built or not (crusher,
    furnace, forming press), with what each recipe takes and makes.
  - `GET /research/projects`: every research project, its needs, goods, time, unlocks and whether it's done.
  - Power for planning: `/power` gives every solar panel kind as 1.1 runs it (peak kW), the battery station (20 kWh)
    and the power pole (34 m reach); in `/power/nodes` batteries are their own role and each node gives its cable
    socket. The panel lookup is called through its native pointer with a plain buffer: the game writes a struct there,
    and through the interop wrapper it overwrote memory and crashed the game.
- **Fixed:** cargo names in `/silos`, `/research` and recipes failed whenever goods were present (the game's cargo is a
  byte).
- **`POST /recovery/remove`** (`?ids=` or `?all=1`): recovery boxes gone, their goods with them. Since Moon Sweepers 1.1.2 a
  removed machine's or robot's goods go into recovery boxes instead of loose capsules: a big teardown leaves hundreds.

## 1.5.0

- **Moon Sweepers 1.1.2's new systems in the API**, in three new groups:
  - Storage: `GET /silos` (what each silo holds, slot by slot, what it sends out, why it's waiting) with `POST /silos/set`
    (hold, output), and `GET /sorters` (each output's port and filter, what it's stuck on) with `POST /sorters/set`.
  - Machines: `GET /machines` (recipe, on/off, progress, status, belt speed, last minute's output) with
    `POST /machines/set` (off, recipe), and `GET /machines/recipes`.
  - Progress: `GET /research` (the project running, seconds left, queue, banked goods), `GET /phases` (the second phase,
    each player's step) and `GET /recovery` (recovery boxes waiting).
  - More: `GET /machines/history` (a machine's meter: kg made against what it could have, and seconds producing,
    starved, blocked, unpowered or off), `GET /power/nodes` (each grid's poles, panels, stations and machines and the
    cables between them) and `GET /power/history` (a grid's readings through the day), `GET /freight` and
    `GET /milestones` (every goal with your progress, and the team milestones).
  - `/belts` gives each belt's own speed, `/power` each grid's poles, stations and whether it has a source, and
    `/machines` each machine's condition.
- **Moon Sweepers 1.1.2.** The update renamed or reshaped game code LunarLink uses: catchers' "full" (`/catchers`,
  `/base/health`), removing structures (the game now asks who removes them), the belt speed in `/specs` (belts have their
  own speeds now; this is the game's standard one) and the Perf module's power linking. LunarLink 1.5.0 needs 1.1.2 or
  later, and the updater won't install it on an older game.
- **Updates made for a newer game wait for it.** A release, module or plugin update can name the oldest Moon Sweepers it
  runs on (a release's notes: "Needs Moon Sweepers 1.1.2 or later."; an update file or the module channel: `"game"`).
  On an older game the Updates tab says **needs a game update** and names both versions, and Update won't install it:
  update the game in Steam first. Plugin authors: see [Letting it update itself](docs/HOT_PLUGINS.md#letting-it-update-itself).

## 1.4.0

- **MoonFramework's save files are guarded** (only when MoonFramework is installed; without it nothing runs). MoonFramework
  0.7.8 could write a save slot's file from another world, or an empty one after a world was unloaded - leaving a
  friend's game emptied the player's own slot, and Quantum adapters came back as plain splitters. The new
  LunarLink.Framework module stops that write, keeps copies of each slot's file as it changes, and puts a wiped file back
  as its world loads (only when the world still holds the buildings the copy names, so a file emptied on purpose is
  left alone). Setting: `[Safety] Guard MoonFramework saves` (F9: Lunar Link MoonFramework Guard). Needs the new core.
- **Restart & Apply pops up when code changes on disk**, not only for settings: a normal plugin whose DLL (or a library
  in its folder) is newer than the running game, a new plugin copied into `BepInEx/plugins/`, or a new LunarLink core
  waiting to load. The row says "newer build from next start" or "on from next start"; the button shows on Mods (and on
  Updates for a core). Hot mods don't need it: they reload in place.
- **The fps fixes are settings in F9** (Hot Mods → Show → Lunar Link Performance → Settings), each with its own on/off
  switch and, where it takes one, its value: fast power linking; backing off refused offers, and how many frames;
  silencing far machines, and beyond how many metres. A change is in use at once. They're kept in
  `BepInEx/config/LunarLink.Perf.cfg`; the old `power_fix.txt`, `offer_backoff.txt` and `audio_far.txt` move in on
  the first start and are removed.
- **Performance timers count only the main thread.** Time a timed method spends on the game's worker threads (it builds
  dust meshes there) was added into the frame; it now shows apart, as `backgroundMs`.
- **More of Unity's own frame counters** in `GET /perf`: waiting for the frame rate limit (the game caps itself at 30 fps
  while its window isn't in front), audio, UI canvases, renderer updates, particles and the game's garbage collector.
- **Fixed: F9 rows sometimes drew narrow** (after Show / Hide of Lunar Link's modules, for example): a row's parts were
  found with a C# cast that fails once the game's garbage collector has run, so they weren't widened with the row.
- **F9's Rescan sits beside Support file**; on the right it covered the help button next to the title.
- **Fixed: after an update reloaded the Updates module, F9's Updates tab said "not checked".** The module now reloads
  itself last and checks again.

## 1.3.1

- **The F9 window is rebuilt** (Ty's rebuild) and fills the screen better. Four tabs: **Hot Mods** (was HOT PLUGINS),
  **Mods** (was BEPINEX PLUGINS), **API** and **Updates**. Every row opens with **+** to its details and buttons, one at
  a time; opening one scrolls just far enough to show it.
- **Plugin settings in the window:** **Settings** on a hot mod's or a normal plugin's row opens its config on a page of
  its own. A hot mod's **Reload** applies the changes at once; a normal plugin's wait for **Restart & Apply**.
- **Restart & Apply** saves, closes the game and starts it again, on Windows and under Proton (Linux, the Steam Deck).
  Under Proton it starts the game with Proton's own wine once the old one has closed, and writes what it did to
  `BepInEx/lunarlink-restart.log`.
- **API** groups the endpoints in a folder per path, named with the module or plugin that serves it.
- **Updates** lists what has an update first, with **Update** on its row and a count on the tab (**Updates ●2**);
  **Check for Updates** and **Check at Game Start** sit under the list.
- **Lunar Link Keybind** in the window sets the key that opens it; **Lunar Link Modules** shows or hides LunarLink's own
  modules.
- **No error is hidden any more:** where LunarLink ignores an error on purpose (a game call that isn't there yet, a
  best-effort cleanup), the first one at each place goes to the BepInEx log as "ignored at <file>:<line>", and the
  support file lists every place with a count (`logs/lunarlink-ignored.txt`).
- **Every JSON answer is written by one writer**, which puts in the commas, brackets and quotes itself. That fixed three
  answers that could come out as broken JSON: `/lobby` when a lobby key couldn't be read, `/base/health` when the robot
  map failed, and `/dev/call` when a call failed partway.
- Inside: `Hot.cs`, `Support.cs`, `Updater.cs` and the window are split by job, dead code is gone, and the wiki's Home
  page now takes its opening from the README.

This release changes the core, so it needs one restart.

## 1.3.0

- **Hot plugins can set up the world, like Mars Sweepers does,** and still reload mid-game (needs a restart once, for
  the core):
  - `static bool StartEarly => true` starts a hot plugin at game start, where BepInEx starts normal plugins, before any
    world, so its patches on world loading are in before a save loads.
  - `WorldLoaded()` is called each time a world has finished loading, and right after `Start()` when one is already
    loaded, so a copy reloaded mid-game sets the world up the way a fresh load does; `WorldUnloaded()` once it's gone.
  - A hot plugin may have **its own Unity types**: each later copy's are renamed (`WorldMarker_hot2`) by the Wrap
    module, anything of them left after `Stop()` is destroyed, and the old types are freed.
  - `samples/WorldHot` shows all three; the guide has a new section, *Plugins that set up the world*.
- **Save & reload:** a wrapped plugin waiting for the main menu (Mars Sweepers) reloads in one click: the game's own
  save, back to the menu, the reload, and your save loaded again through the menu's own Play. Solo only; with anyone
  else in your lobby it's **Save & menu**. (The game always keeps a Steam lobby, so "solo" means nobody else in it.)
- **A wrapped plugin's choices survive a reload:** its static enum settings (modes and choices) are carried to the new
  copy.

## 1.2.0

- **Normal BepInEx plugins can go in `BepInEx/hot/` (experimental):** a plugin not written for LunarLink runs *wrapped* by the new
  **LunarLink.Wrap** module. It loads where BepInEx would load it, and F9's Reload and Disable work on it: its own
  `Unload()` if it has one, then everything it started is undone (threads stopped, timers and native hooks undone,
  event handlers it added elsewhere removed, its Unity objects destroyed, its Harmony patches taken out). Its Unity
  types get a new name in each later copy, since Il2Cpp keeps a name for good. A plugin that asks for its own location
  is told its DLL's path. F9 marks it **wrapped**, and its **?** lists what the wrapper found; a plugin that hooks the
  game in a way the wrapper can't undo turns off at the next start instead (**off at restart**). Needs a restart once,
  for the core.
- **MoonFramework must stay in `BepInEx/plugins/`; it can't be hot-swapped.** The wrapper refuses it, and any library
  another installed plugin is built on, with a message in F9.
- **A hot plugin can have its own folder:** `BepInEx/hot/<Name>/<Name>.dll`, with the files it reads and the DLLs it
  needs beside it (those load with it).
- **LunarLink's own modules load first** at game start.
- **Wrapped plugins with their own content reload safely:** their asset bundles are unloaded when they stop, so the
  new copy can load them again; while a world is loaded their Reload waits for the main menu (F9: **Save & main menu**
  saves the game's own way and goes there), since a copy swapped in mid-world can't save the world it didn't set up.
- **A reload that keeps failing is stopped:** errors from a plugin's code in the 10 s after its reload are counted, and
  at 20 it's stopped with "restart the game" on its row, instead of throwing every frame.
- **Modules have version numbers:** a release's modules carry its number (1.2.0), and each later build on the module
  channel counts up from it (1.2.0.1, 1.2.0.2...); the next release starts them all again at its own number. F9 shows them on HOT PLUGINS, and UPDATES says which is available
  and which you have; `GET /update` lists both (`version`, `installed`), and so does the channel's `modules.json`.
  A module built before versions is offered once more so it gets its number.
- **`POST /game/money/modify?add=` or `?set=`:** change the team's money (the host only, in a crew game; logged). It
  goes through the game's own wallet, so Crew Tools logs it as the host's own change, not as cheating.
- **F9 shows every hot plugin's version**, not only LunarLink's modules: the one in its `[BepInPlugin]` (Crew Tools
  v1.2.4, Who Left The Light On? v0.1.1).
- **F9 → UPDATES says when a restart is still needed:** after an update that brought a new core, checking again said
  "up to date" although the game still ran the old core. Now, until the restart, it says "restart the game to finish",
  and nothing can be checked or installed (no buttons in UPDATES; `POST /update/check` and `/update/apply` say so).
  `GET /update` has `loaded` and `restartPending`.
- **The F9 window stays open through an update:** an update that reloads the window module (or any reload of it) used
  to close the window, and its message with it; it now reopens on the same tab, so the update's result shows.

## 1.1.0

- **A support file for bug reports:** open `http://127.0.0.1:8765/support` (or F9 → **Support file**) and LunarLink
  saves `BepInEx/lunarlink-support-<date-time>.zip` with what's needed to find a problem: what failed, the errors from
  the BepInEx, game and LunarLink logs of this run and the previous one (a crash's log survives the restart), Unity's
  crash reports, the plugins, DLLs and settings. Names, Steam ids, the user name, LAN addresses and the access key are
  blanked out. It works at the main menu and while the game is frozen. The bug report form asks for it.

## 1.0.0

- **An MCP server** (`mcp/`), so an AI assistant (Claude Desktop, Claude Code, any MCP client) can use the running
  game: its tools are made from `GET /help?details=1`, plugins' endpoints included; reads only unless started with
  `--allow-writes`. Every tool can cut its answer down (`fields`, `where`, `limit`, `count`), and
  `lunarlink_request` calls any endpoint by path. Runs outside the game with `uvx`; see `mcp/README.md` and the wiki's MCP page.
- **Check for updates at game start** (F9 → UPDATES, a checkbox; `POST /update/modify?auto=1`): off by default, so
  checking stays manual; ticked, LunarLink checks once by itself at every game start.
- **The UPDATES tab shows when something has an update:** an orange count on its name (**UPDATES ●2**) for the release,
  modules and plugins with a newer version.
- **A cleaner F9 window**, in the style of Quantum Conveyors' menus: a cream window with rounded rows, buttons and tab
  pills, a soft gradient on each row (orange for what's running or has an update), a centred title, and a "?" whose
  tooltip says what each tab is for.

## 0.5.0

- **Less in the core:** the normal BepInEx plugins' management (listing, on/off for the next start, its checks and the
  `/plugins/*` endpoints) moved into the `LunarLink.Window` module, so it changes without a core update. `/plugins/*`
  answers once a moon is loaded, like the other module endpoints.

## 0.4.1

- **F9's BEPINEX PLUGINS tab no longer loads a plugin twice:** turning on a normal plugin that already runs hot from
  `BepInEx/hot/` is refused, with what to do instead (`/plugins/enable` refuses it too).
- A plugin turned on by mistake can be turned back off before the restart (a **Disable** button on "on from next start").

## 0.4.0

- **Plugins can update themselves.** A plugin, hot or normal, answers `string UpdateFeed()` with `github:owner/repo` or
  any public HTTPS address of an update file (version, notes, and each file with its SHA-256). F9's UPDATES tab shows
  it, and **Update** installs only its own DLLs: a hot plugin reloads in place, a normal one after a restart. Also
  `POST /update/apply?plugin=<name>`.
- A module built for a newer core now says **needs a newer core**, and that it comes with the next LunarLink release.
- **The updater is a module**, `LunarLink.Update`, so fixes to it come through the module channel like any module's;
  it can update itself. The core keeps only the step that finishes a core update at game start. With the module off,
  F9's UPDATES tab says so.

## 0.3.0

- **Module channel.** Every push to main is built on GitHub and the modules that changed are published to the
  `modules` prerelease. F9's UPDATES tab lists each module: a newer build gets an **Update** button and reloads in place,
  no release or restart needed. A build made for a newer core waits for the next release.
- Updates have their own tab in F9, UPDATES.
- After a core update and the restart it needs, the game checks once more, so newer module builds are offered.
- LunarLink no longer builds against MoonFramework (Perf's power fix finds it by name).
- `manifest.json` records each module's source fingerprint.

## 0.2.0

- **Updates from the game.** F9 checks GitHub for LunarLink's latest release (only when you press
  Check for updates) and installs it: the download is checked against GitHub's SHA-256; if only the modules changed
  they reload in place, and if the core changed it's put in place for the next start (restart to finish). Also
  `POST /update/check`, `GET /update` and `POST /update/apply`.
- Releases carry `manifest.json` (the version and a fingerprint of the core) so the updater knows whether a restart is
  needed.

## 0.1.0

The first release.

- **Hot plugins.** DLLs in `BepInEx/hot/` load into their own collectible load context and reload in place while the
  game runs: the old copy's `Stop()` hands its state to the new copy's `Start(state)`, leftover Harmony patches and
  endpoints are taken out, and old copies are freed. Turning one off unloads it from memory. A plugin needs no
  reference to LunarLink and still ships as a normal BepInEx plugin (`samples/HelloHot`).
- **LunarLink's own features are hot modules:** `LunarLink.Api` (the endpoints), `LunarLink.Perf` (measuring and fps
  fixes) and `LunarLink.Window` (the F9 window). They're on unless you turn them off.
- **The F9 window:** hot plugins (enable, disable, reload, reload changed, rescan), normal BepInEx plugins (on or off
  for the next start, with what needs them) and every endpoint.
- **The HTTP gateway** on `127.0.0.1:8765`: 69 endpoints for the world, bases, building, the player and camera, the
  game, hosting, the game's code and performance, each described with parameters, an example and a real answer
  (`/help.html`, `docs/api.html`). Plugins, hot or normal, can add their own with `HandleHttp`.
- **Safe by default:** this machine only unless you set an address and an access key; nothing changes the game without
  the `allow-writes` file.
- **Freeze log:** `requests.log` records every request, and a watcher writes `MAIN THREAD STUCK` with the last 400
  steps when a frame takes over 3 s.
