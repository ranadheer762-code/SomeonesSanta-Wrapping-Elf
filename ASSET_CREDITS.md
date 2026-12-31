# Asset Credits

## Original user-created assets (cleared for public staging)

The following were created by the project author and are included in this repository:

- **Code:** All C# scripts under `Assets/Scripts/` and `Assets/Editor/`, and PlayMode tests under `Assets/Tests/PlayMode/`
- **Assembly definitions:** `SomeoneSanta.WrappingLine.asmdef` and `SomeoneSanta.WrappingLine.Tests.asmdef`
- **Input actions:** `Assets/InputSystem_Actions.inputactions`
- **Scenes:** `ChristmasWorkshopGame.unity`, `GiftWrappingLine.unity`, `SampleScene.unity`
- **Prefabs:** `Gift.prefab`, `ElfAnimated.prefab`
- **Materials:** All `.mat` files under `Assets/Materials/`
- **Animation clips:** `Cat_Walking.anim`, `Cat_Running.anim`, `Elf_Walking.anim`, `Elf_Running.anim`, `Elf_Reaction.anim`
- **Animation controllers:** `CatAnimator.controller`, `ElfAnimator.controller`
- **Project settings and assets:** `Assets/Settings/`, `Assets/Readme.asset`, `Assets/Resources/Phase13GiftStyles.asset`
- **Meshes:** `Assets/Meshes/Phase09/` (Cone, Star, Torus)

## Third-party assets with confirmed license (attribution required)

| Asset | Source | License | Location |
|---|---|---|---|
| Berkshire Swash font | Brian J. Bonislawsky (Astigmatic/AOETI) | SIL OFL 1.1 | `Assets/Resources/Fonts/BerkshireSwash-Regular.ttf` + license text |
| Boogaloo font | John Vargas Beltran | SIL OFL 1.1 | `Assets/Resources/Fonts/Boogaloo-Regular.ttf` + license text |
| Overlock font (Regular/Bold) | Dario Manuel Muhafara | SIL OFL 1.1 | `Assets/Resources/Fonts/Overlock-*.ttf` + license text |

Full OFL license texts are included under `Assets/Resources/Fonts/Licenses/`. Attribution to the named authors is required when redistributing these fonts.

## Assets excluded from public staging (rights unconfirmed or unknown provenance)

The following assets are **not** in this public repository. They are preserved in a private asset-preservation folder pending license confirmation or replacement.

### 3D models (FBX) — license confirmation required
- `christmas_workshop.fbx` — confirmed Meshy-generated; redistribution license unconfirmed
- `elf_character.fbx` — origin undocumented
- 10 character/animation FBXs under `Assets/Models/Animations/` — origin undocumented

### Audio — unknown provenance
- `music_gameplay.wav`, `music_menu.wav` — no provenance metadata
- 9 SFX WAV files under `Assets/Resources/Audio/` — no provenance metadata

### Textures/images — unknown provenance or possibly Meshy-derived
- `wrapping_machine_material_*.png` (9 files) — possibly Meshy-derived
- UI icons/sprites under `Assets/Resources/UI/` — provenance undocumented
- Wrapping-paper and environment textures under `Assets/Textures/Phase09/` — provenance undocumented
- `cat_basecolor.jpg`, `elf_basecolor.jpg`, `gift_box_material_1.png`, `cactus_material_1.png` — provenance undocumented

### Unity Asset Store content
- `Assets/TutorialInfo/` — `licenseType: Store`; redistribution may be restricted

## Buildability note

Because the excluded assets above are referenced by scenes, materials, and audio sources, **this public staging copy is not independently buildable** as-is. Missing references will appear until excluded assets are cleared for redistribution (and restored) or replaced with cleared equivalents.

## No ownership claims

No contributor claims ownership of third-party assets. Asset inclusion in this repository does not imply a redistribution right unless the license is explicitly documented above.
