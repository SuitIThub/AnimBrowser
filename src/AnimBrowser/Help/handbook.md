# start | Getting started
The Anim Browser shows every animation Studio knows as a gallery. You find animations in a tidy library tree, with search, tags and favourites, and put them on the characters you selected in Studio. Cards play a whole scene at once: every role goes to a fitting character.

Open it with the **walking mannequin** button in Studio's left toolbar. The window remembers its size, position and layout.

## The first start
On the first start the browser reads Studio's animation list once and sorts it into a library by itself: male and female versions of the same mod become one entry, matching animations become cards, and folders with only one child are skipped. Nothing has to be set up. Your groups and renames from the old Anim Browser are taken over automatically.

> Tip: almost every button explains itself — hover it for a tooltip. The **?** button in the header opens this handbook.

# window | The window
The window has three columns and a header.

![overview.jpg]

1. **Header** — the title (drag it to move the window), who is selected in Studio, undo / redo of the last animation change, show or hide the side columns, this handbook (?), minimize to the floating logo, the main menu (…) and close.
2. **Left column** — search, Favourites and Recent, the Library | Original switch, the **Smart capture** button, the tag filter and the tree.
3. **Gallery** — the animations of the chosen folder, as tiles with their picture. The bar above it sorts, steps through the view and zooms.
4. **Inspector** — the tabs **Selection** (details and actions), **History**, **Controls**, **Chars** and **Plugins**.

Drag any edge or corner to resize the window; drag the thin bars between the columns to change their width.

## Mouse in the gallery

![gallery.jpg]

- **Click** a tile: apply it to the characters selected in Studio.
- **Ctrl + click** or the check box: add it to the selection or take it out, without applying it.
- **Shift + click**: select everything between the last clicked tile and this one.
- **Right-click**: the tile menu (apply a phase, favourite, show in the tree, capture).
- **Hover**: the animation plays — as recorded by Smart Capture, or as a moving stick figure when the tile has no recording yet.

# library | Library & tree
The tree has two views.

![library.jpg]

- **Library** — the tidy order: the browser's automatic sorting plus everything you changed yourself.

**Reload catalog** (main menu) reads Studio's animation list again and rebuilds the tree; your library changes are kept.
- **Original** — exactly what Studio lists: groups, categories, animations, nothing merged. Use it to find something by its mod name.

## What the browser sorts by itself
- **Male / female pairs** — two groups with the same categories and numbers, one male and one female, become one entry.
- **Cards** — matching animations of such a pair become one card with an *F* and an *M* role. Animations named as in / loop / out become phases of one card; roles split over several categories (3P, 4P …) are found, too.
- **Same names** — categories with the same name inside one entry are put together.
- **Single children** — a folder with only one child shows that child's content directly.

Every automatic decision can be turned off one by one in **Organize library** (see Organize).

## Pictures
Tiles show their pictures in their real shape — portrait, square or wide — in justified rows, as in the Pose Browser. Tiles without a picture are square.

## Counts
The number next to every node is how many animations are below it. While searching it is how many tiles match below it; nodes without hits are hidden.

# organize | Organize library
**Organize library…** (main menu, or right-click a node) replaces the side columns with two panes: the **Original** list on the left, your **Library** on the right. Nothing changes until you press **Done**; **Cancel** throws everything away (a second click when there are changes).

![organize.jpg]

## What you can do
- **New folder** / **Into new folder** — your own folders, nested as deep as you like.
- **Drag** anything from either pane onto a folder (or onto the Library title for the top level). It leaves its automatic place.
- **Unite** — several groups into one entry, or several categories into one category.
- **Pull out** — take a category out of a united entry again.
- **Dissolve** — undo a union. **Delete folder** — its content goes back to its automatic place.
- **Rename** (F2) — any node.
- **Not automatic** — turn off one automatic decision (a pair, a card, a same-name merge). **Turned off (n)** lists them to turn them back on.
- **Back to its place** — undo a move.
- **▲ / ▼** — order your own folders.

Badges show what the browser did by itself (auto f/m pair, roles, same name, united); on the Original side **→** shows where something lands in the Library.

> Tip: the undo arrow in the organize header takes back the last step of this session, one at a time.

