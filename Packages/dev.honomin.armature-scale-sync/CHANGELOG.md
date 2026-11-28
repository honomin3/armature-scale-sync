# Changelog

## 1.0.2 — 2026-11-28

- Remove speculative upper version bounds for MA and NDMF; retain MA >=1.19.1 and NDMF >=1.15.1 minimums.
- Remove the corresponding preview assembly version cutoffs so future dependency versions do not disable preview solely because of their version number.
- Document minimum requirements separately from the exact tested dependency combination.

## 1.0.1 — 2026-11-27

- Remove optional personal contact details from the package and repository README.
- Keep scaling behavior unchanged from 1.0.0.

## 1.0.0 — 2026-11-27

- Provide Japanese installation and usage instructions in the package and public repository README.

- Summarize repeated NDMF build guidance with counts and expandable per-object reasons; retain all diagnostic codes, severities and references.
- Use an explicit Japanese TextCore font in hosted diagnostics, retain it across reloads and repair invalid font resources after Play Mode transitions.

- Align Prefab Mode with the MA/NDMF authoring workflow: settings editing only, no initial build, edit-triggered build, custom preview or refresh button. Check appearance on Scene instances.
- Block processed inspection while Prefab Mode is open, including direct command calls; release any previously opened inspection output on entry.

- Preserve particles and other renderers without MeshFilters during explicit Scene-instance inspection; Prefab selection uses native Unity authoring objects.
- Fixed Unity 2022.3 native clone assertions when copying Animator asset graphs for processed previews; preserved override clips and transition references.

- Fix repeated Scene-camera rendering compounding a hierarchy multiplier within one Editor update; retain composition with earlier preview stages.
- Fix explicit processed-inspection compatibility with passes requiring NDMF's asset container, while preserving source assets, unrelated unsaved edits and bounded temporary-asset cleanup.
- Keep the Japanese UI font valid across script reloads without accumulating per-reload copies.
- Add Japanese/English Editor UI, owned diagnostics, NDMF error cards and newly emitted Console messages, with a package-only preference.
- Link root and bone settings with paths, enabled/excluded states and selection controls; refresh after component edits and Undo/Redo.
- Diagnose missing, disabled-only and misplaced setup while preserving standalone bone processing and no-op behavior without bone multipliers.

- Declare uniform or XYZ hierarchy scale on body bones and synchronize missing scale contributions to independent outfit rigs.
- Integrate with Modular Avatar Merge Armature, Bone Proxy and Scale Adjuster through public APIs.
- Correct scale animation on build clones while preserving original transforms, meshes and animation clips.
- Provide NDMF shared preview, settings-only Prefab Mode and a processed-avatar inspection window.
- Support explicit migration of existing Scene instance scale with Undo/Redo and Prefab overrides.
- Summarize repeated Inspector warnings by reason and count, with expandable messages and related objects.
- Report unsupported nonuniform, shear, ambiguous mapping and placement cases; retain advanced-scale warnings.
- Require Modular Avatar 1.19.1 and NDMF 1.15.1 or later. The tested stable profile uses Unity 2022.3.22f1 and VRChat SDK 3.10.6; other combinations require verification.

This source candidate has no published Release archive or active VPM package version yet.
