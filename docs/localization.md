# Localization

Every word the player reads lives in `Assets/Resources/Localization/`, not in code, scenes or level data.

```
Assets/Resources/Localization/
  language.json          { "folder": "eng" }   <- which language the game shows
  eng/                   English (the source language)
    hud.json, menu.json, map.json, camp.json, store.json, music.json, skills.json,
    characters.json, enemies.json, levels.json, tutorial.json, survival.json,
    console.json, common.json, speakers.json      one flat JSON object per game area
    scenes/<scene>.json   words placed in scenes (labels, Inspector dialogue lines)
    Story/*.txt           dialogue scripts ("0. text" per line)
```

## Switching language (no code)

1. Copy the `eng` folder next to it under a new name, e.g. `chs`.
2. Translate the text values in its `.json` files (keep every key, and keep `{0}`, `{1}`... and
   rich-text tags like `<color=...>` in place) and the lines of its `Story/*.txt` files
   (keep the file names and the `0.` / `1.` speaker numbers and `#` commands).
3. In `language.json` change `"folder": "eng"` to `"folder": "chs"`.

That's all: the game reads text from that folder. Any key or story file missing from it falls back to
`eng`, so a half-done translation still runs. A font that lacks the new language's letters still needs
a TextMeshPro font asset that has them; that is art, not text.

## Writing new text

- In code: `Loc.T("hud.money")` for a fixed text, `Loc.F("hud.target", amount)` when values go inside
  (`"TARGET ${0}"`). Add the key to the table named before the first dot (`hud.json`). Don't call
  `Loc` in a field initializer or constructor (Unity forbids loading there): use a property or Awake.
- In level / register / music data: write a key as the value (`"name": "map.node_battle_06"`) and
  the words in the table. The loaders resolve it (`Loc.Resolve`).
- A dialogue character's name in the Inspector is an id that lines use to find the speaker; the name
  shown comes from `speakers.json` (`"speakers.Evil Meowmeow": "Evil Meowmeow"`).
- In a scene: type the words in the label as usual, then run **Tools > Localization > Extract Scene
  Text**. It writes `eng/scenes/<scene>.json` and lists the label on the scene's `Localization` object,
  which puts the words in when the scene loads. **Tools > Localization > Check Scene Text** checks that
  every listed label is still there and matches its table. After that, edit the words in the `.json`
  (the label in the scene is only the editor preview).
