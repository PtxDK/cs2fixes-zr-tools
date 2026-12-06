# Released standalone navigation meshes

This directory is the source of truth for generated NAV files. Each `<map>.nav` has a matching `<map>.nav.metadata.json` with source workshop ID, generation/source identity, independent area count, byte count and SHA-256. `cs2-navmesh-generator` independently parses and stages outputs here. Do not copy Workshop VPKs or extracted map assets into this repository.

The release packager validates every mesh and includes it under `maps/` in the Linux ZIP. Unpack into `game/csgo`, or use the ZE Ansible release installer. ZRToolsNavigation selects the current map's valid custom file synchronously before NAV loading; absent/invalid custom files retain packaged/default navigation. No per-map code or menu entry is required. Replacing an already-loaded mesh requires a map reload.