# cards | Cards & roles
A card holds several animations that belong together. Clicking it applies each role to a fitting character:
- **Female roles** go to the selected female characters, **male roles** to the male ones, in role order (F, F2 …) and in the order of the priority list (Chars tab).
- With more roles than characters, clicking again rotates which character gets which role.
- Roles without a gender go to anyone.
- A card with **phases** (in / loop / out) applies the loop phase; the phase chips on the tile apply another one.

![chars.jpg]

## Making and changing cards

![card.jpg]

- Select 2–24 tiles, then **Bundle into one card** in the inspector. The roles are guessed from the names.
- In the inspector of a card: the role chip (left-click cycles F → M → any, right-click the role number), the phase chip, play one member, remove a member, **Dissolve card**.
- An automatic card you change becomes your own card. **Not a card** turns an automatic card off; **This card is right** confirms it.

# sorting | Sorting & stepping
The bar above the gallery sorts the view:

![sorting.jpg]

- **Mod order** — the order of the mods as Studio lists them (default).
- **Name** — alphabetical, by the shown (translated or renamed) name.
- **Recent** — what you applied last comes first.

**Previous / next** step through the view in this order and apply the tile; the shuffle button applies a random one. **Zoom** changes the tile size.

# search | Search, favourites & tags
- **Search** matches names (also translated ones and your renames) and paths. Hits are counted per node in the tree.
- **All animations**, the first row of the tree, shows every folder in one gallery. A search opens it by itself, so you see every hit at once; click a folder to narrow it down. Clearing the search takes you back to the folder you had open.
- **Favourites** — the star on a tile or in the inspector. The **Favourites** button shows all of them.
- **Recent** shows what you applied last.

## Tags
Give tiles tags in the inspector: type a tag and press Enter; existing tags are offered as you type. With several tiles selected, tags go to all of them.

The **Tags** fold-out in the left column filters the view:
- **Click** a tag: must have it. **Right-click**: must not have it. The number is how many tiles would be left.
- Inside one tag category the chosen tags count as *or*, across categories as *and*.
- **★ only** — only favourites. **Untagged** — also tiles without any tag.

**Tag categories…** in the main menu (⋯) renames, moves and deletes tags and manages the tag categories. **No tag here = fits anywhere** makes tiles without a tag of that category match every tag of it.

## Tag suggestions

![suggestions.jpg]

The **✦** button in the tag fold-out suggests tags from names and places of the animations shown. One tag at a time: untick what does not fit, then **Add to …**, **Skip** or **Back**. Nothing is tagged without your click.

# controls | Controls & FK/IK
The **Controls** tab works on the characters selected in Studio. Characters standing close together share one box (switch that off with the proximity toggle).

![controls.jpg]

- **Play / pause**, **speed**, **time** (scrub through the animation), motion pattern and the extra parameters of the animation.
- **Force loop**, **show items**, **restart**.
- **FK / IK / Off** per character — turns Studio's forward or inverse kinematics on or off.

**Own window** moves the controls into a floating window you can place anywhere; it stays open when the browser is closed.

# history | History & stash
Every animation change of a character is recorded: applying, speed, pause, FK/IK. **Undo / redo** in the header (and the hotkeys) go back and forth per selected character.

The **History** tab shows the timeline of every selected character; click an entry to jump to it.

![history.jpg]

## Stash
The star on a history entry copies that state into the **stash** — a list of states you want to keep. Click a stash entry to put it back on the selected characters; pin it so it stays after applying. The stash can float in its own window, too.

# capture | Smart Capture
Smart Capture takes the tile pictures by itself (HS2 and AI). Select the character(s) in Studio first, then press **Smart capture** in the left column (it covers the selected tiles, else the whole view), **Image** in the inspector, or right-click a tile.

![capture.jpg]

The start dialog shows a **live preview** of the shot exactly as it will be taken (◀ ▶ step through the tiles; it follows the camera sliders; the scene is put back when you close the dialog). It also shows what will be captured — tiles **without a picture**, with an **older picture**, or **already auto-captured** — and what is skipped and why (for example: no fitting character for a role). The camera settings (side angle, from above, margin, settle time, eyes to the camera) are kept; they and the **thumbnail resolution** (long side 256–1024 px, default 512; larger stays sharp on big screens) are also in **Settings…**.

## What happens
For every tile the browser applies the animation (cards: every role on a fitting character, the loop phase), switches FK and IK off for those characters (they come back afterwards), hides everyone else, waits until hair and clothes settle, measures the bones over one full cycle so nothing leaves the frame and takes the picture in the middle of it. A small box shows the progress, with pause and cancel. Afterwards the scene is put back as it was.

