# Someone's Santa: The Wrapping Elf

A Christmas-themed Unity game built with Unity 6000.3.27f1 (Universal Render Pipeline).

## Project status

This repository is a **partial public source staging copy** of Someone's Santa: The Wrapping Elf.

It contains the original user-created code, scenes, prefabs, materials, animation clips, project settings, and the fonts (SIL Open Font License 1.1) that are cleared for public redistribution.

## What is NOT in this repository

The following asset categories are **excluded from this public staging copy** because their redistribution rights are unconfirmed or their provenance is undocumented. They are preserved separately in a private asset-preservation folder and are **not** part of this repository:

- Meshy-generated and other 3D models whose license terms are unconfirmed (`Assets/Models/`, including `christmas_workshop.fbx` and character/animation FBXs)
- Audio files (11 WAV, including two music tracks) with no documented provenance
- Textures and images of undocumented origin
- Unity Asset Store tutorial content (`Assets/TutorialInfo/`)

Because these assets are excluded, **this public staging copy is not independently buildable** as-is. Scenes, materials, and audio sources reference the excluded assets and will appear with missing references until the assets are either cleared for redistribution or replaced. See `ASSET_CREDITS.md` and `THIRD_PARTY_NOTICES.md` for details.

## License

- **Original code** (C# scripts, editor tools, tests): see `LICENSE-CODE.md` — license to be selected by the project author; no open-source license has been applied yet.
- **Fonts**: BerkshireSwash, Boogaloo, Overlock — SIL Open Font License 1.1. See `THIRD_PARTY_NOTICES.md` and the license texts under `Assets/Resources/Fonts/Licenses/`.
- **Excluded assets**: redistribution status pending confirmation; do not redistribute.

No contributor has claimed ownership of third-party assets. Do not assume any asset in this repository is free to redistribute unless its license is explicitly documented here.

## Unity version

Unity 6000.3.27f1 (672d562a42a7), Universal Render Pipeline.

## Main scene

`Assets/Scenes/ChristmasWorkshopGame.unity`

## Build notes

This public repository contains the cleared source staging copy only. Excluded assets (Meshy-generated models, audio of undocumented provenance, undocumented textures, and Unity Asset Store tutorial content) are **not** included and are preserved separately. Because these assets are referenced by scenes, materials, and audio sources, **this repository is not independently buildable** as-is — missing references will appear until excluded assets are cleared for redistribution and restored, or replaced with cleared equivalents.

## Repository contents

- `Assets/` — original user-created code, scenes, prefabs, materials, animation clips, project settings, meshes, input actions, and cleared fonts (SIL OFL 1.1)
- `Packages/` — Unity package manifest pins (official Unity packages only)
- `ProjectSettings/` — Unity project configuration
- `README.md`, `LICENSE-CODE.md`, `THIRD_PARTY_NOTICES.md`, `ASSET_CREDITS.md` — licensing and attribution documentation
- `.gitignore`, `.gitattributes` — repository configuration

No Git LFS tracking is enabled (all staged files are under 10 MiB).
