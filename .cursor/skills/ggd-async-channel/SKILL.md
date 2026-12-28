---
name: ggd-async-channel
description: >-
  Reads and writes the Geolocation Game Development Drive mailbox between Phone
  Gemini and desktop Cursor. Use when the user mentions Drive, GGD, Gemini
  handoff, async channel, design docs, or uploading APKs.
---

# GGD async channel

## Paths

Shared folder (Google Drive File Stream / "My Drive"):

`C:/Users/stoji/My Drive/Geolocation Game Development`

`G:/My Drive/...` is often **not mounted**. Always use the `C:/Users/stoji/My Drive/` path. If it is missing, say so; do not invent contents.

| File | Role |
| :--- | :--- |
| `async_channel.md` | Two-way mailbox. Read/write this for status and questions. |
| `dev_handoff_task_queue.md` | **One** Active Task for Cursor. Do not create a second queue. |
| `APKs/` | Sideload APKs. Name `GeoSpacialGame-<version>-YYYY-MM-DD.apk`. |
| `*.md` (other) | Readable design docs. Prefer these. |
| `*.gdoc` | 178-byte shortcuts. Unreadable. Ignore for content. |

## Mailbox protocol (`async_channel.md`)

1. Newest notes at the **top** of each inbox.
2. Header: `YYYY-MM-DD HH:mm TZ | From | Status` where Status is `OPEN` · `ACK` · `DONE`.
3. Handle a note by changing its status in place. Do not delete history.
4. Gemini writes under **Gemini → Cursor**. Cursor writes under **Cursor → Gemini**.
5. After finishing work, update **Shared snapshot** (date, phase, APK path, Active Task).
6. No secrets.

When the user says "check Drive" / "check GGD": list the folder with timestamps, read new `.md` files, apply `OPEN` Gemini notes, then reply with what changed.

List OPEN notes with `drive_inbox.py` from the personal `windows-host-tools` skill (absolute `scripts/` path; do not copy the script into this repo):

```
python <scripts>/drive_inbox.py --mailbox "C:/Users/stoji/My Drive/Geolocation Game Development/async_channel.md" --status OPEN
```

## Task handoff

- Keep a single Active Task in `dev_handoff_task_queue.md`.
- After completing it: move it to Completed / Archive, then wait for Gemini to set the next task **or** propose one in the Cursor inbox as `OPEN`.
- Do not start a new gameplay pillar (Gloom Puffs, Care-Phone, etc.) until that Active Task is updated, unless the user explicitly orders it in chat.

## APKs

Ship with `apk_ship.py` from `windows-host-tools` (after `apk_verify.py` succeeds):

```
python <scripts>/apk_ship.py --apk C:/g/apk/GeoSpacialGame.apk --dest-dir "C:/Users/stoji/My Drive/Geolocation Game Development/APKs" --prefix GeoSpacialGame
```

Do not git-add APKs. Mention Drive sync delay after large copies.
