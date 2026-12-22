# Figma prototype

1. Figma desktop app → open a Design file.
2. Plugins → Development → Import plugin from manifest → pick `Figma/plugin/manifest.json`.
3. Run it, select all PNGs in `../Mockups`.
4. Pages `Desktop` and `Mobile` get one frame per screen; links are clickable hotspots.
5. Select first frame → press ▶ (Present).

Regenerate links after HTML changes: `node extract.js && node build.js`.
