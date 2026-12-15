# How to make an app for Together

An app is a folder. Put the folder in the house's apps folder (the host's App Store has **Open the apps folder**),
or let the host add it from the App Store (**Add an app** finds app folders in Downloads, on the Desktop and in
Documents). Everyone in the house can then **Get** it from the App Store on their phone. When you change a file,
people's App Store says **Update**.

The quickest start: in the App Store, the host taps **Make a new app**. That copies the example app (a pinboard)
into the apps folder under the name you give, ready to change.

## What's in the folder

```
pinboard/            the folder's name is the app's name on the house's web: small letters, digits, dashes
  app.json           what the app is (below)
  index.html         the page it opens on
  icon.svg           its icon: white lines on the colour in app.json (or icon.png)
  ...                anything else it needs: more pages, CSS, JavaScript, pictures, sounds
```

## app.json

```json
{
  "name": "Pinboard",
  "description": "One line for the App Store's list",
  "about": "A few sentences for the app's own page in the App Store",
  "category": "Utilities",
  "author": "Your name",
  "version": "1.0",
  "icon": "icon.svg",
  "colour": "linear-gradient(145deg,#ffd36a,#f08a24)",
  "badge": ["notes"],
  "notify": [
    { "list": "notes", "to": "everyone", "say": "{by} pinned a note: {text}" }
  ]
}
```

- `icon` can also be an emoji ("📌"). `colour` is a colour or a CSS gradient.
- `badge`: which lists count towards the red number on the app's icon (things other people added since you last
  opened the app). Leave it out to count every list; `[]` for no badge.
- `notify`: notifications the house sends for you, to people who have the app:
  - `{ "list": "comments", "to": "posts", "field": "post", "say": "{by} commented: {text}" }`: when something is
    added to `comments`, the author of the post named in its `post` field hears of it. Add `"others": true` and
    everyone else who commented on the same post hears too.
  - `{ "list": "stories", "to": "everyone", "say": "{by} wrote {title}" }`: everyone in the house.
  - `{ "react": "posts", "say": "{by} liked your post {emoji}" }`: a post's author, when someone reacts to it.
  - In `say`, `{by}` is who did it, `{emoji}` the reaction, `{field}` a field of the new item, `{parent.field}` a
    field of the thing it's about.
- `ai` (optional): lets the AI companions read and use the app. See the starter apps in the game's
  `Web/Apps` folder (feed, forum, news, videos) for how to describe your lists to them.
- An old in-game site with a `site.json` (`title`, `description`, `icon`) still works as an app.

## Your page and the toolkit

Load the toolkit in every page: `<script src="/kit/kit.js"></script>`. Then:

| | |
|---|---|
| `await Kit.me()` | `{ name, host, players }`: who is looking, and who is in the room |
| `await Kit.list('notes')` | `{ seq, items }`, each item `{ id, by, time, reactions, ...your fields }` |
| `await Kit.add('notes', { text })` | adds an item as you |
| `Kit.update(list, id, fields)`, `Kit.remove(list, id)` | your own items (the host can change anyone's) |
| `Kit.react(list, id, '👍')` | toggles your reaction |
| `Kit.get(key)`, `Kit.set(key, value)` | one shared value (a score, a setting) |
| `Kit.live(draw)` | calls `draw()` now and whenever anyone changes anything in the app |
| `await Kit.pick({ kinds: ['photo'] })` | photos or videos from the phone, uploaded: `[{ url, type }]` |
| `await Kit.upload(blob)` | `{ url }` of a file you made (a drawing, a recording) |
| `await Kit.notify('Dinner!', ['Sam'])` | a notification (leave out the names for everyone here) |
| `Kit.open('/news/')` | opens another app; ordinary links to other apps do the same |
| `Kit.tv('/pinboard/tv.html')` | puts a page of your app on the house's TV, for everyone |
| `Kit.esc(text)`, `Kit.ago(time)` | escape text for HTML; "5 min ago" |

Everything is kept by the host's game, so it's there for everyone, and still there next time.

## What apps can't do

Apps run in a boxed-in frame on the house's own web. They can't reach the internet or anyone's home network (the
web safety lock), can't load anything from outside the house, and never see the phone's own messages, photos or
money: only what a player picks to share with them. Escape anything people type (`Kit.esc`) before you put it in
your page.

For a whole app in about 60 lines, read the pinboard's `index.html` (**Make a new app** gives you a copy; the
original is in the game's `Web/AppKit/example` folder).
