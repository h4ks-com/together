# App store (sites become apps)

## What was asked
Valerie, 2026-12-15: "I want apps and an app store. so lets drop the whole custom webpages thing and do them as apps
instead, installable from the app store." Who can add apps: "admin of room" (the host adds app folders to their
house's store; friends install from there).

## Decided
- An app is a folder: `app.json` (manifest) + files. Old `site.json` folders still load (title -> name etc.).
- Where apps come from (first wins on the same id): the house's apps folder `<persistentDataPath>/apps/<id>/` (host
  drops folders here, or adds from the store), then the game's own `Web/Apps` (Web_src/Apps: the starter apps), then
  the old `Web/Sites` (anything left there, e.g. older builds or hand-made sites). Folders starting `_` or `.` skipped.
- The starter sites moved Web_src/Sites -> Web_src/Apps (git mv) with app.json + icon.svg each. Their data stays in
  `<persistentDataPath>/sites-data/<id>` (same place as before), so nothing is lost.
- Installs are kept by the host, per player name, in `<persistentDataPath>/apps.json` (per house: apps belong to the
  house). A player the house has never seen gets the starter apps installed, so nobody loses the sites they had.
- Guests: Get downloads the app's files from the host (one package) into their own cache
  `<persistentDataPath>/apps-cache/<host print>/<id>/`; the app's pages are then served from that cache; its data
  (posts, likes) still goes to the host. An app is "Update" when the house's build (a hash of its files) differs
  from the build the player installed. The host's own phone always runs the house's files (no update needed).
- Pages of apps a player hasn't installed still load (the TV, links): installing is about the phone, not access.
- Host-only store tools (bridge ops, on the host's computer): open the apps folder (writes the guide into it), add an
  app found in Downloads/Desktop/Documents, start a new app from the template, take an app out of the house (moved to
  `apps-removed/`, or hidden if it's a starter app; "Put back" restores), all with confirm sheets.
- Badges: count of items others added (in the app's lists) since the player last opened the app. Notifications:
  declared in the manifest (`notify`: replies/comments to your things, new stories, likes) so the companions' posts
  notify too; plus `Kit.notify()` for app makers. Only to players who have the app installed.
- The phone's Browser app is gone: App Store in its dock place; installed apps are home-screen icons; an app opens
  full screen in its own frame (no address bar). The web safety lock panel shows in the app frame / store when off.
- The house computers (pc.html) become an app desktop: your installed apps as tabs, no address bar.
- Companion tools renamed app_list/app_read/app_post/app_react/app_post_selfie (the old web_* names still work).
- Tests use `-tg-appsdir <folder>` so the house apps folder, apps.json, app data and guest cache go to a test folder,
  never Valerie's.

## Done (not yet built or committed)
- Game/Assets/Scripts/Phone/AppCatalog.cs (new): catalogue, installs per person (apps.json), host tools, packages.
- SiteStore.cs rewritten around apps: /api/apps*, Item.made (for badges), notify rules + /{app}/api/notify.
- PhoneHub.Apps.cs (new partial): bridge apps* ops, guest cache + ServeCached, app icons (/appicon/), appnote/appschanged envelopes.
- PhoneHub.cs small edits: `partial`, AppsStart() in Start, ServeCached in SiteRequest, two envelope cases, /appicon/ route.
- PhoneBridge.cs: one line routing apps* ops.
- Web_src/Sites/* git-mv'd to Web_src/Apps/* (staged), site.json -> app.json with name/about/category/author/version/
  colour/badge/notify; icon.svg per app; kit.js: Kit.app, Kit.notify, Kit.open, links to other apps open them.
- Search app wording: apps. Phone: apps.js + apps.css (new), index.html (App Store, app info, app view sections; browser
  section gone), os.js (Browser -> App Store in grid and dock, installed app icons, notes, openAt app, browser code
  removed), icons.js (appstore icon + colour).

- pc.html rewritten as an app desktop (your installed apps as tabs, no address bar; asks the phone's state once only).
- WebDisplays/WebSafety wording: "the house's apps", "The App Store on the phone can add it".
- AiAgent.Phone.cs: tools phone_apps / phone_app_read / phone_app_post / phone_app_react / phone_app_selfie (routed by
  the existing "phone_" prefix, so AiAgent.Skills.cs is untouched); old web_* names still work as aliases.

- Built into Build_apps: compiles clean (no error CS anywhere).
- Web_src/AppKit/GUIDE.md (copied into the house's apps folder as "How to make an app.md") and
  Web_src/AppKit/example/ (Pinboard: app.json, index.html, icon.svg) as the template for "Make a new app".
- test_apps.sh (host + guest, silent, both with -tg-appsdir under appstest/): 43 of 43 ok. It found one bug, fixed:
  a guest never knows the host's computer print, so Get failed ("the host's game isn't answering"); the host now
  sends its print with the list ("house") and the guest keys its copies by that.
- test_phone.sh rerun on Build_apps (a temporary copy pointing at Build_apps, with -tg-appsdir so it didn't post into
  Valerie's forum): 35 of 35 ok.
- AiAgent.Life.cs line 398 reworded to the apps (phone_app_read).
- Not committed: the coordinator commits. Files: see the report (AppCatalog.cs(+meta), PhoneHub.Apps.cs(+meta),
  SiteStore.cs, PhoneHub.cs, PhoneBridge.cs, WebDisplays.cs, WebSafety.cs, AiAgent.Phone.cs, AiAgent.Life.cs,
  Web_src/Apps/** (staged renames + app.json edits + icon.svg), Web_src/AppKit/**, Web_src/PhoneOS/{apps.js,apps.css,
  index.html,os.js,icons.js,pc.html}, test_apps.sh, WorkLog/app-store.md).

## Half done right now
Nothing.

## Left to do
Valerie's look at the phone's App Store, an app open full screen, the house computer desktop, and the starter app icons.

## Not tested / known wrong (see below too)
- The phone and computer screens themselves (apps.js, apps.css, pc.html) were only syntax-checked and served; no
  clicks were driven in a real browser (no screenshots allowed). The toasts on the game's screen weren't seen.
- The companions' renamed tools weren't run with a real AI.
- All apps share one address (one origin), so one app's page could read another's data through the API as the
  player. Every app comes from the host anyway, so this is no new trust, but it's worth knowing.
- AiAgent.Life.cs edit was not rebuilt after (a one-string change).
AiAgent.Life.cs line ~398 mentions web_read: someone else has that file modified; update the wording only once it's clean.

