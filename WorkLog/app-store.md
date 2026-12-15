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

## Half done right now
Stopped on the coordinator's word (usage limit). Nothing half-written; NOTHING HAS BEEN COMPILED YET.

## Left to do (next, in order)
1. Build into Build_apps (README command) and fix any `error CS` in my files.
2. Web_src/AppKit/GUIDE.md and Web_src/AppKit/example/ (app.json, index.html, icon.svg): AppCatalog.NewApp and
   EnsureHouseFolder expect them; "Make a new app" fails ("the example app is missing") until they exist.
3. test_apps.sh (style of test_phone.sh, host + guest, both with `-tg-appsdir <own test folder>`): list, guest Get
   (package -> cache, served from cache), Update after a host file change, remove, notify rule (forum reply -> appnote
   in the thread author's log), badge counts, host-only bridge ops refused for the guest, drop/restore, /api/sites.
4. Commit by file names (incl. the staged git mv of Web_src/Sites -> Web_src/Apps).
5. AiAgent.Life.cs ~398 still says "web_read: forum, news..." (works via alias); reword when that file is clean.
AiAgent.Life.cs line ~398 mentions web_read: someone else has that file modified; update the wording only once it's clean.

## Not tested / known wrong
Nothing built yet.
