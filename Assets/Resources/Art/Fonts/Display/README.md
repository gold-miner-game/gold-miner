# Display fonts for title lettering (non-Latin scripts)

Luckiest Guy (the hand-cut title face) has Latin letters only. These give the other scripts their
own chunky title lettering; `PaperType.Display` picks one by language. All under SIL Open Font
License 1.1 (licence copies beside the fonts), unchanged from https://github.com/google/fonts (ofl/).

- ZCOOL KuaiLe: Simplified Chinese
- Mochiy Pop One: Japanese and Traditional Chinese
- Black Han Sans: Korean
- Russo One: Russian, Ukrainian, Turkish

A character a face lacks falls back to the matching Noto font (the import settings' fallback list,
and the TMP fallback table PaperType builds).
