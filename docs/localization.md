# Localization

Runtime UI, tutorial and dialogue text lives in `Assets/Resources/Localization/`.
Text already baked into recorded demos, images or films is a separate asset-localization task.

```
Assets/Resources/Localization/
  language.json          { "folder": "auto" }  <- Steam game language, then OS
  eng/                   English (the source language)
    hud.json, menu.json, map.json, camp.json, store.json, music.json, skills.json,
    characters.json, enemies.json, levels.json, tutorial.json, survival.json,
    console.json, common.json, speakers.json      one flat JSON object per game area
    scenes/<scene>.json   words placed in scenes (labels, Inspector dialogue lines)
    Story/*.txt           dialogue scripts ("0. text" per line)
```

## Playing in another language

Open **Settings > Language** on the title screen. Languages are listed using their native names.
The shared Settings card keeps its Sound and Controls tabs, with a Language button at the bottom
when opened from the title screen. Long translated controls can be scrolled within the card.
Selecting a language applies it and reloads the title screen. The selection is saved in `gm.language`,
outside the save-slot snapshots, and remains selected on the next launch.

Selection priority in automatic mode is **saved player choice > Steam game language > operating
system language > English**. Choose **Automatic (Steam / system)** to remove a manual override.
Automatic detection does not save itself as a manual selection, so a later Steam language change
can take effect on the next game launch. Explicit folder names in `language.json` still
work for editor checks and custom translations. The game does not depend on a network translation
service at runtime.

| Language | Resource folder / Steam API name |
| --- | --- |
| English | `eng` (Steam alias: `english`) |
| 简体中文 | `schinese` |
| 繁體中文 | `tchinese` |
| 日本語 | `japanese` |
| 한국어 | `koreana` |
| Français | `french` |
| Deutsch | `german` |
| Español (España) | `spanish` |
| Español (Latinoamérica) | `latam` |
| Português (Brasil) | `brazilian` |
| Русский | `russian` |
| Italiano | `italian` |
| Polski | `polish` |
| Türkçe | `turkish` |
| Українська | `ukrainian` |

The names follow [Steamworks language identifiers](https://partner.steamgames.com/doc/store/localization/languages).
Steamworks.NET is pinned to `2025.165.0` through Unity Package Manager. On desktop player builds,
`SteamLanguage` initializes Steam before the first automatic lookup and calls
[`SteamApps.GetCurrentGameLanguage`](https://partner.steamgames.com/doc/api/ISteamApps#GetCurrentGameLanguage).
It pumps callbacks while initialized and shuts down on application quit. Initialization failure,
missing native libraries, unsupported Steam languages and non-desktop platforms fall back to the OS.
The editor and batch tests deliberately do not initialize Steam or connect a developer account.

There is no game App ID yet. The project-root `steam_appid.txt` is intentionally empty, preventing
the SDK editor helper from silently generating its `480` demo ID. Once a real ID exists, put that
ID in this file for local development; do not include the helper file in a Steam depot. A normal
Steam launch supplies the game identity, so no App ID needs to be hardcoded in the language code.
Do not add another Steam initializer without consolidating lifecycle ownership with `SteamLanguage`.
`ProjectSettings/SteamworksNETSettings.json` disables the package's automatic global-define edits.

Run **Tools > Localization > Steam Language Integration Test** (`SteamLanguageIntegrationTest.Run`)
to check priority, Steam identifiers, manual persistence, returning to automatic and fallbacks.
These policy tests do not replace launching the game through Steam with its real App ID.

## Adding a language

1. Copy the `eng` folder next to it under a new name, e.g. `chs`.
2. Translate the text values in its `.json` files (keep every key, and keep `{0}`, `{1}`... and
   rich-text tags like `<color=...>` in place) and the lines of its `Story/*.txt` files
   (keep the file names and the `0.` / `1.` speaker numbers and `#` commands).
3. Register its folder, native name and font in `GameLanguages`, or use the folder directly in
   `language.json` for development. Clear `gm.language` if testing the configuration-file default.

That's all: the game reads text from that folder. Any key or story file missing from it falls back to
`eng`, so a half-done translation still runs. Empty text also falls back to English. Malformed
format strings fall back to the English format. Malformed JSON tables are rejected instead of
displaying partially parsed contents.

Noto Sans, Noto Sans CJK SC/TC/JP/KR and Noto Sans Symbols 2 are bundled in
`Resources/Art/Fonts/Localization`, with SIL Open Font License copies. They cover the current
translations without requiring an OS font installation. TMP uses dynamic multi-atlas fonts;
legacy UI fonts also reference bundled fallbacks. Native-script and Turkish headings keep their
supplied case. Names (including Elsa, Hulk, Mr. Hyde and JK. Rolling) and Oinky Oinky stay unchanged.

## Writing new text

- In code: `Loc.T("hud.money")` for a fixed text, `Loc.F("hud.target", amount)` when values go inside
  (`"TARGET ${0}"`). Add the key to the table named before the first dot (`hud.json`). Don't call
  `Loc` in a field initializer or constructor (Unity forbids loading there): use a property or Awake.
- In level / register / music data: write a key as the value (`"name": "map.node_battle_06"`) and
  the words in the table. The loaders resolve it (`Loc.Resolve`).
  Level `guide` and `stages[].guide` fields also resolve keys, e.g. `levels.guide_survival`.
  The text checker rejects non-empty shipped level guides that are not localization keys.
- A dialogue character's name in the Inspector is an id that lines use to find the speaker; the name
  shown comes from `speakers.json` (`"speakers.Evil Meowmeow": "Evil Meowmeow"`).
- In a scene: type the words in the label as usual, then run **Tools > Localization > Extract Scene
  Text**. It writes `eng/scenes/<scene>.json` and lists the label on the scene's `Localization` object,
  which puts the words in when the scene loads. **Tools > Localization > Check Scene Text** checks
  that every listed target, field and key still exists. Edit the words in the `.json`; the label in
  the scene is only an editor preview. Re-extracting preserves existing JSON copy for stable keys.
- Keep complete sentences together. Avoid joining translated fragments for plurals or word order.
- `Loc.Revision` invalidates translated caches when switching language or starting a new play session,
  including when Unity domain reload is disabled. A new cache should track that revision.

## Validation and release review

Each language currently contains 668 keys in 24 tables, and six story scripts. Run:

```
node tools/localization/check.cjs
```

In Unity, run **Tools > Localization > Quality Test (All Languages)**, **Smoke Test**, and
**Check Scene Text**. Batch entry points are `LocalizationQualityTest.Run`,
`LocalizationSmokeTest.Run`, and `LocalizationTools.Check`. The quality test checks all language
tables, placeholders, tags, hotkeys, story commands, character coverage, TMP rasterization, styled
body/title mixed-script text, Turkish casing, scene
bindings, persistence, cache refresh and English fallback. It restores the previous language
preference afterward. Reports are written under `artifacts/localization/`.

**Tools > Localization > Level Guide Test** (`LevelGuideLocalizationTest.Run`)
also tests the actual survival, roam and ring files plus stage guides in all 15 languages.

These checks establish technical consistency, not native-speaker approval or a full visual
playthrough. The translations combine generated drafts and contextual editing; Traditional Chinese
also uses Taiwan vocabulary conversion. Before a Steam release, review dialogue tone and song-name
wordplay with native readers, inspect all screens at the target resolutions, and localize any English
baked into store demonstration recordings or other visual assets. A local source change needs a new
Unity build to appear in a release package.