![capture_progress.jpg]

Pictures go to **UserData/com.hs2.sandbox/anim_thumbs**. Pictures of the old Anim Browser are never overwritten; they are still shown until a new one exists.

## Hover animation
With **Also record the hover animation** (on by default) Smart Capture also records one cycle of every tile right after its picture, in real time so hair and clothes swing naturally. Hovering the tile — or the big picture in the Selection tab — then plays it like a flip book.

![hover.jpg]

- A character that stays in place is filmed with a fixed camera that frames the whole movement. One that walks away is followed smoothly; how far it has to move for that is **Follow walking** in **Settings…**.
- Cards with in / loop / out are recorded phase by phase and played one after the other.
- Cycles longer than **Longest cycle** (default 8 s) are recorded faster so they fit.
- Each recording is one picture sheet next to the tile picture: 10 pictures per second, 256 px on the short side by default (about 100 KB per second of animation). **Frame rate** (6–30 fps) and size are in **Settings…**. Very long cards at a high frame rate get fewer pictures, so the sheet still loads.
- It adds a few seconds per tile. **Play animation** in the start dialog records and plays it for the tile in the preview.
- Tiles without a recording show the stick figure. Capturing by hand records no animation.

## By hand
**Capture … by hand** frames a square on the screen yourself, tile by tile (Capture / Skip, a time slider). On KKS this is the way to take pictures.

# minimize | Minimize & hotkeys
The minimize button in the header shrinks the window to a **floating logo**. Click it to restore the window, drag it to move it. Hovering it opens a ring of quick actions: previous / next / random animation, favourite, pause / play, restart, capture this animation, restore.

![radial.jpg]

## Hotkeys
All hotkeys are set in the **Configuration Manager** (F1) under *Anim Browser · Keyboard shortcuts*; none is set at first. They work with the window open, minimized or closed, but not while you type in a text field.
- Toggle window, minimize, focus search.
- Apply next / previous, browse next / previous (select without applying), apply random.
- Toggle favourite, pause / play, restart, undo, redo.
- Capture current, open Smart Capture.
- Toggle the floating controls and the floating stash.

# settings | Settings
**Settings…** in the main menu (⋯) holds everything you can set inside the browser:

![main_menu.jpg]

- **Look** — style (Graphite, Glass, Paper), accent colour and UI scale.
- **Library** — translated or original names, playing the animation on hover, hiding animations Studio does not list, and **Reload catalog**.
- **Applying animations** — how many steps the history keeps per character.
- **Plugins** — translation with XUnity; the Plugins tab has the rest.
- **Smart Capture** — side angle, view from above, margin, settle time, eyes to the camera, thumbnail resolution, the hover animation (on/off, frame rate, size, longest cycle, follow walking), and resetting the auto-capture marks.
- **Updates** — the update check at start.

![settings1.jpg]

![settings2.jpg]

Hotkeys are set in the Configuration Manager (see Minimize & hotkeys).

# plugins | Plugins
The **Plugins** tab of the inspector shows what works together with other plugins.

## XUnity Auto Translator
When it is installed, Japanese animation and category names are translated once and kept in the browser's own cache (**anim_name_translations.tsv**), so they stay translated even without the translator. **Show translated names** switches between translated and original names; your own renames always win.

![plugins.jpg]

# data | Data & migration
Everything the browser keeps lives in **BepInEx/config/com.hs2.sandbox**, the pictures in **UserData/com.hs2.sandbox**:
- **anim_library.json** — your library: folders, unions, renames, own cards, turned-off automatic decisions.
- **anim_tags.tsv**, **anim_tag_categories.tsv**, **anim_favorites.tsv** — tags, tag categories, favourites.
- **anim_recent.txt** — the recent list. **anim_name_translations.tsv** — the translation cache.
- **anim_browser_next_options.json** — window layout and view settings.
- **anim_thumbs** — the new pictures (with **.sheet.jpg** / **.sheet.json**: the hover animations); **anim_thumbnails** — the pictures of the old Anim Browser (read only).

## Coming from the old Anim Browser
On the first start the old **anim_browser_groups.json** is read: your groups become cards, merges become unions, renames stay. The old file is not changed, so you can go back to the old version at any time.
