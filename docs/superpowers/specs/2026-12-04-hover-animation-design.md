# Anim Browser — animated hover preview (design, follow-up project)

Status: approved 2026-12-04 · Basis: `2026-12-03-animbrowser-next-design.md` §9

## Intent
Hovering a tile shows the real animation (the character as captured, hair and clothes moving), not only the stick
figure. It makes browsing thousands of animations by eye possible.

## Decided with the user
- **Format:** one sprite sheet per tile: every frame of one cycle in a grid in one JPG next to the still picture
  (`anim_thumbs/<key>.sheet.jpg` + `<key>.sheet.json`). Played like a flip book on hover.
- **Real-time physics:** the animation plays normally while recording, so hair and breasts swing naturally.
- **The still picture stays**, still taken from the middle of the cycle.
- **Camera:** a character that stays in place → fixed camera that frames the whole range of motion. A character that
  walks away → the camera follows it smoothly. A settable threshold decides when that applies.
- **Cards with phases (in / loop / out):** each phase recorded on its own, played one after the other.
- **No sheet → stick figure** on hover, as today.
- **Same run:** Smart Capture records still and sheet in one pass; start dialog switch "Also record the hover
  animation", on by default. The live preview can play the sheet on request.
- **Playback** in the gallery tile on hover and in the big picture of the Selection tab.
- **Size:** default 10 fps, 256 px (short side, as the thumbnails); frame rate 6–30 fps and size 128–512 in
  Settings → Smart Capture. Changed 2026-12-04 at the user's request from "frames per cycle" to a frame rate: frames
  per phase = ⌈seconds × fps⌉ (4–240), thinned when the sheet would pass 8192 px.
- **Long animations** are recorded within a maximum duration (default 8 s), frames spread evenly over the cycle.
- Handbook and settings get the new points, laid out as in the Pose Browser.

## Approaches
1. **Sprite sheet JPG (chosen)** — the game writes and reads JPG itself; one file load per hover, then only UV changes.
2. GIF — 256 colours, slow encoder, no decoder in the game. Rejected.
3. Video (mp4/webm) — no encoder in the game, VideoPlayer may be missing in HS2. Rejected.

## How (builder's calls, marked)
- *Call:* game time is fixed per rendered frame (`Time.captureFramerate = 30`) during recording, so a slow render does
  not make the physics jump; put back to 0 afterwards (also on cancel).
- *Call:* the cycle is measured paused at the N frame times first (bones → spheres, centre per frame). Fixed camera:
  the frame the still picture uses (all spheres). Walking: spheres re-centred to the mean centre give one frame size;
  the camera moves by the smoothed centre offset of each frame. "Walking" = the centre leaves the mean by more than
  the threshold × body height (default 0.35).
- *Call:* playback speed for a cycle longer than the maximum duration is raised so the cycle fits (in game time).
- *Call:* a frame is rendered when the animation's normalized time passes the next frame time (0.5/N, 1.5/N, …).
- *Call:* sheet grid near-square (cols = ⌈√frames⌉), JPG quality 85; metadata: frame size, cols, frames per phase,
  seconds per phase.
- *Call:* only one sheet texture is kept loaded (the hovered one); a new hover replaces it.
- *Call:* a capture that fails while recording the sheet keeps the still picture (the sheet is skipped and logged).

## Non-goals
- KKS Smart Capture (no Smart Capture there); manual capture records no sheet.
- Sheets for v1 pictures.
