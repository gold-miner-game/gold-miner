# Localization fonts

Bundled under SIL Open Font License 1.1. License copies are included alongside the fonts.

- Noto Sans Regular and Noto Sans Symbols 2 Regular:
  https://github.com/notofonts/noto-fonts
- Noto Sans CJK Regular, region-specific SC / TC / JP / KR:
  https://github.com/notofonts/noto-cjk

Static upstream font files are included unchanged. This lets builds render the supported
languages without relying on the player's installed fonts. Keep the region variants separate:
shared Han characters can have different preferred forms in Chinese, Japanese and Korean.

`LocalizationFonts` selects the body font; `PaperType` creates TMP assets with dynamic
multi-atlas support and a symbol fallback. The Latin fonts have bundled legacy-font references
as well, for IMGUI and Unity UI Text.
